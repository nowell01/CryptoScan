using CEX_DEX_Parser.Controllers;
using CEX_DEX_Parser.Security;
using CEX_DEX_Parser.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text;
using static CEX_DEX_Parser.Services.Storage.StorageInterfaces;

namespace CEX_DEX_Parser.Tests.Security;

public class TelegramSecretFilterTests
{
    private static IConfiguration Config(string? secret) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Telegram:WebhookSecret"] = secret })
        .Build();

    private static IActionResult? Run(string? configured, params string[] headerValues)
    {
        var http = new DefaultHttpContext();
        if (headerValues.Length > 0)
            http.Request.Headers[TelegramSecretFilter.SecretHeader] = headerValues;

        var ctx = new AuthorizationFilterContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
        new TelegramSecretFilter(Config(configured)).OnAuthorization(ctx);
        return ctx.Result;
    }

    [Fact] public void RightSecret_Passes() => Assert.Null(Run("s3cret", "s3cret"));
    [Fact] public void WrongSecret_Rejected() => Assert.IsType<UnauthorizedResult>(Run("s3cret", "s3creT"));
    [Fact] public void LongerSecret_Rejected() => Assert.IsType<UnauthorizedResult>(Run("s3cret", "s3cret-and-more"));
    [Fact] public void MissingHeader_Rejected() => Assert.IsType<UnauthorizedResult>(Run("s3cret"));
    [Fact] public void TwoHeaderValues_Rejected() => Assert.IsType<UnauthorizedResult>(Run("s3cret", "s3cret", "s3cret"));
    [Fact] public void NotConfigured_FailsClosed() => Assert.IsType<UnauthorizedResult>(Run(null, ""));
    [Fact] public void EmptyConfigured_FailsClosed() => Assert.IsType<UnauthorizedResult>(Run("", ""));
}

// The real controller on a real Kestrel port, with fake store and notifier
public class TelegramWebhookTests : IAsyncLifetime
{
    private const string Secret = "test-webhook-secret";
    private readonly FakeStore _store = new();
    private readonly FakeNotifier _notifier = new();
    private WebApplication _app = null!;
    private HttpClient _http = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Telegram:WebhookSecret"] = Secret });
        builder.Services.AddControllers().AddApplicationPart(typeof(TelegramWebhookController).Assembly);
        builder.Services.AddSingleton<IChatIdStore>(_store);
        builder.Services.AddSingleton<ITelegramNotifier>(_notifier);

        _app = builder.Build();
        _app.MapControllers();
        await _app.StartAsync();

        var address = _app.Services.GetRequiredService<IServer>().Features
            .Get<IServerAddressesFeature>()!.Addresses.First();
        _http = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private Task<HttpResponseMessage> Post(string body, string? secret = Secret)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/telegram/webhook")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (secret is not null)
            req.Headers.Add(TelegramSecretFilter.SecretHeader, secret);
        return _http.SendAsync(req);
    }

    private static string Update(string text, long chatId = 42) => $$$"""
        {"update_id":1,"message":{"message_id":7,"date":1766188800,
         "chat":{"id":{{{chatId}}},"type":"private"},"text":"{{{text}}}"}}
        """;

    [Fact]
    public async Task WrongSecret_RejectedBeforeBodyIsParsed()
    {
        // Malformed JSON would give 400 if the body were bound first
        var res = await Post("{ this is not json", secret: "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task MissingSecret_Rejected()
    {
        var res = await Post(Update("/start"), secret: null);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task OversizedBody_Rejected()
    {
        var huge = Update("/start" + new string('x', TelegramWebhookController.MaxBodyBytes));

        var res = await Post(huge);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task Start_Subscribes()
    {
        var res = await Post(Update("/start"));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(["42"], _store.Added);
        Assert.Contains("/stop", _notifier.Sent.Single().Message);
    }

    [Fact]
    public async Task Stop_Unsubscribes()
    {
        _store.Existing.Add("42");

        var res = await Post(Update("/stop@CryptoScanBot"));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(["42"], _store.Removed);
        Assert.Contains("unsubscribed", _notifier.Sent.Single().Message);
    }

    private sealed class FakeStore : IChatIdStore
    {
        public HashSet<string> Existing { get; } = [];
        public List<string> Added { get; } = [];
        public List<string> Removed { get; } = [];

        public Task<bool> AddAsync(string chatId, CancellationToken ct = default)
        {
            Added.Add(chatId);
            return Task.FromResult(Existing.Add(chatId));
        }

        public Task<bool> RemoveAsync(string chatId, CancellationToken ct = default)
        {
            Removed.Add(chatId);
            return Task.FromResult(Existing.Remove(chatId));
        }

        public Task<List<string>> GetAllAsync() => Task.FromResult(Existing.ToList());
    }

    private sealed class FakeNotifier : ITelegramNotifier
    {
        public List<(string ChatId, string Message)> Sent { get; } = [];
        public Task SendAsync(string message, string key = "", CancellationToken ct = default) => Task.CompletedTask;

        public Task SendWelcomeMessageAsync(string message, string chatId, CancellationToken ct = default)
        {
            Sent.Add((chatId, message));
            return Task.CompletedTask;
        }
        // imherited from ITelegramNotifier, but not used in this test; just record the message and return true
        public Task<bool> SendDirectAsync(string chatId, string message, CancellationToken ct = default)
        {
            Sent.Add((chatId, message));
            return Task.FromResult(true);
        }
        public Task<bool> SendDirectFileAsync(string chatId, string caption, string fileName, string content, CancellationToken ct = default) =>
    Task.FromResult(true);
    }
}
