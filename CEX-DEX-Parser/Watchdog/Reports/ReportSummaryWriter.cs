using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CEX_DEX_Parser.Services.LLM;
using CEX_DEX_Parser.Watchdog.Kpi;

namespace CEX_DEX_Parser.Watchdog.Reports;

/// <summary>Asks the LLM for 3 sentences. Returns null rather than anything unverified.</summary>
public sealed partial class ReportSummaryWriter(ILlmClient llm, ILogger<ReportSummaryWriter> logger)
{
    private const int Attempts = 2;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string System = """
    You write the opening paragraph of a weekly liquidity report for the founder of a crypto token.
    You receive a JSON object of facts that were already computed.

    Write exactly 2 short sentences in plain English:
    1. How much of the time liquidity was within target on each exchange, and what the requirement was.
    2. For each exchange where metRequirement is false, name its weakest check and how much of the time it was met. If every exchange met the requirement, say that instead.

    Rules:
    - Copy numbers exactly as they appear. Never calculate, round, add or compare numbers yourself.
    - Write every number in digits.
    - Do not state causes, and do not blame anyone: the data shows order books, not who placed the orders.
    - Say "target", never "contract". Never say "uptime": readers would think the exchange was offline.
    - Describe only what the facts say. No questions, no advice, no trading advice.
    - Reply with ONE JSON object and nothing else: {"summary": "..."}
    """;

    public async Task<string?> WriteAsync(WeeklyReport report, CancellationToken ct)
    {
        var facts = JsonSerializer.Serialize(Facts(report), Json);

        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                var result = await llm.CompleteAsync(System, $"<facts>\n{facts}\n</facts>", ct);
                var text = Parse(result.Text);
                if (text is null)
                {
                    logger.LogWarning("Report summary attempt {Attempt}: no usable JSON", attempt);
                    continue;
                }

                var unknown = UnknownNumbers(text, facts);
                if (unknown.Count == 0) return $"{text} {Question(report)}";
                logger.LogWarning("Report summary attempt {Attempt}: numbers not in the facts: {Numbers}",
                    attempt, string.Join(", ", unknown));
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Report summary attempt {Attempt} failed", attempt);
            }
        }
        return null;   // the report still goes out, without this paragraph
    }

    /// <summary>Numbers in <paramref name="text"/> that appear nowhere in <paramref name="facts"/>.</summary>
    public static IReadOnlyList<decimal> UnknownNumbers(string text, string facts)
    {
        var known = Numbers(facts).ToHashSet();
        return Numbers(text).Where(n => !known.Contains(n)).Distinct().ToList();
    }

    private static IEnumerable<decimal> Numbers(string s) =>
        NumberPattern().Matches(s).Select(m =>
            decimal.Parse(m.Value.Replace(",", ""), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));

    [GeneratedRegex(@"\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?")]
    private static partial Regex NumberPattern();

    private static string? Parse(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try
        {
            var summary = JsonSerializer.Deserialize<Reply>(text[start..(end + 1)], Json)?.Summary?.Trim();
            return string.IsNullOrEmpty(summary) || summary.Length > 900 ? null : summary;
        }
        catch (JsonException) { return null; }
    }

    private sealed record Reply(string? Summary);

    private static object Facts(WeeklyReport r) => new
    {
        r.Token,
        From = r.FromUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        To = r.ToUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Exchanges = r.Venues.Select(v => new
        {
            Name = v.Venue.ToUpperInvariant(),
            MonitoringCoveragePct = R1(v.Summary.CoveragePct),
            TimeWithinTargetPct = R1(v.Summary.Totals.UptimePct),
            RequiredTimeWithinTargetPct = R1(v.Target.MinUptimePct),
            MetRequirement = v.Summary.MeetsUptimeTarget,
            WeakestCheck = Weakest(v.Summary.Totals).Name,
            WeakestCheckOkPct = Weakest(v.Summary.Totals).Pct,
            SpreadOkPct = R1(v.Summary.Totals.SpreadOkPct),
            BuySideDepthOkPct = R1(v.Summary.Totals.BidOkPct),
            SellSideDepthOkPct = R1(v.Summary.Totals.AskOkPct),
            MinDepthUsdPerSide = Math.Round(v.Target.MinDepthUsdPerSide, MidpointRounding.AwayFromZero),
            DepthBandPct = R1(v.Target.DepthBandPct),
            BreachCount = v.Breaches.Count,
            LongestBreach = ReportHtml.Duration(v.Breaches.LongestMinutes)
        })
    };

    private static decimal? R1(decimal? v) =>
        v is { } x ? Math.Round(x, 1, MidpointRounding.AwayFromZero) : null;   // same rounding as the page

    /// <summary>Written here, not by the LLM: a question can carry a false claim that no number check would catch.</summary>
    public static string Question(WeeklyReport r)
    {
        if (r.SharedBreachEpisodes == 1)
            return "Ask your market maker what happened in the 1 episode when liquidity fell below target on more than one exchange at the same time.";
        if (r.SharedBreachEpisodes > 1)
            return $"Ask your market maker what happened in the {r.SharedBreachEpisodes} episodes when liquidity fell below target on more than one exchange at the same time.";

        var missed = r.Venues.Where(v => v.Summary.MeetsUptimeTarget == false)
            .Select(v => $"{Weakest(v.Summary.Totals).Name} on {v.Venue.ToUpperInvariant()}").ToList();
        return missed.Count > 0
            ? $"Ask your market maker what is behind the results for {string.Join(", and for ", missed)}."
            : "Ask your market maker whether they expect to hold these levels next week.";
    }

    /// <summary>The check with the lowest percentage. Checks that tie are all named.</summary>
    private static (string Name, decimal? Pct) Weakest(KpiTotals t)
    {
        (string Name, decimal? Pct)[] checks =
            [("spread", R1(t.SpreadOkPct)), ("buy-side depth", R1(t.BidOkPct)), ("sell-side depth", R1(t.AskOkPct))];
        var min = checks.Min(c => c.Pct);
        return (string.Join(" and ", checks.Where(c => c.Pct == min).Select(c => c.Name)), min);
    }
}