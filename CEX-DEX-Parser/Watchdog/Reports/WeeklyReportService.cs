using CEX_DEX_Parser.Data;
using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Watchdog.Alerts;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Watchdog.Reports;

public sealed class WeeklyReportService(
    AppDbContext db, ReportSummaryWriter writer, IWatchdogNotifier notifier, ILogger<WeeklyReportService> logger)
{
    /// <summary>Below this, a "weekly" report would mostly describe our own missing data.</summary>
    private const long MinValidSeconds = 24 * 3600;

    public async Task<WeeklyReport?> BuildAsync(int tokenId, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var pairs = await db.Pairs.AsNoTracking()
            .Include(p => p.Venue).Include(p => p.Token)
            .Where(p => p.TokenId == tokenId && p.IsActive)
            .OrderBy(p => p.Venue.Code)
            .ToListAsync(ct);

        var inputs = new List<VenueInput>();
        foreach (var p in pairs)
        {
            // The target in force at the end of the window
            var target = await db.KpiTargets.AsNoTracking()
                .Where(t => t.PairId == p.Id && t.EffectiveFrom < toUtc && (t.EffectiveTo == null || t.EffectiveTo >= toUtc))
                .OrderByDescending(t => t.EffectiveFrom)
                .FirstOrDefaultAsync(ct);
            if (target is null) continue;

            var minutes = await db.WatchdogMinutes.AsNoTracking()
                .Where(m => m.PairId == p.Id && m.MinuteUtc >= fromUtc && m.MinuteUtc < toUtc)
                .OrderBy(m => m.MinuteUtc)
                .ToListAsync(ct);

            var breaches = await db.WatchdogBreaches.AsNoTracking()
                .Where(b => b.PairId == p.Id && b.StartedUtc < toUtc && (b.EndedUtc == null || b.EndedUtc > fromUtc))
                .OrderBy(b => b.StartedUtc)
                .ToListAsync(ct);

            inputs.Add(new VenueInput(p.Venue.Code, p.VenueSymbol, target, minutes, breaches));
        }

        return inputs.Count == 0 ? null : WeeklyReportBuilder.Build(pairs[0].Token.Symbol, fromUtc, toUtc, inputs);
    }

    public async Task<string> RenderAsync(WeeklyReport report, CancellationToken ct) =>
        ReportHtml.Render(report, await writer.WriteAsync(report, ct));

    public Task<bool> SendAsync(WeeklyReport report, string html, CancellationToken ct) =>
        notifier.SendFileAsync(ReportHtml.Caption(report), FileName(report.Token, report.FromUtc), html, ct);

    /// <summary>Creates and sends last week's reports if they are due. Safe to call repeatedly.</summary>
    public async Task ProcessDueAsync(DateTime nowUtc, CancellationToken ct)
    {
        if (!WeekWindow.IsDue(nowUtc)) return;
        var (from, to) = WeekWindow.LastFull(nowUtc);

        var tokenIds = await db.Pairs.AsNoTracking()
            .Where(p => p.IsActive).Select(p => p.TokenId).Distinct().ToListAsync(ct);

        foreach (var tokenId in tokenIds)
        {
            try { await ProcessTokenAsync(tokenId, from, to, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Weekly report failed for token {TokenId}, retrying later", tokenId);
            }
        }
    }

    private async Task ProcessTokenAsync(int tokenId, DateTime from, DateTime to, CancellationToken ct)
    {
        var saved = await db.WatchdogReports
            .FirstOrDefaultAsync(r => r.TokenId == tokenId && r.WeekStartUtc == from, ct);
        if (saved?.SentUtc is not null) return;

        if (saved is null)
        {
            var report = await BuildAsync(tokenId, from, to, ct);
            if (report is null || report.Venues.Max(v => v.Summary.Totals.Valid) < MinValidSeconds)
            {
                logger.LogDebug("Token {TokenId}: under 24 h of data for the week of {From:yyyy-MM-dd}, no report", tokenId, from);
                return;
            }

            saved = new WatchdogReport
            {
                TokenId = tokenId,
                WeekStartUtc = from,
                FileName = FileName(report.Token, from),
                Caption = ReportHtml.Caption(report),
                Html = await RenderAsync(report, ct),
                CreatedUtc = DateTime.UtcNow
            };
            db.WatchdogReports.Add(saved);
            await db.SaveChangesAsync(ct);      // saved before sending: a Telegram retry never calls the LLM again
        }

        if (!await notifier.SendFileAsync(saved.Caption, saved.FileName, saved.Html, ct)) return;
        saved.SentUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Weekly report {FileName} sent", saved.FileName);
    }

    private static string FileName(string token, DateTime from)
    {
        var safe = new string(token.Where(char.IsAsciiLetterOrDigit).ToArray());
        return $"{safe}-liquidity-{from:yyyy-MM-dd}.html";
    }
}