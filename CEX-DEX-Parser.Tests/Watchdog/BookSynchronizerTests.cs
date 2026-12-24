using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class BookSynchronizerTests
{
    private static DepthDelta D(long first, long last, decimal? bid = null, decimal qty = 1m) =>
        new(first, last, bid is { } b ? [new PriceLevel(b, qty)] : [], []);

    private static BookSnapshot Snap(long id) =>
        new(id, [new PriceLevel(0.99m, 100m)], [new PriceLevel(1.01m, 100m)]);

    [Fact]
    public void BufferedDeltas_OlderOnesDropped_OverlappingOneApplied()
    {
        var s = new BookSynchronizer();
        s.OnDelta(D(95, 99));                 // fully inside snapshot → dropped
        s.OnDelta(D(100, 102, bid: 0.98m));   // overlaps 101 → applied
        s.OnDelta(D(103, 103));

        Assert.Equal(SyncResult.Synced, s.OnSnapshot(Snap(100)));
        Assert.Equal(103, s.Book.LastUpdateId);
        Assert.Equal(0.99m, s.Book.BestBid);
    }

    [Fact]
    public void SnapshotBehindStream_IsRejected()
    {
        var s = new BookSynchronizer();
        s.OnDelta(D(110, 112));

        Assert.Equal(SyncResult.SnapshotTooOld, s.OnSnapshot(Snap(100)));
        Assert.False(s.IsSynced);
    }

    [Fact]
    public void Gap_AfterSync_Unsyncs()
    {
        var s = new BookSynchronizer();
        s.OnSnapshot(Snap(100));

        Assert.Equal(SyncResult.Applied, s.OnDelta(D(101, 103)));
        Assert.Equal(SyncResult.Gap, s.OnDelta(D(105, 106)));   // 104 missing
        Assert.False(s.IsSynced);
    }

    [Fact]
    public void DuplicateDelta_IsStale_AndIgnored()
    {
        var s = new BookSynchronizer();
        s.OnSnapshot(Snap(100));
        s.OnDelta(D(101, 101));

        Assert.Equal(SyncResult.Stale, s.OnDelta(D(101, 101)));
        Assert.True(s.IsSynced);
    }

    [Fact]
    public void ZeroQuantityDelta_RemovesLevel()
    {
        var s = new BookSynchronizer();
        s.OnSnapshot(Snap(100));
        s.OnDelta(D(101, 101, bid: 0.99m, qty: 0m));

        Assert.Null(s.Book.BestBid);
    }

    [Fact]
    public void GapDelta_IsKept_SoALaggingSnapshotIsRejected_ThenRecovers()
    {
        var s = new BookSynchronizer();
        s.OnSnapshot(Snap(460));

        Assert.Equal(SyncResult.Gap, s.OnDelta(D(464, 464)));
        Assert.Equal(SyncResult.SnapshotTooOld, s.OnSnapshot(Snap(460)));
        s.OnDelta(D(465, 465));
        Assert.Equal(SyncResult.Synced, s.OnSnapshot(Snap(463)));
        Assert.Equal(465, s.Book.LastUpdateId);
    }
}