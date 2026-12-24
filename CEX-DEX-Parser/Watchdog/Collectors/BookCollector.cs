using System.Threading.Channels;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Books;
using CEX_DEX_Parser.Watchdog.Feeds;
using System.Diagnostics;

namespace CEX_DEX_Parser.Watchdog.Collectors;

public sealed class BookCollector(IDepthFeed feed, WatchedPair pair, BookRegistry registry, ILogger logger)
{
    private const int MaxResyncsWithoutProgress = 10;
    private static readonly TimeSpan InitialBackoff = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan HealthyAfter = TimeSpan.FromMinutes(1);

    public async Task RunAsync(CancellationToken ct)
    {
        var backoff = InitialBackoff;
        while (!ct.IsCancellationRequested)
        {
            var started = Stopwatch.GetTimestamp();
            try
            {
                await RunConnectionAsync(ct);   // only ever exits by throwing
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // The last connection was healthy, so this is a new outage, not a continuing one.
                if (Stopwatch.GetElapsedTime(started) >= HealthyAfter) backoff = InitialBackoff;

                logger.LogWarning(ex, "{Venue} {Symbol}: connection lost, retrying in {Delay}s",
                    pair.VenueCode, pair.VenueSymbol, backoff.TotalSeconds);
                registry.RecordResync(pair.PairId);
            }

            registry.MarkStale(pair.PairId);
            try { await Task.Delay(backoff, ct); } catch (OperationCanceledException) { break; }
            backoff = TimeSpan.FromSeconds(Math.Min(backoff.TotalSeconds * 2, 60));
        }
    }

    private async Task RunConnectionAsync(CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var channel = Channel.CreateBounded<DepthDelta>(new BoundedChannelOptions(10_000)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.Wait
        });
        var pump = PumpAsync(channel.Writer, cts.Token);

        try
        {
            var sync = new BookSynchronizer();
            var resyncs = 0;
            await Task.Delay(TimeSpan.FromSeconds(1), ct); // let the subscription start buffering

            while (true)
            {
                if (!sync.IsSynced)
                {
                    if (++resyncs > MaxResyncsWithoutProgress)
                        throw new InvalidOperationException("Too many resyncs, reconnecting.");

                    while (channel.Reader.TryRead(out var buffered)) sync.OnDelta(buffered);

                    var result = sync.OnSnapshot(await feed.GetSnapshotAsync(pair.VenueSymbol, ct));
                    if (result != SyncResult.Synced)
                    {
                        logger.LogInformation("{Venue} {Symbol}: snapshot {Result}, retrying",
                            pair.VenueCode, pair.VenueSymbol, result);
                        await Task.Delay(500, ct);
                        continue;
                    }
                    logger.LogInformation("{Venue} {Symbol}: synced at {Id}",
                        pair.VenueCode, pair.VenueSymbol, sync.Book.LastUpdateId);
                    registry.Publish(pair, sync.Book);
                }

                var delta = await channel.Reader.ReadAsync(ct); // throws when the socket dies
                registry.RecordMessage(pair.PairId);
                switch (sync.OnDelta(delta))
                {
                    case SyncResult.Applied:
                        resyncs = 0;
                        registry.Publish(pair, sync.Book);
                        break;
                    case SyncResult.Gap:
                        logger.LogInformation("{Venue} {Symbol}: gap at {First}, resyncing",
                            pair.VenueCode, pair.VenueSymbol, delta.FirstId);
                        registry.MarkStale(pair.PairId);
                        registry.RecordResync(pair.PairId);
                        break;
                }
            }
        }
        finally
        {
            cts.Cancel();
            await pump;
        }
    }

    private async Task PumpAsync(ChannelWriter<DepthDelta> writer, CancellationToken ct)
    {
        try
        {
            await feed.StreamAsync(pair.VenueSymbol, writer, ct);
            writer.TryComplete();
        }
        catch (Exception ex)
        {
            writer.TryComplete(ex); // surfaces in ReadAsync as ChannelClosedException
        }
    }
}