using CEX_DEX_Parser.Services.ExchangeClients;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text;

namespace CEX_DEX_Parser.Tests.Exchanges;

public class BulkTickerClientTests
{
    private sealed class StubFactory(string body, HttpStatusCode code) : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls;

        public HttpClient CreateClient(string name) =>
            new(this, disposeHandler: false) { BaseAddress = new Uri("https://test.local") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(new HttpResponseMessage(code)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private static (BulkTickerClient Client, StubFactory Http) Create(
        string exchange, string body, HttpStatusCode code = HttpStatusCode.OK)
    {
        var f = new StubFactory(body, code);
        BulkTickerClient client = exchange switch
        {
            "Kraken" => new KrakenClient(f, NullLogger<KrakenClient>.Instance),
            "HTX" => new HtxClient(f, NullLogger<HtxClient>.Instance),
            "MEXC" => new MexcClient(f, NullLogger<MexcClient>.Instance),
            _ => new GateClient(f, NullLogger<GateClient>.Instance)
        };
        return (client, f);
    }

    private const string Kraken = """
        {"error":[],"result":{
          "BTC/USD":{"a":["102","1","1"],"b":["100","1","1"],"v":["1","200"],"p":["90","100"]},
          "BTC/USDT":{"a":["202","1","1"],"b":["200","1","1"],"v":["1","200"],"p":["90","100"]}}}
        """;
    private const string Htx = """
        {"status":"ok","data":[{"symbol":"btcusdt","bid":100,"ask":102,"amount":7,"vol":20000}]}
        """;
    private const string Mexc = """
        [{"symbol":"BTCUSDT","bidPrice":"100","askPrice":"102","volume":"7","quoteVolume":"20000"}]
        """;
    private const string Gate = """
        [{"currency_pair":"BTC_USDT","highest_bid":"100","lowest_ask":"102","base_volume":"7","quote_volume":"20000"}]
        """;

    [Theory]
    [InlineData("Kraken", Kraken)]
    [InlineData("HTX", Htx)]
    [InlineData("MEXC", Mexc)]
    [InlineData("Gate", Gate)]
    public async Task ReturnsMidPriceAndUsdVolume(string exchange, string body)
    {
        var p = await Create(exchange, body).Client.GetPriceAsync("BTC/USDT");

        Assert.NotNull(p);
        Assert.Equal(exchange, p!.Exchange);
        Assert.Equal("BTC/USDT", p.Symbol);
        Assert.Equal(101m, p.Price);
        Assert.Equal(20_000m, p.Volume24h);
    }

    [Theory]
    [InlineData("0", "0.0535", "50000")]        // nobody is buying
    [InlineData("", "", "50000")]               // Gate sends "" for an empty side
    public async Task UntradableMarket_IsRejected(string bid, string ask, string volume)
    {
        var body = $$"""
            [{"currency_pair":"STRK_USDT","highest_bid":"{{bid}}","lowest_ask":"{{ask}}","quote_volume":"{{volume}}"}]
            """;

        Assert.Null(await Create("Gate", body).Client.GetPriceAsync("STRK/USDT"));
    }

    [Fact]
    public async Task ReadsScientificNotation()     // HTX sends SHIB as 3.14e-06
    {
        var body = """{"status":"ok","data":[{"symbol":"shibusdt","bid":3.14e-06,"ask":3.16e-06,"vol":59834}]}""";

        var p = await Create("HTX", body).Client.GetPriceAsync("SHIB/USDT");

        Assert.Equal(0.00000315m, p!.Price);
    }

    [Theory]
    [InlineData("Kraken", """{"error":["EGeneral:Too many requests"]}""", HttpStatusCode.OK)]
    [InlineData("HTX", """{"status":"error","err-msg":"busy"}""", HttpStatusCode.OK)]
    [InlineData("Gate", "", HttpStatusCode.TooManyRequests)]
    public async Task Failure_ReturnsNull_AndIsNotRetriedForEverySymbol(string exchange, string body, HttpStatusCode code)
    {
        var (client, http) = Create(exchange, body, code);

        Assert.Null(await client.GetPriceAsync("BTC/USDT"));
        Assert.Null(await client.GetPriceAsync("ETH/USDT"));
        Assert.Equal(1, http.Calls);
    }

    [Fact]
    public async Task OneRequestServesAllSymbols()
    {
        var (client, http) = Create("Gate", Gate);

        await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => client.GetPriceAsync("BTC/USDT")));

        Assert.Equal(1, http.Calls);
    }

    [Fact]
    public async Task LowVolumeMarket_IsStillReturned()     // the dashboard shows it; ArbitrageDetector ignores it
    {
        var body = """[{"currency_pair":"STRK_USDT","highest_bid":"0.0531","lowest_ask":"0.0535","quote_volume":"681"}]""";

        Assert.Equal(681m, (await Create("Gate", body).Client.GetPriceAsync("STRK/USDT"))!.Volume24h);
    }
}
