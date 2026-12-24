using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Data;

/// <summary>One token and the symbol it trades under on each venue, e.g. { "gate": "ABC_USDT", "mexc": "ABCUSDT" }.</summary>
public sealed class WatchlistEntry
{
    public string Symbol { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<string, string> Venues { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>The KPI target given to a seeded pair that has none yet. Not a client contract.</summary>
public sealed class DefaultKpiTarget
{
    public decimal MaxSpreadBps { get; set; } = 150m;
    public decimal SpreadOrderSizeUsd { get; set; } = 1_000m;
    public decimal DepthBandPct { get; set; } = 2m;
    public decimal MinDepthUsdPerSide { get; set; } = 5_000m;
    public decimal MinUptimePct { get; set; } = 90m;
}

public sealed record SeedResult(int TokensAdded, int PairsAdded, int TargetsAdded, IReadOnlyList<string> Skipped);

/// <summary>
/// Adds the watchlist from configuration (watchdog-watchlist.json) in any environment.
/// Safe to run on every start: it only adds what is missing. It never deletes, never
/// re-activates a paused pair and never replaces a target that is already in force.
/// </summary>
public static class WatchlistSeeder
{
    public const string ContractRef = "Watchdog default target (not a client contract)";

    public static async Task<SeedResult> SeedAsync(
        AppDbContext db, IWatchlistStore store,
        IReadOnlyList<WatchlistEntry> entries, DefaultKpiTarget target,
        DateTime nowUtc, CancellationToken ct = default)
    {
        var skipped = new List<string>();
        int tokensAdded = 0, pairsAdded = 0, targetsAdded = 0;

        var venues = await db.Venues.AsNoTracking().ToDictionaryAsync(v => v.Code, v => v.Id, StringComparer.OrdinalIgnoreCase, ct);
        var effectiveFrom = new DateTime(nowUtc.Ticks - nowUtc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);

        foreach (var entry in entries)
        {
            var symbol = entry.Symbol.Trim();
            if (symbol.Length == 0) { skipped.Add("(entry without a symbol)"); continue; }

            var token = await db.Tokens.FirstOrDefaultAsync(t => t.Symbol.ToUpper() == symbol.ToUpper(), ct);
            if (token is null)
            {
                token = new Token { Symbol = symbol.ToUpperInvariant(), Name = string.IsNullOrWhiteSpace(entry.Name) ? symbol : entry.Name.Trim() };
                db.Tokens.Add(token);
                await db.SaveChangesAsync(ct);
                tokensAdded++;
            }

            foreach (var (venueCode, rawVenueSymbol) in entry.Venues)
            {
                var venueSymbol = rawVenueSymbol.Trim();
                if (!venues.TryGetValue(venueCode, out var venueId))
                {
                    skipped.Add($"{symbol} on {venueCode}: unknown venue");
                    continue;
                }
                if (venueSymbol.Length == 0)
                {
                    skipped.Add($"{symbol} on {venueCode}: empty symbol");
                    continue;
                }

                var pair = await db.Pairs.FirstOrDefaultAsync(p => p.VenueId == venueId && p.VenueSymbol == venueSymbol, ct);
                if (pair is null)
                {
                    pair = new Pair { TokenId = token.Id, VenueId = venueId, VenueSymbol = venueSymbol };
                    db.Pairs.Add(pair);
                    await db.SaveChangesAsync(ct);
                    pairsAdded++;
                }

                var hasCurrent = await db.KpiTargets.AnyAsync(t => t.PairId == pair.Id && t.EffectiveTo == null, ct);
                if (hasCurrent) continue;

                await store.SetTargetAsync(new KpiTarget
                {
                    PairId = pair.Id,
                    MaxSpreadBps = target.MaxSpreadBps,
                    SpreadOrderSizeUsd = target.SpreadOrderSizeUsd,
                    DepthBandPct = target.DepthBandPct,
                    MinDepthUsdPerSide = target.MinDepthUsdPerSide,
                    MinUptimePct = target.MinUptimePct,
                    EffectiveFrom = effectiveFrom,
                    ContractRef = ContractRef
                }, ct);
                targetsAdded++;
            }
        }

        return new SeedResult(tokensAdded, pairsAdded, targetsAdded, skipped);
    }
}