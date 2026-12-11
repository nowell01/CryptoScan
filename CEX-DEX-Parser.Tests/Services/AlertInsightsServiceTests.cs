using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services.Insights;
using CEX_DEX_Parser.Services.LLM;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Tests.Services;

public class AlertInsightsServiceTests
{
    private static AlertInsightsService Create(ILlmClient llm) => new(
        new OneAlertStore(),
        llm,
        new MemoryCache(new MemoryCacheOptions { SizeLimit = 1024 }),
        Options.Create(new LlmOptions { CacheMinutes = 30, Model = "test" }),
        NullLogger<AlertInsightsService>.Instance);

    [Fact]
    public async Task ConcurrentCacheMisses_CallLlmOnce()
    {
        var llm = new CountingLlm(TimeSpan.FromMilliseconds(200));
        var service = Create(llm);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => service.GetSummaryAsync(24, CancellationToken.None)));

        Assert.Equal(1, llm.Calls);
        Assert.Equal(9, results.Count(r => r.FromCache));   // everyone who waited got the cached result
    }

    [Fact]
    public async Task UnsupportedWindow_Throws()
    {
        var service = Create(new CountingLlm(TimeSpan.Zero));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetSummaryAsync(12, CancellationToken.None));
    }

    private sealed class OneAlertStore : IAlertLogStore
    {
        public Task<List<AlertLog>> GetSinceAsync(DateTime fromUtc, int maxRows = 5000, CancellationToken ct = default) =>
            Task.FromResult(new List<AlertLog>
            {
                new() { Id = Guid.NewGuid().ToString(), Symbol = "BTC/USDT", HighExchange = "Binance",
                        LowExchange = "OKX", HighPrice = 100, LowPrice = 90, SpreadPercent = 10m, TriggeredAt = DateTime.UtcNow.AddMinutes(-5) }
            });

        public Task AddAsync(AlertLog alert) => Task.CompletedTask;
        public Task<List<AlertLog>> GetRecentAsync(int take = 100) => Task.FromResult(new List<AlertLog>());
    }

    private sealed class CountingLlm(TimeSpan delay) : ILlmClient
    {
        private int _calls;
        public int Calls => _calls;

        public async Task<LlmResult> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            await Task.Delay(delay, ct);
            return new LlmResult(Text: "{}", StopReason: "stop", InputTokens: 1, OutputTokens: 1);
        }
    }
}