using CEX_DEX_Parser.Watchdog.Books;
using CEX_DEX_Parser.Watchdog.Feeds;
using Google.Protobuf;
using System.Text;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class FeedParsingTests
{
    [Fact]
    public void Gate_Update_IsParsed()
    {
        const string json = """
        {"time":1606294781,"time_ms":1606294781236,"channel":"spot.order_book_update","event":"update",
         "result":{"t":1606294781123,"e":"depthUpdate","E":1606294781,"s":"BTC_USDT",
                   "U":48776301,"u":48776306,
                   "b":[["19137.74","0.0001"],["19088.37","0"]],"a":[["19137.75","0.6135"]]}}
        """;

        var d = GateDepthFeed.ParseMessage(Encoding.UTF8.GetBytes(json))!;

        Assert.Equal(48776301, d.FirstId);
        Assert.Equal(48776306, d.LastId);
        Assert.Equal(2, d.Bids.Count);
        Assert.Equal(0m, d.Bids[1].Quantity);
        Assert.Equal(0.6135m, d.Asks[0].Quantity);
    }

    [Fact]
    public void Gate_Pong_IsIgnored()
    {
        var d = GateDepthFeed.ParseMessage(Encoding.UTF8.GetBytes(
            """{"time":1,"channel":"spot.pong","event":"","result":null}"""));
        Assert.Null(d);
    }

    [Fact]
    public void Mexc_Depth_IsParsed()
    {
        var msg = new PushDataV3ApiWrapper
        {
            Channel = "spot@public.aggre.depth.v3.api.pb@100ms@BTCUSDT",
            Symbol = "BTCUSDT",
            PublicAggreDepths = new PublicAggreDepthsV3Api
            {
                FromVersion = "10023",
                ToVersion = "10025",
                Bids = { new PublicAggreDepthV3ApiItem { Price = "100", Quantity = "4" } }
            }
        };

        var d = MexcDepthFeed.ParseMessage(msg.ToByteArray())!;

        Assert.Equal(10023, d.FirstId);
        Assert.Equal(10025, d.LastId);
        Assert.Equal(new PriceLevel(100m, 4m), d.Bids[0]);
        Assert.Empty(d.Asks);
    }

    [Fact]
    public void Mexc_OtherChannel_IsIgnored()
    {
        var msg = new PushDataV3ApiWrapper { Channel = "x", PublicAggreDeals = new PublicAggreDealsV3Api() };
        Assert.Null(MexcDepthFeed.ParseMessage(msg.ToByteArray()));
    }
}