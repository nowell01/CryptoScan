using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services.LLM;
using CEX_DEX_Parser.Services.Storage;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Collections.Concurrent;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Services.Insights
{
    public sealed class AlertInsightsService(
    IAlertLogStore alertStore,
    ILlmClient llm,
    IMemoryCache cache,
    IOptions<LlmOptions> options,
    ILogger<AlertInsightsService> logger)
    {
        private static readonly JsonSerializerOptions ParseJson = new(JsonSerializerDefaults.Web);

        /// <summary>The only windows the API accepts. Bounds cache keys, locks and LLM calls to 5.</summary>
        public static IReadOnlyList<int> AllowedHours { get; } = [1, 6, 24, 168, 336];

        private const int MaxAlerts = 5_000;

        // static: the service is scoped (new instance per request), so an instance field would give
        // every request its own semaphore and the lock would do nothing
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> Gates = new();

        public async Task<AlertSummaryResponse> GetSummaryAsync(int hours, CancellationToken ct)
        {
            if (!AllowedHours.Contains(hours))
                throw new ArgumentOutOfRangeException(nameof(hours), hours, "Unsupported summary window.");

            var cacheKey = $"ai-summary:{hours}";
            if (TryGetCached(cacheKey, out var cached)) return cached;

            var gate = Gates.GetOrAdd(hours, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                // Another request may have filled the cache while we waited at the gate
                if (TryGetCached(cacheKey, out cached)) return cached;

                var to = DateTime.UtcNow;
                var from = to.AddHours(-hours);

                var alerts = await alertStore.GetSinceAsync(from, MaxAlerts, ct);
                if (alerts.Count == MaxAlerts)
                    logger.LogWarning("AI summary for {Hours}h hit the {Max}-alert cap; oldest alerts were left out",
                        hours, MaxAlerts);

                var response = alerts.Count == 0
                    ? EmptyWindow(from, to)
                    : await SummarizeAsync(alerts, from, to, hours, ct);

                cache.Set(cacheKey, response, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(options.Value.CacheMinutes),
                    Size = 1   // required now that AddMemoryCache has a SizeLimit
                });
                return response;
            }
            finally
            {
                gate.Release();
            }
        }

        private bool TryGetCached(string key, out AlertSummaryResponse response)
        {
            if (cache.TryGetValue(key, out AlertSummaryResponse? hit) && hit is not null)
            {
                response = hit with { FromCache = true };
                return true;
            }
            response = null!;
            return false;
        }

        // SummarizeAsync, EmptyWindow, Parse — unchanged

        private async Task<AlertSummaryResponse> SummarizeAsync(
            List<AlertLog> alerts, DateTime from, DateTime to, int hours, CancellationToken ct)
        {
            var digest = AlertDigestBuilder.Build(alerts, from, to);
            var result = await llm.CompleteAsync(InsightPrompts.System, InsightPrompts.User(digest, hours), ct);

            if (result.StopReason == "max_tokens")
                logger.LogWarning("AI summary was cut off; consider raising Llm:MaxTokens");

            return new AlertSummaryResponse(from, to, alerts.Count, Parse(result.Text),
                options.Value.Model, result.InputTokens, result.OutputTokens, DateTime.UtcNow);
        }

        private static AlertSummaryResponse EmptyWindow(DateTime from, DateTime to) => new(
            from, to, 0,
            new AlertSummary("No arbitrage alerts in this window.", "quiet",
                "No spreads above 3% were detected.", [], []),
            "none", 0, 0, DateTime.UtcNow);

        private static AlertSummary Parse(string text)
        {
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');

            if (start >= 0 && end > start)
            {
                try
                {
                    var parsed = JsonSerializer.Deserialize<AlertSummary>(text[start..(end + 1)], ParseJson);
                    if (parsed is not null)
                        return parsed with
                        {
                            Highlights = parsed.Highlights ?? [],
                            Warnings = parsed.Warnings ?? []
                        };
                }
                catch (JsonException)
                {
                }
            }

            return new AlertSummary("AI summary", "normal", text, [], []);
        }
    }
}