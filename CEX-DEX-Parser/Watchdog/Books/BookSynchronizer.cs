namespace CEX_DEX_Parser.Watchdog.Books;

public enum SyncResult { Buffered, Applied, Stale, Synced, SnapshotTooOld, Gap }

/// <summary>
/// Snapshot + delta sync shared by Gate and MEXC. Pure logic, no I/O. Not thread-safe.
/// </summary>
public sealed class BookSynchronizer
{
    private const int MaxBuffered = 10_000;
    private readonly Queue<DepthDelta> _buffer = new();

    public OrderBook Book { get; } = new();
    public bool IsSynced { get; private set; }

    public SyncResult OnDelta(DepthDelta delta)
    {
        if (!IsSynced)
        {
            if (_buffer.Count >= MaxBuffered) _buffer.Dequeue();
            _buffer.Enqueue(delta);
            return SyncResult.Buffered;
        }
        var result = Apply(delta);
        if (result == SyncResult.Gap) _buffer.Enqueue(delta);
        return result;
    }

    public SyncResult OnSnapshot(BookSnapshot snapshot)
    {
        var baseId = snapshot.LastUpdateId;

        // Drop everything the snapshot already contains.
        while (_buffer.Count > 0 && _buffer.Peek().LastId <= baseId) _buffer.Dequeue();

        // First remaining update starts after baseId+1: snapshot is behind the stream.
        if (_buffer.Count > 0 && _buffer.Peek().FirstId > baseId + 1)
            return SyncResult.SnapshotTooOld;   // keep the buffer, caller fetches again

        Book.ApplySnapshot(snapshot.Bids, snapshot.Asks, baseId);
        IsSynced = true;

        while (_buffer.Count > 0)
        {
            if (Apply(_buffer.Peek()) == SyncResult.Gap) return SyncResult.Gap;
            _buffer.Dequeue();
        }

        return SyncResult.Synced;
    }

    private SyncResult Apply(DepthDelta delta)
    {
        if (delta.LastId <= Book.LastUpdateId) return SyncResult.Stale;      // old or duplicate
        if (delta.FirstId > Book.LastUpdateId + 1) { IsSynced = false; return SyncResult.Gap; } // missed updates

        Book.ApplyDelta(delta);
        return SyncResult.Applied;
    }
}