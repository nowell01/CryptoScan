using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Kpi;
using static System.FormattableString;

namespace CEX_DEX_Parser.Watchdog.Alerts;

public static class BreachMessages
{
    public static string Opened(WatchedPair p, WatchdogBreach b, IReadOnlyList<WatchdogMinute> minutes, DateTime nowUtc)
    {
        var t = KpiTotals.From(minutes.Where(m => m.MinuteUtc >= b.StartedUtc));
        var mins = (int)(nowUtc - b.StartedUtc).TotalMinutes;

        return Invariant($"🔴 Breach: {p.TokenSymbol}/{p.QuoteAsset} on {p.VenueCode.ToUpperInvariant()}\n") +
               Invariant($"Since {b.StartedUtc:HH:mm} UTC ({mins} min)\n") +
               Invariant($"Within contract: {Fmt(t.UptimePct)} of seconds\n\n") +
               Kpis(p, t);
    }

    public static string Resolved(WatchedPair p, WatchdogBreach b, IReadOnlyList<WatchdogMinute> minutes)
    {
        var end = b.EndedUtc!.Value;
        var t = KpiTotals.From(minutes.Where(m => m.MinuteUtc >= b.StartedUtc && m.MinuteUtc < end));
        var mins = (int)(end - b.StartedUtc).TotalMinutes;

        return Invariant($"🟢 Resolved: {p.TokenSymbol}/{p.QuoteAsset} on {p.VenueCode.ToUpperInvariant()}\n") +
               Invariant($"{b.StartedUtc:HH:mm}–{end:HH:mm} UTC ({mins} min)\n") +
               Invariant($"Within contract during breach: {Fmt(t.UptimePct)}\n\n") +
               Kpis(p, t);
    }

    private static string Kpis(WatchedPair p, KpiTotals t) =>
        Invariant($"• Spread ≤ {p.MaxSpreadBps:0.##} bps at ${p.SpreadOrderSizeUsd:N0}: {Fmt(t.SpreadOkPct)}\n") +
        Invariant($"• Bid depth ≥ ${p.MinDepthUsdPerSide:N0} within ±{p.DepthBandPct:0.##}%: {Fmt(t.BidOkPct)}\n") +
        Invariant($"• Ask depth ≥ ${p.MinDepthUsdPerSide:N0} within ±{p.DepthBandPct:0.##}%: {Fmt(t.AskOkPct)}");

    private static string Fmt(decimal? pct) => pct is { } v ? Invariant($"{v:0.#}%") : "n/a";
}