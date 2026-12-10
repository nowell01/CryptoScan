using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Data;

public static class WatchlistDevSeeder
{
    public static async Task SeedAsync(AppDbContext db, IWatchlistStore store, CancellationToken ct = default)
    {
        if (await db.Tokens.AnyAsync(ct)) return;   // run once

        // TODO: replace with a real small-cap listed on BOTH Gate and MEXC, so the collector gets real books
        var token = new Token { Symbol = "ChainGPT", Name = "ChainGPT Token", Chain = "bsc", ContractAddress = "0x9840652DC04fb9db2C43853633f0F62BE6f00f98" };
        var gate = new Pair { Token = token, VenueId = 1, VenueSymbol = "CGPT_USDT" };
        var mexc = new Pair { Token = token, VenueId = 2, VenueSymbol = "CGPTUSDT" };

        db.AddRange(token, gate, mexc);
        await db.SaveChangesAsync(ct);

        var from = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var pair in new[] { gate, mexc })
        {
            await store.SetTargetAsync(new KpiTarget
            {
                PairId = pair.Id,
                MaxSpreadBps = 150m,
                SpreadOrderSizeUsd = 1_000m,
                DepthBandPct = 2m,
                MinDepthUsdPerSide = 5_000m,
                MinUptimePct = 90m,
                EffectiveFrom = from,
                ContractRef = "dev seed (realistic, not a real contract)"
            }, ct);
        }
    }
}