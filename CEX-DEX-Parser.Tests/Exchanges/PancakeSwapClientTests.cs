using CEX_DEX_Parser.Services;
using CEX_DEX_Parser.Services.ExchangeClients;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;

namespace CEX_DEX_Parser.Tests.Exchanges;

public class PancakeSwapClientTests
{
    private const string Usdt = "0x55d398326f99059fF775485246999027B3197955";

    // ---------- helpers ----------

    // Returns canned responses: buy leg (tokenIn=USDT), sell leg, and DexScreener volume
    private sealed class StubHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new(HttpStatusCode.NotFound);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(Respond(r));
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
        {
            BaseAddress = new Uri(name == "PancakeQuote" ? "https://swap.pancakeswap.com" : "https://api.dexscreener.com")
        };
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static string Quote(string outputAmountRaw, int impactBps, int outDecimals) =>
    "{\"best\":{" +
        $"\"outputAmount\":\"{outputAmountRaw}\"," +
        $"\"priceImpactBps\":{impactBps}," +
        $"\"priceImpactBpsWithoutFee\":{impactBps}," +
        "\"agg\":{\"routes\":[{\"path\":[{\"decimals\":18}," +
        $"{{\"decimals\":{outDecimals}}}" +
        "]}]}}}";

    private const string VolumeJson = """
        {"pairs":[{"chainId":"bsc","dexId":"pancakeswap","volume":{"h24":39622.60}}]}
        """;

    private static (PancakeSwapClient client, StubHandler handler) Create()
    {
        var handler = new StubHandler();
        return (new PancakeSwapClient(new StubFactory(handler), NullLogger<PancakeSwapClient>.Instance), handler);
    }

    private static bool IsBuyLeg(HttpRequestMessage r) => r.RequestUri!.Query.Contains($"tokenIn={Usdt}");
    private static bool IsQuote(HttpRequestMessage r) => r.RequestUri!.AbsolutePath.StartsWith("/v1/quote");

    // ---------- tests ----------

    [Fact]
    public async Task HealthyPool_ReturnsMidPriceAndVolume()
    {
        var (client, h) = Create();
        h.Respond = r => !IsQuote(r) ? Json(VolumeJson)
            : IsBuyLeg(r) ? Json(Quote("1680000000", 5, 6))                 // $500 -> 1680 TRX (6 decimals)
            : Json(Quote("495000000000000000000", 5, 18));                  // 1680 TRX -> $495

        var result = await client.GetPriceAsync("TRX/USDT");

        Assert.NotNull(result);
        // buy = 500/1680 = 0.297619..., sell = 495/1680 = 0.294642..., mid = 0.296130...
        Assert.InRange(result!.Price, 0.2961m, 0.2962m);
        Assert.Equal(39622.60m, result.Volume24h);
        Assert.Equal("PancakeSwap", result.Exchange);
    }

    [Fact]
    public async Task BrokenPool_RoundTripLoss_IsRejected()   // the TRX $0.0000048 class of bug
    {
        var (client, h) = Create();
        h.Respond = r => !IsQuote(r) ? Json(VolumeJson)
            : IsBuyLeg(r) ? Json(Quote("1680000000", 5, 6))
            : Json(Quote("100000000000000000000", 5, 18));                  // only $100 back from $500

        Assert.Null(await client.GetPriceAsync("TRX/USDT"));
    }

    [Fact]
    public async Task HighPriceImpact_IsRejected()
    {
        var (client, h) = Create();
        h.Respond = r => !IsQuote(r) ? Json(VolumeJson)
            : IsBuyLeg(r) ? Json(Quote("1680000000", 250, 6))               // 2.5% impact
            : Json(Quote("495000000000000000000", 5, 18));

        Assert.Null(await client.GetPriceAsync("TRX/USDT"));
    }

    [Fact]
    public async Task NoRoute404_ReturnsNull()
    {
        var (client, h) = Create();
        h.Respond = r => IsQuote(r) ? new HttpResponseMessage(HttpStatusCode.NotFound) : Json(VolumeJson);

        Assert.Null(await client.GetPriceAsync("TRX/USDT"));
    }

    [Fact]
    public async Task VolumeFailure_DoesNotBlockPrice()
    {
        var (client, h) = Create();
        h.Respond = r => !IsQuote(r) ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : IsBuyLeg(r) ? Json(Quote("1680000000", 5, 6))
            : Json(Quote("495000000000000000000", 5, 18));

        var result = await client.GetPriceAsync("TRX/USDT");

        Assert.NotNull(result);
        Assert.Equal(0m, result!.Volume24h);
    }

    [Fact]
    public async Task UnmappedToken_ReturnsNull_WithoutCallingApi()
    {
        var (client, h) = Create();
        var called = false;
        h.Respond = _ => { called = true; return new HttpResponseMessage(HttpStatusCode.OK); };

        Assert.Null(await client.GetPriceAsync("SUI/USDT"));
        Assert.False(called);
    }
}