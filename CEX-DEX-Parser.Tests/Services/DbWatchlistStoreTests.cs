using CEX_DEX_Parser.Data;
using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

public class DbWatchlistStoreTests
{
    private static readonly DateTime Dec1 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Jan1 = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static AppDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var db = new AppDbContext(options);
        db.Database.EnsureCreated();   // applies HasData → venues 1 and 2
        return db;
    }

    private static async Task<Pair> AddPairAsync(AppDbContext db, bool active = true)
    {
        var pair = new Pair
        {
            Token = new Token { Symbol = "XYZ", Name = "XYZ" },
            VenueId = 1,
            VenueSymbol = $"XYZ_{Guid.NewGuid():N}"[..12],
            IsActive = active
        };
        db.Pairs.Add(pair);
        await db.SaveChangesAsync();
        return pair;
    }

    private static KpiTarget Target(int pairId, DateTime from, decimal spread = 150) => new()
    {
        PairId = pairId,
        MaxSpreadBps = spread,
        SpreadOrderSizeUsd = 1000,
        DepthBandPct = 2,
        MinDepthUsdPerSide = 5000,
        MinUptimePct = 90,
        EffectiveFrom = from
    };

    [Fact]
    public async Task GetActive_ReturnsTargetInsideWindow()
    {
        await using var db = NewDb();
        var store = new DbWatchlistStore(db);
        var pair = await AddPairAsync(db);
        await store.SetTargetAsync(Target(pair.Id, Dec1));

        var result = await store.GetActiveAsync(Dec1.AddDays(5));

        var row = Assert.Single(result);
        Assert.Equal("gate", row.VenueCode);
        Assert.Equal(150m, row.MaxSpreadBps);
    }

    [Fact]
    public async Task GetActive_BeforeTargetStarts_ReturnsNothing()
    {
        await using var db = NewDb();
        var store = new DbWatchlistStore(db);
        var pair = await AddPairAsync(db);
        await store.SetTargetAsync(Target(pair.Id, Dec1));

        Assert.Empty(await store.GetActiveAsync(Dec1.AddSeconds(-1)));
    }

    [Fact]
    public async Task GetActive_SkipsInactivePairs()
    {
        await using var db = NewDb();
        var store = new DbWatchlistStore(db);
        var pair = await AddPairAsync(db, active: false);
        await store.SetTargetAsync(Target(pair.Id, Dec1));

        Assert.Empty(await store.GetActiveAsync(Dec1.AddDays(1)));
    }

    [Fact]
    public async Task SetTarget_ClosesPrevious_AndHistoryStaysQueryable()
    {
        await using var db = NewDb();
        var store = new DbWatchlistStore(db);
        var pair = await AddPairAsync(db);
        await store.SetTargetAsync(Target(pair.Id, Dec1, spread: 150));
        await store.SetTargetAsync(Target(pair.Id, Jan1, spread: 100));

        Assert.Equal(150m, Assert.Single(await store.GetActiveAsync(Dec1.AddDays(15))).MaxSpreadBps);
        Assert.Equal(100m, Assert.Single(await store.GetActiveAsync(Jan1.AddDays(15))).MaxSpreadBps);
        Assert.Equal(1, await db.KpiTargets.CountAsync(t => t.EffectiveTo == null));
    }

    [Fact]
    public async Task SetTarget_StartingBeforeCurrent_Throws()
    {
        await using var db = NewDb();
        var store = new DbWatchlistStore(db);
        var pair = await AddPairAsync(db);
        await store.SetTargetAsync(Target(pair.Id, Jan1));

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SetTargetAsync(Target(pair.Id, Dec1)));
    }
}