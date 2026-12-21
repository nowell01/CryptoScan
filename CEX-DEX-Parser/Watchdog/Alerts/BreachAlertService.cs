using CEX_DEX_Parser.Data;
using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Collectors;
using CEX_DEX_Parser.Watchdog.Kpi;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Watchdog.Alerts;

/// <summary>Once a minute: open/close breaches from recent minute rows, then send pending alerts.</summary>
public sealed class BreachAlertService(
    IServiceScopeFactory scopes,
    BookRegistry registry,
    IWatchdogNotifier notifier,
    ILogger<BreachAlertService> logger) : BackgroundService
{
    private static readonly TimeSpan Lookback = TimeSpan.FromMinutes(60);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try { await CheckAsync(ct); }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    // Unhandled exceptions in a BackgroundService stop the whole app.
                    logger.LogError(ex, "Breach check failed");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private async Task CheckAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var pairs = registry.Pairs().ToDictionary(p => p.PairId);

        // 1) Open or close breaches
        foreach (var pair in pairs.Values)
        {
            var open = await db.WatchdogBreaches
                .SingleOrDefaultAsync(b => b.PairId == pair.PairId && b.EndedUtc == null, ct);

            var minutes = await LoadMinutesAsync(db, pair.PairId, open?.StartedUtc, now, ct);

            if (open is null)
            {
                var (fails, start) = BreachRules.TrailingRun(minutes, MinuteState.Fail);
                if (fails >= BreachRules.OpenAfterFailMinutes)
                {
                    db.WatchdogBreaches.Add(new WatchdogBreach
                    {
                        PairId = pair.PairId,
                        KpiTargetId = pair.KpiTargetId,
                        StartedUtc = start!.Value
                    });
                    await db.SaveChangesAsync(ct);
                    logger.LogInformation("Breach opened for pair {PairId} at {Start:u}", pair.PairId, start);
                }
            }
            else
            {
                var (oks, okStart) = BreachRules.TrailingRun(minutes, MinuteState.Ok);
                if (oks >= BreachRules.CloseAfterOkMinutes)
                {
                    open.EndedUtc = okStart!.Value;
                    await db.SaveChangesAsync(ct);
                    logger.LogInformation("Breach closed for pair {PairId} at {End:u}", pair.PairId, okStart);
                }
            }
        }

        // 2) Send anything not sent yet
        await SendPendingAsync(db, pairs, now, ct);
    }

    private async Task SendPendingAsync(
        AppDbContext db, IReadOnlyDictionary<int, WatchedPair> pairs, DateTime now, CancellationToken ct)
    {
        var pending = await db.WatchdogBreaches
            .Where(b => b.AlertSentUtc == null || (b.EndedUtc != null && b.ResolvedSentUtc == null))
            .OrderBy(b => b.StartedUtc)
            .ToListAsync(ct);

        foreach (var b in pending)
        {
            if (!pairs.TryGetValue(b.PairId, out var pair)) continue;   // pair no longer watched

            var minutes = await LoadMinutesAsync(db, b.PairId, b.StartedUtc, now, ct);

            try
            {
                if (b.AlertSentUtc is null)
                {
                    if (!await notifier.SendAsync(BreachMessages.Opened(pair, b, minutes, now), ct)) continue;
                    b.AlertSentUtc = now;
                    await db.SaveChangesAsync(ct);
                }

                if (b.EndedUtc is not null && b.ResolvedSentUtc is null)
                {
                    if (!await notifier.SendAsync(BreachMessages.Resolved(pair, b, minutes), ct)) continue;
                    b.ResolvedSentUtc = now;
                    await db.SaveChangesAsync(ct);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Telegram error: *SentUtc stays null, so it is retried next minute.
                logger.LogWarning(ex, "Could not send breach alert {BreachId}, retrying next minute", b.Id);
            }
        }
    }

    private static Task<List<WatchdogMinute>> LoadMinutesAsync(
        AppDbContext db, int pairId, DateTime? since, DateTime now, CancellationToken ct)
    {
        var from = now - Lookback;
        if (since is { } s && s < from) from = s;   // an open breach may be older than the lookback

        return db.WatchdogMinutes.AsNoTracking()
            .Where(m => m.PairId == pairId && m.MinuteUtc >= from)
            .OrderBy(m => m.MinuteUtc)
            .ToListAsync(ct);
    }
}