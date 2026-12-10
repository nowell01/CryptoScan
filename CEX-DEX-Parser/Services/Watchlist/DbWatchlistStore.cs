using CEX_DEX_Parser.Data;
using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Services.Watchlist;

public sealed class DbWatchlistStore(AppDbContext db) : IWatchlistStore
{
    public async Task<IReadOnlyList<WatchedPair>> GetActiveAsync(DateTime asOfUtc, CancellationToken ct = default)
    {
        return await db.KpiTargets
            .AsNoTracking()
            .Where(t => t.Pair.IsActive
                     && t.EffectiveFrom <= asOfUtc
                     && (t.EffectiveTo == null || t.EffectiveTo > asOfUtc))
            .OrderBy(t => t.Pair.Venue.Code).ThenBy(t => t.Pair.VenueSymbol)
            .Select(t => new WatchedPair(
                t.PairId,
                t.Pair.Venue.Code,
                t.Pair.VenueSymbol,
                t.Pair.Token.Symbol,
                t.Pair.QuoteAsset,
                t.Id,
                t.MaxSpreadBps,
                t.SpreadOrderSizeUsd,
                t.DepthBandPct,
                t.MinDepthUsdPerSide,
                t.MinUptimePct))
            .ToListAsync(ct);
    }

    public async Task<KpiTarget> SetTargetAsync(KpiTarget target, CancellationToken ct = default)
    {
        var errors = KpiTargetValidator.Validate(target);
        if (errors.Count > 0) throw new ArgumentException(string.Join(" ", errors), nameof(target));

        if (!await db.Pairs.AnyAsync(p => p.Id == target.PairId, ct))
            throw new InvalidOperationException($"Pair {target.PairId} does not exist.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var current = await db.KpiTargets
            .SingleOrDefaultAsync(t => t.PairId == target.PairId && t.EffectiveTo == null, ct);

        if (current is not null)
        {
            if (target.EffectiveFrom <= current.EffectiveFrom)
                throw new InvalidOperationException("New target must start after the current one starts.");

            current.EffectiveTo = target.EffectiveFrom;
            await db.SaveChangesAsync(ct);          // 1) close the old target first
        }

        target.EffectiveTo = null;
        db.KpiTargets.Add(target);
        await db.SaveChangesAsync(ct);              // 2) then open the new one

        await tx.CommitAsync(ct);
        return target;
    }
}