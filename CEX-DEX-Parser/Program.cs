using CEX_DEX_Parser.Data;
using CEX_DEX_Parser.Hubs;
using CEX_DEX_Parser.Security;
using CEX_DEX_Parser.Services;
using CEX_DEX_Parser.Services.ExchangeClients;
using CEX_DEX_Parser.Services.Insights;
using CEX_DEX_Parser.Services.LLM;
using CEX_DEX_Parser.Services.Storage;
using CEX_DEX_Parser.Services.Watchlist;
using CEX_DEX_Parser.Watchdog.Alerts;
using CEX_DEX_Parser.Watchdog.Collectors;
using CEX_DEX_Parser.Watchdog.Feeds;
using CEX_DEX_Parser.Watchdog.Kpi;
using CEX_DEX_Parser.Watchdog.Metrics;
using CEX_DEX_Parser.Watchdog.Reports;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

var builder = WebApplication.CreateBuilder(args);

// Watchdog watchlist and default KPI target (read by the seeder when Watchdog:SeedWatchlist is true).
// Placed right after the appsettings files, so environment variables can still override any value.
var sources = builder.Configuration.Sources;
var afterAppSettings = sources
    .Select((src, i) => (src, i))
    .LastOrDefault(x => x.src is FileConfigurationSource f && f.Path?.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) == true)
    .i + 1;
sources.Insert(afterAppSettings, new JsonConfigurationSource
{
    Path = "watchdog-watchlist.json",
    Optional = true,
    ReloadOnChange = false,
    FileProvider = new PhysicalFileProvider(builder.Environment.ContentRootPath)
});

// PostgreSQL db context connection
builder.Services.AddDbContextFactory<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Db"))
        .UseSnakeCaseNamingConvention());

// Controllers + Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS — origins from configuration; localhost only in Development
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (builder.Environment.IsDevelopment())
    corsOrigins = [.. corsOrigins, "http://localhost:3000", "http://localhost:3001"];

if (corsOrigins.Length == 0)
    throw new InvalidOperationException("Cors:AllowedOrigins is empty; the frontend would be blocked.");

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReact", policy =>
    {
        policy.WithOrigins(corsOrigins)
              .WithMethods("GET")
              .WithExposedHeaders("X-Prices-Updated")
              .SetPreflightMaxAge(TimeSpan.FromHours(1));
    });
});

// PR2 — trust the client IP that Azure Container Apps ingress appends to X-Forwarded-For
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;          // only the rightmost entry (added by ACA) is used; spoofed entries further left are ignored
    o.KnownIPNetworks.Clear();     // ACA's proxy isn't loopback, so the default trust list would ignore it
    o.KnownProxies.Clear();
});

// SEC-04 — ProblemDetails error responses, HSTS, security headers
builder.Services.AddApiHardening();

// SignalR
builder.Services.AddSignalR();

// Named HttpClients for each exchange
builder.Services.AddHttpClient("Binance", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ExchangeApis:Binance"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("Coinbase", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ExchangeApis:Coinbase"]!);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("CryptoScan/1.0"); // User-Agent required by Coinbase API
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("KuCoin", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ExchangeApis:KuCoin"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("Bybit", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ExchangeApis:Bybit"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("OKX", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ExchangeApis:OKX"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient("Hyperliquid", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["ExchangeApis:Hyperliquid"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});
foreach (var name in new[] { "Kraken", "HTX", "MEXC", "Gate" })
{
    builder.Services.AddHttpClient(name, c =>
    {
        c.BaseAddress = new Uri(builder.Configuration[$"ExchangeApis:{name}"]!);
        c.Timeout = TimeSpan.FromSeconds(10);
    })
    // These return every market (up to 650 KB), so let the server gzip it
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.All
    });
}

// Collectors and feeds for the watchdog service
builder.Services.AddHttpClient("gate", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["CollectorApis:Gate"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddHttpClient("mexc", c =>
{
    c.BaseAddress = new Uri(builder.Configuration["CollectorApis:MEXC"]!);
    c.Timeout = TimeSpan.FromSeconds(10);
});

if (builder.Configuration.GetValue<bool>("Watchdog:CollectorEnabled"))
{
    builder.Services.AddHostedService<OrderBookCollectorService>();
    builder.Services.AddHostedService<MinuteSamplerService>();
    builder.Services.AddHostedService<BreachAlertService>();
    builder.Services.AddHostedService<WeeklyReportWorker>();
}

//LLM API calls configuration
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection(LlmOptions.Section));

builder.Services.AddHttpClient<ILlmClient, OpenAiCompatibleClient>((sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<LlmOptions>>().Value;
    http.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
    if (!string.IsNullOrWhiteSpace(o.ApiKey))
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);
    http.Timeout = TimeSpan.FromMinutes(3);
})
.AddStandardResilienceHandler(r =>
{
    r.Retry.MaxRetryAttempts = 2;
    r.AttemptTimeout.Timeout = TimeSpan.FromSeconds(60);
    r.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(150);
    r.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(120);
});

// PR2 — per-IP rate limits (replaces the single global "llm" bucket)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, _) =>
    {
        if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            ctx.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
        return ValueTask.CompletedTask;
    };

    o.AddPolicy("api", http => PerIp(http, permits: 60));
    o.AddPolicy("llm", http => PerIp(http, permits: 3));
    o.AddPolicy("webhook", http => PerIp(http, permits: 120));
});

// Postgres health check
builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", tags: new[] { "ready" });

// Application services
builder.Services.AddSingleton<IChatIdStore, DbChatIdStore>();
builder.Services.AddSingleton<IAlertLogStore, DbAlertLogStore>();
builder.Services.AddSingleton<IPriceHistoryStore, DbPriceHistoryStore>();
builder.Services.AddSingleton<ITelegramNotifier, TelegramNotifier>();
builder.Services.AddSingleton<ArbitrageDetector>();
builder.Services.AddSingleton<PriceCache>();
builder.Services.AddSingleton<IWatchdogNotifier, TelegramWatchdogNotifier>();
// Allowed symbols list
builder.Services.AddSingleton(new SymbolAllowlist(TrackedPairs.Default));
//Collectors and feeds for the watchdog service
builder.Services.AddSingleton<IDepthFeed, GateDepthFeed>();
builder.Services.AddSingleton<IDepthFeed, MexcDepthFeed>();
builder.Services.AddSingleton<BookRegistry>();

builder.Services.AddScoped<BinanceClient>();
builder.Services.AddScoped<CoinbaseClient>();
builder.Services.AddScoped<KuCoinClient>();
builder.Services.AddScoped<BybitClient>();
builder.Services.AddScoped<OkxClient>();
builder.Services.AddScoped<HyperliquidClient>();
builder.Services.AddSingleton<BulkTickerClient, KrakenClient>();
builder.Services.AddSingleton<BulkTickerClient, HtxClient>();
builder.Services.AddSingleton<BulkTickerClient, MexcClient>();
builder.Services.AddSingleton<BulkTickerClient, GateClient>();
builder.Services.AddScoped<ExchangeService>();
builder.Services.AddScoped<AlertService>();
builder.Services.AddScoped<AlertInsightsService>();
builder.Services.AddScoped<IWatchlistStore, DbWatchlistStore>();
builder.Services.AddScoped<ReportSummaryWriter>();
builder.Services.AddScoped<WeeklyReportService>();

builder.Services.AddHostedService<RetentionService>();
builder.Services.AddHostedService<PriceMonitorService>();
builder.Services.AddMemoryCache(o => o.SizeLimit = 1024);   // PR2 — every cache Set must now pass Size
// Small Hosted service to register the Telegram webhook on startup, so that we don't have to do it manually
builder.Services.AddHostedService<TelegramWebhookRegistrar>();

var app = builder.Build();

app.UseForwardedHeaders();   // PR2 — must run first: everything below reads RemoteIpAddress
app.UseApiHardening();       // SEC-04 — headers + exception handler + HSTS (needs the forwarded scheme)

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseHttpsRedirection();
    app.MapGet("/api/watchdog/dev/books", (BookRegistry r) => r.All());
}

/// /api/watchdog/health
app.MapGet("/api/watchdog/health", async (
            HttpRequest req, IConfiguration cfg, BookRegistry registry, AppDbContext db, CancellationToken ct) =>
{
    if (!HasAdminKey(req, cfg)) return Results.Unauthorized();

    var now = DateTime.UtcNow;
    var since = now.AddHours(-1);

    var lastHour = await db.WatchdogMinutes
        .Where(m => m.MinuteUtc >= since)
        .GroupBy(m => m.PairId)
        .Select(g => new
        {
            PairId = g.Key,
            Valid = g.Sum(m => m.SamplesValid),
            Within = g.Sum(m => m.SamplesWithinTarget)
        })
        .ToDictionaryAsync(x => x.PairId, ct);

    var rows = registry.Pairs().Select(p =>
    {
        var view = registry.Get(p.PairId);
        var lastMsg = registry.GetLastMessageUtc(p.PairId);
        lastHour.TryGetValue(p.PairId, out var h);

        return new
        {
            p.PairId,
            Venue = p.VenueCode,
            Symbol = p.VenueSymbol,
            IsSynced = view?.IsSynced ?? false,
            LastMessageAgeSec = lastMsg is { } t ? (int?)(now - t).TotalSeconds : null,
            BookUpdatedAgeSec = view is null ? (int?)null : (int)(now - view.UpdatedUtc).TotalSeconds,
            ResyncsSinceStart = registry.GetResyncs(p.PairId),
            CoverageLastHourPct = h is null ? 0m : Math.Round(100m * h.Valid / 3600m, 1),
            WithinTargetLastHourPct = h is null || h.Valid == 0
                ? (decimal?)null
                : Math.Round(100m * h.Within / h.Valid, 1)
        };
    });

    return Results.Ok(rows);
})
        .RequireRateLimiting("api");

static bool HasAdminKey(HttpRequest req, IConfiguration cfg)
{
    var expected = cfg["Watchdog:AdminKey"];
    if (string.IsNullOrEmpty(expected)) return false;   // no key configured → endpoint is closed
    var given = req.Headers["X-Admin-Key"].ToString();
    return CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected));
}

/// /api/watchdog/pairs/{pairId:int}/summary
app.MapGet("/api/watchdog/pairs/{pairId:int}/summary", async (
    int pairId, DateTimeOffset? from, DateTimeOffset? to,
    HttpRequest req, IConfiguration cfg, AppDbContext db, CancellationToken ct) =>
{
    if (!HasAdminKey(req, cfg)) return Results.Unauthorized();

    var toUtc = (to ?? DateTimeOffset.UtcNow).UtcDateTime;
    var fromUtc = (from ?? to?.AddDays(-7) ?? DateTimeOffset.UtcNow.AddDays(-7)).UtcDateTime;
    if (fromUtc >= toUtc || toUtc - fromUtc > TimeSpan.FromDays(31))
        return Results.BadRequest("Range must be positive and at most 31 days.");

    var target = await db.KpiTargets.AsNoTracking()
        .Where(t => t.PairId == pairId && t.EffectiveFrom <= toUtc
                 && (t.EffectiveTo == null || t.EffectiveTo > toUtc))
        .SingleOrDefaultAsync(ct);
    if (target is null) return Results.NotFound($"No KPI target for pair {pairId} at {toUtc:u}.");

    var minutes = await db.WatchdogMinutes.AsNoTracking()
        .Where(m => m.PairId == pairId && m.MinuteUtc >= fromUtc && m.MinuteUtc < toUtc)
        .OrderBy(m => m.MinuteUtc)
        .ToListAsync(ct);

    var breaches = await db.WatchdogBreaches.AsNoTracking()
        .Where(b => b.PairId == pairId && b.StartedUtc < toUtc && (b.EndedUtc == null || b.EndedUtc > fromUtc))
        .OrderBy(b => b.StartedUtc)
        .Select(b => new { b.StartedUtc, b.EndedUtc })
        .ToListAsync(ct);

    return Results.Ok(new
    {
        Summary = KpiCalculator.Summarize(minutes, fromUtc, toUtc, target.MinUptimePct),
        Breaches = breaches
    });
})
.RequireRateLimiting("api");

using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment())
    {
        var store = scope.ServiceProvider.GetRequiredService<IWatchlistStore>();
        await WatchlistDevSeeder.SeedAsync(db, store);
    }
    // Production watchlist seed: read from watchdog-watchlist.json (next to appsettings.json) and write to the db
    if (app.Configuration.GetValue<bool>("Watchdog:SeedWatchlist"))
    {
        var store = scope.ServiceProvider.GetRequiredService<IWatchlistStore>();
        var entries = app.Configuration.GetSection("Watchdog:Watchlist").Get<List<WatchlistEntry>>() ?? [];
        var target = app.Configuration.GetSection("Watchdog:DefaultTarget").Get<DefaultKpiTarget>() ?? new();
        var seeded = await WatchlistSeeder.SeedAsync(db, store, entries, target, DateTime.UtcNow);
        app.Logger.LogInformation(
            "Watchlist seed: {Tokens} tokens, {Pairs} pairs, {Targets} targets added; skipped: {Skipped}",
            seeded.TokensAdded, seeded.PairsAdded, seeded.TargetsAdded,
            seeded.Skipped.Count == 0 ? "none" : string.Join("; ", seeded.Skipped));
    }
}

/// /api/watchdog/tokens/{tokenId:int}/report
// GET = preview, POST = also send it to the private Watchdog chat. Neither is saved.
app.MapMethods("/api/watchdog/tokens/{tokenId:int}/report", ["GET", "POST"], async (
    int tokenId, int? days, HttpRequest req, IConfiguration cfg, WeeklyReportService reports, CancellationToken ct) =>
{
    if (!HasAdminKey(req, cfg)) return Results.Unauthorized();
    if (days is < 1 or > 31) return Results.BadRequest("days must be between 1 and 31.");

    var now = DateTime.UtcNow;
    var to = now.Date.AddHours(now.Hour);
    var report = await reports.BuildAsync(tokenId, to.AddDays(-(days ?? 7)), to, ct);
    if (report is null) return Results.NotFound($"No active pairs with a target for token {tokenId}.");

    var html = await reports.RenderAsync(report, ct);
    if (HttpMethods.IsPost(req.Method) && !await reports.SendAsync(report, html, ct))
        return Results.Problem("Telegram is not configured.");
    return Results.Content(html, "text/html; charset=utf-8");
})
.RequireRateLimiting("llm");

app.UseCors("AllowReact");
app.UseRateLimiter();        // PR2 — after forwarded headers, so partitions use the real client IP
app.UseAuthorization();
app.MapControllers();

app.MapHub<AlertHub>("/hubs/alerts").RequireRateLimiting("api");   // PR2 — throttles reconnect loops
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.Run();

// PR2 — one fixed-window counter per client IP
static RateLimitPartition<string> PerIp(HttpContext http, int permits) =>
    RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });