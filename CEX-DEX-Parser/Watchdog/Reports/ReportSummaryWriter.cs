using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CEX_DEX_Parser.Services.LLM;

namespace CEX_DEX_Parser.Watchdog.Reports;

/// <summary>Asks the LLM for 3 sentences. Returns null rather than anything unverified.</summary>
public sealed partial class ReportSummaryWriter(ILlmClient llm, ILogger<ReportSummaryWriter> logger)
{
    private const int Attempts = 2;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string System = """
        You write the opening paragraph of a weekly liquidity report for the founder of a crypto token.
        You receive a JSON object of facts that were already computed.

        Rules:
        - Write exactly 3 short sentences in plain English: the overall result, the weakest point, and what to ask about.
        - Copy numbers exactly as they appear. Never calculate, round, add or compare numbers yourself.
        - Write every number in digits.
        - Do not state causes, and do not blame a market maker: the data shows order books, not who placed the orders.
        - Say "target", never "contract". No trading advice.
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
                if (unknown.Count == 0) return text;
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
        BreachEpisodesOnSeveralExchangesAtOnce = r.SharedBreachEpisodes,
        Exchanges = r.Venues.Select(v => new
        {
            Name = v.Venue.ToUpperInvariant(),
            MonitoringCoveragePct = R1(v.Summary.CoveragePct),
            TimeWithinTargetPct = R1(v.Summary.Totals.UptimePct),
            RequiredTimeWithinTargetPct = R1(v.Target.MinUptimePct),
            v.Summary.MeetsUptimeTarget,
            SpreadOkPct = R1(v.Summary.Totals.SpreadOkPct),
            BuySideDepthOkPct = R1(v.Summary.Totals.BidOkPct),
            SellSideDepthOkPct = R1(v.Summary.Totals.AskOkPct),
            MinDepthUsdPerSide = Math.Round(v.Target.MinDepthUsdPerSide, MidpointRounding.AwayFromZero),
            DepthBandPct = R1(v.Target.DepthBandPct),
            BreachCount = v.Breaches.Count,
            LongestBreachMinutes = v.Breaches.LongestMinutes
        })
    };

    private static decimal? R1(decimal? v) =>
        v is { } x ? Math.Round(x, 1, MidpointRounding.AwayFromZero) : null;   // same rounding as the page
}