using System.Globalization;
using System.Net;
using System.Text;

namespace CEX_DEX_Parser.Watchdog.Reports;

public static class ReportHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const long MinDaySeconds = 3600;          // hide days with less data than this
    private const long FullDaySeconds = 86_400 * 9 / 10;    // below this, show the hours of data

    public static string Render(WeeklyReport r, string? summary)
    {
        var sb = new StringBuilder();
        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{E(r.Token)}} liquidity report</title>
            <style>
              body{font:16px/1.5 system-ui,sans-serif;color:#1c2430;max-width:760px;margin:32px auto;padding:0 16px}
              h1{font-size:26px;margin:0} h2{font-size:19px;margin:32px 0 8px} .muted{color:#5b6675;font-size:14px}
              .wrap{overflow-x:auto} table{border-collapse:collapse;width:100%} th,td{padding:8px;border-bottom:1px solid #dde2e8;text-align:right}
              th:first-child,td:first-child{text-align:left} th{font-size:14px;color:#5b6675} .bad{color:#b3261e;font-weight:600} .ok{color:#1b6e3c;font-weight:600}
            </style></head><body>
            <h1>{{E(r.Token)}} liquidity report</h1>
            <p class="muted">{{Period(r)}} (UTC)</p>
            """);

        if (r.DataFromUtc > r.FromUtc)
            sb.Append($"<p class=\"muted\">Data for this report starts on {Stamp(r.DataFromUtc)} UTC. Percentages cover the time from then on.</p>");

        if (summary is not null) sb.Append($"<p>{E(summary)}</p>");

        Table(sb, "Results", r, [
            ("Time within target", v => Judge(v.Summary.Totals.UptimePct, v.Target.MinUptimePct)),
            ("Time out of target", v => v.Summary.Totals.Valid == 0 ? "no data" : Duration(OutOfTargetMinutes(v))),
            ("Required", v => Pct(v.Target.MinUptimePct)),
            ("Spread OK", v => Pct(v.Summary.Totals.SpreadOkPct)),
            ("Buy-side depth OK", v => Pct(v.Summary.Totals.BidOkPct)),
            ("Sell-side depth OK", v => Pct(v.Summary.Totals.AskOkPct)),
            ("Monitoring coverage", v => Pct(v.Summary.CoverageSinceDataPct)),
        ]);

        Table(sb, "Breaches", r, [
            ("Number", v => v.Breaches.Count.ToString(Inv)),
            ("Total time in breaches", v => Duration(v.Breaches.TotalMinutes)),
            ("Longest", v => Duration(v.Breaches.LongestMinutes)),
            ("Still open at the end", v => v.Breaches.OpenAtEnd ? "yes" : "no"),
        ]);

        foreach (var v in r.Venues.Where(v => v.InBreachThroughout))
            sb.Append($"<p>{E(v.Venue.ToUpperInvariant())} was in breach for practically the whole period.</p>");
        if (r.SharedBreachEpisodes is { } shared)
            sb.Append($"<p>Episodes that hit more than one exchange at the same time: <strong>{shared}</strong></p>");

        if (r.Venues.Any(v => v.DepthInBreach is not null))
        {
            Table(sb, "Average depth: outside breaches → during breaches", r, [
                ("Buy side, within ±2%", v => Shift(v, z => z.BidNear)),
                ("Sell side, within ±2%", v => Shift(v, z => z.AskNear)),
                ("Buy side, 2% to 5% away", v => Shift(v, z => z.BidFar)),
                ("Sell side, 2% to 5% away", v => Shift(v, z => z.AskFar)),
            ]);
            if (r.Venues.Any(v => v.DepthNormal is null))
                sb.Append($"<p class=\"muted\">n/a before the arrow: under {WeeklyReportBuilder.MinNormalMinutes} minutes outside a breach, too little to compare with.</p>");
            if (r.Venues.Any(v => v.DepthNormal is not null && v.DepthInBreach is not null))
                sb.Append("<p class=\"muted\">If the 2% to 5% zone grows while ±2% shrinks, orders moved further from the price. If it stays flat, they were filled, cancelled or moved beyond 5%.</p>");
        }

        var days = r.Venues.SelectMany(v => v.Summary.Days.Where(d => d.ValidSeconds >= MinDaySeconds).Select(d => d.DateUtc))
    .Distinct().Order().ToList();
        if (days.Count > 0)
            Table(sb, "Time within target by day", r, days.Select(day =>
                (day.ToString("ddd d MMM", Inv), (Func<VenueReport, string>)(v => Day(v, day)))).ToList());

        sb.Append("<h2>Worst hours</h2><ul>");
        foreach (var v in r.Venues)
        {
            var name = E(v.Venue.ToUpperInvariant());
            var s = v.Summary;
            if (s.WorstHours.Count > 0 && s.HoursTiedAtWorst > s.WorstHours.Count && s.WorstHours[0].Totals.UptimePct < 100)
            {
                // More ties than we list: naming the first 3 would suggest they were special.
                sb.Append($"<li>{name}: {Pct(s.WorstHours[0].Totals.UptimePct)} within target in {s.HoursTiedAtWorst.ToString(Inv)} of {s.RankedHours.ToString(Inv)} hours</li>");
                continue;
            }
            foreach (var h in s.WorstHours.Where(h => h.Totals.UptimePct < 100))
                sb.Append($"<li>{name}, {Stamp(h.StartUtc)} UTC: {Pct(h.Totals.UptimePct)} within target</li>");
        }

        sb.Append("</ul><h2>Targets and method</h2><ul>");
        foreach (var v in r.Venues)
        {
            var t = v.Target;
            sb.Append($"<li>{E(v.Venue.ToUpperInvariant())} {E(v.Symbol)}: spread up to {Num(t.MaxSpreadBps)} bps on a {Usd(t.SpreadOrderSizeUsd)} order, " +
                      $"and at least {Usd(t.MinDepthUsdPerSide)} per side within ±{Num(t.DepthBandPct)}%. " +
                      $"Source: {E(t.ContractRef ?? "our benchmark")}." +
                      (v.TargetChanged ? " The target changed during this period; each minute was judged by the target in force then." : "") + "</li>");
        }
        sb.Append("""
            <li>Order books are sampled every second. A second counts only when our copy of the book was valid; our own gaps lower coverage, not the result.</li>
            <li>A breach opens after 10 failing minutes in a row and closes after 3 good ones. A minute fails when liquidity was below target for more than half of it. Shorter misses count as time out of target, not as breaches.</li>
            <li>Order books do not show who placed an order or why it was removed.</li>
            </ul><p class="muted">Monitoring data, not trading advice. CryptoScan Liquidity Watchdog.</p></body></html>
            """);

        return sb.ToString();
    }

    /// <summary>Plain text for the Telegram caption.</summary>
    public static string Caption(WeeklyReport r) =>
        $"📊 {r.Token} liquidity report, {Period(r)}\n" + string.Join("\n", r.Venues.Select(v =>
            $"{v.Venue.ToUpperInvariant()}: {Pct(v.Summary.Totals.UptimePct)} within target, " +
            $"{v.Breaches.Count.ToString(Inv)} breaches, {Pct(v.Summary.CoveragePct)} coverage"));

    private static void Table(StringBuilder sb, string title, WeeklyReport r,
        IReadOnlyList<(string Label, Func<VenueReport, string> Cell)> rows)
    {
        sb.Append($"<h2>{title}</h2><div class=\"wrap\"><table><tr><th></th>");
        foreach (var v in r.Venues) sb.Append($"<th>{E(v.Venue.ToUpperInvariant())}</th>");
        sb.Append("</tr>");
        foreach (var (label, cell) in rows)
        {
            sb.Append($"<tr><td>{label}</td>");
            foreach (var v in r.Venues) sb.Append($"<td>{cell(v)}</td>");
            sb.Append("</tr>");
        }
        sb.Append("</table></div>");
    }

    private static string Shift(VenueReport v, Func<DepthZones, decimal> pick) =>
        $"{(v.DepthNormal is { } n ? Usd(pick(n)) : "n/a")} → {(v.DepthInBreach is { } b ? Usd(pick(b)) : "n/a")}";

    private static string Judge(decimal? value, decimal required) => value is { } x
        ? $"<span class=\"{(x >= required ? "ok" : "bad")}\">{Pct(x)}</span>" : "no data";

    private static string Period(WeeklyReport r) =>
        $"{r.DataFromUtc.ToString(r.DataFromUtc > r.FromUtc ? "d MMM HH:mm" : "d MMM", Inv)} to {r.ToUtc.AddTicks(-1).ToString("d MMM yyyy", Inv)}";
    private static string Stamp(DateTime t) => t.ToString("ddd d MMM HH:mm", Inv);

    private static int OutOfTargetMinutes(VenueReport v) =>
        (int)Math.Round((v.Summary.Totals.Valid - v.Summary.Totals.Within) / 60m, MidpointRounding.AwayFromZero);

    private static string Day(VenueReport v, DateOnly day)
    {
        var d = v.Summary.Days.FirstOrDefault(d => d.DateUtc == day);
        if (d is null || d.ValidSeconds < MinDaySeconds) return "no data";
        var cell = Judge(d.UptimePct, v.Target.MinUptimePct);
        return d.ValidSeconds >= FullDaySeconds ? cell
            : $"{cell} <span class=\"muted\">({(d.ValidSeconds / 3600m).ToString("0.#", Inv)} h of data)</span>";
    }

    internal static string Duration(int minutes) =>
        minutes < 60 ? $"{minutes.ToString(Inv)} min" : $"{(minutes / 60).ToString(Inv)} h {(minutes % 60).ToString(Inv)} min";

    private static string Pct(decimal? v) => v is { } x ? x.ToString("0.0", Inv) + "%" : "n/a";
    private static string Usd(decimal v) => "$" + v.ToString("N0", Inv);
    private static string Num(decimal v) => v.ToString("0.##", Inv);
    private static string E(string s) => WebUtility.HtmlEncode(s);
}