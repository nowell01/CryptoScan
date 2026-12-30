using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.LLM;
using CEX_DEX_Parser.Watchdog.Reports;
using Microsoft.Extensions.Logging.Abstractions;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class WeeklyReportTests
{
    private static readonly DateTime Mon = new(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);
    private static readonly KpiTarget Target = new()
    {
        Id = 7,
        MaxSpreadBps = 150,
        SpreadOrderSizeUsd = 1000,
        DepthBandPct = 2,
        MinDepthUsdPerSide = 5000,
        MinUptimePct = 90,
        ContractRef = "test <b>"
    };

    private static WatchdogMinute M(DateTime t, int within, decimal near, decimal wide) => new()
    {
        KpiTargetId = 7,
        MinuteUtc = t,
        SamplesTotal = 60,
        SamplesValid = 60,
        SamplesWithinTarget = within,
        SamplesSpreadOk = 60,
        SamplesBidDepthOk = 60,
        SamplesAskDepthOk = within,
        BidDepth2PctMedian = near,
        AskDepth2PctMedian = near,
        BidDepth5PctMedian = wide,
        AskDepth5PctMedian = wide
    };

    private static WatchdogBreach B(int startMin, int? endMin) => new()
    {
        StartedUtc = Mon.AddMinutes(startMin),
        EndedUtc = endMin is { } e ? Mon.AddMinutes(e) : null
    };

    // 100 minutes; minutes 20 to 39 fail
    private static VenueInput Venue(string code, params WatchdogBreach[] breaches) => new(code, "CGPT", Target,
        Enumerable.Range(0, 100).Select(i => i is >= 20 and < 40
            ? M(Mon.AddMinutes(i), 0, 3000, 13000) : M(Mon.AddMinutes(i), 60, 8000, 18000)).ToList(), breaches);

    private static WeeklyReport Report() =>
        WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddDays(7), [Venue("gate", B(20, 40)), Venue("mexc", B(21, 40))]);

    [Theory]
    [InlineData("2026-12-28T12:59:00Z", "2026-12-21", false)]   // Monday, before 13:00
    [InlineData("2026-12-28T13:00:00Z", "2026-12-21", true)]
    [InlineData("2026-12-27T23:59:00Z", "2026-12-14", true)]    // Sunday still reports the week before
    public void WeekWindow_IsMondayToMonday(string now, string from, bool due)
    {
        var utc = DateTimeOffset.Parse(now).UtcDateTime;
        Assert.Equal(from, WeekWindow.LastFull(utc).FromUtc.ToString("yyyy-MM-dd"));
        Assert.Equal(due, WeekWindow.IsDue(utc));
    }

    [Fact]
    public void Depth_SplitsNormalAndBreach()
    {
        var v = Report().Venues[0];
        Assert.Equal(8000m, v.DepthNormal!.BidNear);
        Assert.Equal(3000m, v.DepthInBreach!.BidNear);
        Assert.Equal(10000m, v.DepthNormal.BidFar);
        Assert.Equal(10000m, v.DepthInBreach.BidFar);
        Assert.Equal(20, v.Breaches.TotalMinutes);
        Assert.Equal(80m, v.Summary.Totals.UptimePct);
    }

    [Fact]
    public void SharedEpisodes_CountOverlapsAcrossVenuesOnly()
    {
        var r = WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddDays(7), [
            Venue("gate", B(20, 40), B(50, 60), B(90, null)),
            Venue("mexc", B(30, 45), B(60, 70), B(95, null))]);   // 50-60 and 60-70 only touch
        Assert.Equal(2, r.SharedBreachEpisodes);
        Assert.True(r.Venues[0].Breaches.OpenAtEnd);
    }

    [Fact]
    public void BreachStartedBeforeTheWeek_IsClipped()
    {
        var r = WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddDays(7), [Venue("gate", B(-500, 40))]);
        Assert.Equal(40, r.Venues[0].Breaches.TotalMinutes);
    }

    [Fact]
    public async Task Summary_WithKnownNumbers_IsKept()
    {
        var text = "GATE was within target 80% of the time, against 90% required. Sell-side depth of $5,000 was met 80.0% of the time. Ask why.";
        var llm = new FakeLlm($$"""{"summary": "{{text}}"}""");
        Assert.Equal($"{text} {ReportSummaryWriter.Findings(Report())} {ReportSummaryWriter.Question(Report())}", await Writer(llm).WriteAsync(Report(), CancellationToken.None));
        Assert.Equal(1, llm.Calls);
    }

    [Fact]
    public async Task Facts_RoundLikeThePage()
    {
        // 5,139 valid seconds of 6,000 = 85.65%: the page shows 85.7%, so the LLM must get 85.7 too
        var minutes = new List<WatchdogMinute> { new() { KpiTargetId = 7, MinuteUtc = Mon, SamplesTotal = 5139, SamplesValid = 5139, SamplesWithinTarget = 5139 } };
        var r = WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddMinutes(100), [new VenueInput("gate", "CGPT", Target, minutes, [])]);
        var llm = new FakeLlm("""{"summary": "Coverage was 85.7%."}""");

        Assert.Contains("85.7%", ReportHtml.Render(r, null));
        Assert.Equal($"Coverage was 85.7%. {ReportSummaryWriter.Findings(r)} {ReportSummaryWriter.Question(r)}", await Writer(llm).WriteAsync(r, CancellationToken.None));
    }

    [Theory]
    [InlineData("""{"summary": "Depth fell by 62.5% during breaches."}""")]   // a number we never gave it
    [InlineData("not json")]
    [InlineData(null)]                                                          // Groq is down
    public async Task Summary_Unusable_IsDroppedAfterTwoTries(string? reply)
    {
        var llm = new FakeLlm(reply);
        Assert.Null(await Writer(llm).WriteAsync(Report(), CancellationToken.None));
        Assert.Equal(2, llm.Calls);
    }

    [Fact]
    public void Html_EncodesText_AndWorksWithoutSummary()
    {
        var html = ReportHtml.Render(Report(), null);
        Assert.Contains("test &lt;b&gt;", html);
        Assert.Contains("$8,000 → $3,000", html);
        Assert.Contains("&lt;script&gt;", ReportHtml.Render(Report(), "<script>"));
        Assert.Contains("</ul><h2>Targets and method</h2><ul>", html);
    }

    private static ReportSummaryWriter Writer(ILlmClient llm) => new(llm, NullLogger<ReportSummaryWriter>.Instance);

    private sealed class FakeLlm(string? reply) : ILlmClient
    {
        public int Calls { get; private set; }
        public Task<LlmResult> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Calls++;
            return reply is null ? throw new LlmException("down") : Task.FromResult(new LlmResult(reply, "stop", 1, 1));
        }
    }

    [Fact]
    public void Question_OnlyMentionsWhatHappened()
    {
        WeeklyReport Build(params VenueInput[] v) => WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddDays(7), v);

        Assert.Contains("the 1 episode when", ReportSummaryWriter.Question(Report()));

        var separate = ReportSummaryWriter.Question(Build(Venue("gate", B(20, 40)), Venue("mexc", B(50, 60))));
        Assert.DoesNotContain("same time", separate);
        Assert.Contains("sell-side depth on MEXC", separate);

        var good = new VenueInput("gate", "CGPT", Target, [M(Mon, 60, 8000, 18000)], []);
        Assert.Contains("hold these levels", ReportSummaryWriter.Question(Build(good)));
    }

    [Fact]
    public void VenueInBreachThroughout_IsLeftOutOfSharedEpisodes()
    {
        var failing = new VenueInput("mexc", "CGPT", Target,
            Enumerable.Range(0, 200).Select(i => M(Mon.AddMinutes(i), 0, 100, 300)).ToList(), [B(0, null)]);
        var r = WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddDays(7), [Venue("gate", B(20, 40)), failing]);

        Assert.True(r.Venues[1].InBreachThroughout);
        Assert.Null(r.SharedBreachEpisodes);
        Assert.DoesNotContain("episode", ReportSummaryWriter.Question(r));
    }

    [Fact]
    public void Findings_NeverSayACheckFailed_WhenItMetTheRequirement()
    {
        var m = new WatchdogMinute
        {
            KpiTargetId = 7,
            MinuteUtc = Mon,
            SamplesTotal = 1000,
            SamplesValid = 1000,
            SamplesWithinTarget = 892,
            SamplesSpreadOk = 969,
            SamplesBidDepthOk = 913,
            SamplesAskDepthOk = 923
        };
        var text = ReportSummaryWriter.Findings(
            WeeklyReportBuilder.Build("CGPT", Mon, Mon.AddDays(7), [new VenueInput("gate", "CGPT", Target, [m], [])]));

        Assert.Contains("The lowest was buy-side depth, at 91.3%", text);
        Assert.DoesNotContain("weakest", text);
    }
}