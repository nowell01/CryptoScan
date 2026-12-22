using System.Globalization;
using System.Net;
using System.Text;

namespace CEX_DEX_Parser.Watchdog.Reports;

public static class ReportHtml
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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

        if (summary is not null) sb.Append($"<p>{E(summary)}</p>");

        Table(sb, "Results", r, [
            ("Time within target", v => Judge(v.Summary.Totals.UptimePct, v.Target.MinUptimePct)),
            ("Required", v => Pct(v.Target.MinUptimePct)),
            ("Spread OK", v => Pct(v.Summary.Totals.SpreadOkPct)),
            ("Buy-side depth OK", v => Pct(v.Summary.Totals.BidOkPct)),
            ("Sell-side depth OK", v => Pct(v.Summary.Totals.AskOkPct)),
            ("Monitoring coverage", v => Pct(v.Summary.CoveragePct)),
        ]);

        Table(sb, "Breaches", r, [
            ("Number", v => v.Breaches.Count.ToString(Inv)),
            ("Total time", v => Duration(v.Breaches.TotalMinutes)),
            ("Longest", v => Duration(v.Breaches.LongestMinutes)),
            ("Still open at the end", v => v.Breaches.OpenAtEnd ? "yes" : "no"),
        ]);
        if (r.Venues.Count > 1)
            sb.Append($"<p>Episodes that hit more than one exchange at the same time: <strong>{r.SharedBreachEpisodes}</strong></p>");

        if (r.Venues.Any(v => v.DepthInBreach is not null))
        {
            Table(sb, "Average depth: normal → during breaches", r, [
                ("Buy side, within ±2%", v => Shift(v, z => z.BidNear)),
                ("Sell side, within ±2%", v => Shift(v, z => z.AskNear)),
                ("Buy side, 2% to 5% away", v => Shift(v, z => z.BidFar)),
                ("Sell side, 2% to 5% away", v => Shift(v, z => z.AskFar)),
            ]);
            sb.Append("<p class=\"muted\">If the 2% to 5% zone grows while ±2% shrinks, orders moved further from the price. If it stays flat, they were filled, cancelled or moved beyond 5%.</p>");
        }

        var days = r.Venues.SelectMany(v => v.Summary.Days.Select(d => d.DateUtc)).Distinct().Order().ToList();
        Table(sb, "Time within target by day", r, days.Select(day =>
            (day.ToString("ddd d MMM", Inv), (Func<VenueReport, string>)(v =>
                Judge(v.Summary.Days.FirstOrDefault(d => d.DateUtc == day)?.UptimePct, v.Target.MinUptimePct)))).ToList());

        sb.Append("<h2>Worst hours</h2><ul>");
        foreach (var v in r.Venues)
            foreach (var h in v.Summary.WorstHours.Where(h => h.Totals.UptimePct < 100))
                sb.Append($"<li>{E(v.Venue.ToUpperInvariant())}, {h.StartUtc.ToString("ddd d MMM HH:mm", Inv)} UTC: {Pct(h.Totals.UptimePct)} within target</li>");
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
            <li>A breach opens after 10 failing minutes in a row and closes after 3 good ones.</li>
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
        $"{r.FromUtc.ToString("d MMM", Inv)} to {r.ToUtc.AddTicks(-1).ToString("d MMM yyyy", Inv)}";

    internal static string Duration(int minutes) =>
        minutes < 60 ? $"{minutes.ToString(Inv)} min" : $"{(minutes / 60).ToString(Inv)} h {(minutes % 60).ToString(Inv)} min";

    private static string Pct(decimal? v) => v is { } x ? x.ToString("0.0", Inv) + "%" : "n/a";
    private static string Usd(decimal v) => "$" + v.ToString("N0", Inv);
    private static string Num(decimal v) => v.ToString("0.##", Inv);
    private static string E(string s) => WebUtility.HtmlEncode(s);
}