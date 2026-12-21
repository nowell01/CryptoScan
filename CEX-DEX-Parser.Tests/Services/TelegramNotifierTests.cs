using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Telegram.Bot.Exceptions;
using static CEX_DEX_Parser.Services.AlertService;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Tests.Services;

public class TelegramNotifierTests
{
    private static IConfiguration Config(string? token) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Telegram:BotToken"] = token })
        .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyToken_DoesNotCrash_AndSendsNothing(string? token)
    {
        var store = new Store("1");
        var notifier = new TelegramNotifier(Config(token), store, NullLogger<TelegramNotifier>.Instance);

        await notifier.SendAsync("hello");
        await notifier.SendWelcomeMessageAsync("hi", "1");

        Assert.False(notifier.IsEnabled);
        Assert.Equal(0, store.GetAllCalls);
    }

    [Fact]
    public async Task BlockedChat_IsPruned_OthersStillGetTheAlert()
    {
        var store = new Store("1", "2", "3");
        var notifier = new FakeSendNotifier(store, failFor: new() { ["2"] = new ApiRequestException("Forbidden: bot was blocked by the user", 403) });

        await notifier.SendAsync("alert");

        Assert.Equal(["1", "3"], notifier.Delivered);
        Assert.Equal(["2"], store.Removed);
    }

    [Fact]
    public async Task OtherSendErrors_KeepTheSubscriber()
    {
        var store = new Store("1", "2");
        var notifier = new FakeSendNotifier(store, failFor: new()
        {
            ["1"] = new ApiRequestException("Too Many Requests: retry after 5", 429),
            ["2"] = new HttpRequestException("network down"),
        });

        await notifier.SendAsync("alert");

        Assert.Empty(store.Removed);
    }

    [Fact]
    public void AlertFormatter_EncodesHtml()
    {
        var text = TelegramAlertFormatter.Format(new AlertLog
        {
            Id = "x", Symbol = "<b>X</b>/USDT", LowExchange = "A&B", HighExchange = "<i>Evil</i>",
            LowPrice = 1, HighPrice = 2, SpreadPercent = 5, TriggeredAt = DateTime.UtcNow
        });

        Assert.Contains("&lt;b&gt;X&lt;/b&gt;/USDT", text);
        Assert.Contains("A&amp;B", text);
        Assert.Contains("&lt;i&gt;Evil&lt;/i&gt;", text);
        Assert.DoesNotContain("<i>", text);
    }

    private sealed class FakeSendNotifier(IChatIdStore store, Dictionary<string, Exception> failFor)
        : TelegramNotifier(Config("123456:TEST-TOKEN"), store, NullLogger<TelegramNotifier>.Instance)
    {
        public List<string> Delivered { get; } = [];

        protected override Task SendToChatAsync(string chatId, string text, CancellationToken ct)
        {
            if (failFor.TryGetValue(chatId, out var ex))
                throw ex;
            Delivered.Add(chatId);
            return Task.CompletedTask;
        }
    }

    private sealed class Store(params string[] chatIds) : IChatIdStore
    {
        public int GetAllCalls { get; private set; }
        public List<string> Removed { get; } = [];

        public Task<bool> AddAsync(string chatId, CancellationToken ct = default) => Task.FromResult(true);

        public Task<List<string>> GetAllAsync()
        {
            GetAllCalls++;
            return Task.FromResult(chatIds.ToList());
        }

        public Task<bool> RemoveAsync(string chatId, CancellationToken ct = default)
        {
            Removed.Add(chatId);
            return Task.FromResult(true);
        }
    }
}
