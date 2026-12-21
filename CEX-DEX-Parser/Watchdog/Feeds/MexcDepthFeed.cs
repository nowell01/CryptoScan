using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Watchdog.Feeds;

public sealed class MexcDepthFeed(IHttpClientFactory httpFactory, ILogger<MexcDepthFeed> logger) : IDepthFeed
{
    private static readonly Uri WsUri = new("wss://wbs-api.mexc.com/ws");

    public string VenueCode => "mexc";

    public async Task<BookSnapshot> GetSnapshotAsync(string symbol, CancellationToken ct)
    {
        var http = httpFactory.CreateClient("mexc");
        await using var stream = await http.GetStreamAsync(
            $"api/v3/depth?symbol={Uri.EscapeDataString(symbol)}&limit=5000", ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        return new BookSnapshot(
            root.GetProperty("lastUpdateId").GetInt64(),
            LevelParser.FromJson(root, "bids"),
            LevelParser.FromJson(root, "asks"));
    }

    public async Task StreamAsync(string symbol, ChannelWriter<DepthDelta> writer, CancellationToken ct)
    {
        using var ws = new ClientWebSocket();
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        ws.Options.KeepAliveTimeout = TimeSpan.FromSeconds(10);   // .NET 9+
        await ws.ConnectAsync(WsUri, ct);
        await WebSocketIo.SendJsonAsync(ws, new
        {
            method = "SUBSCRIPTION",
            @params = new[] { $"spot@public.aggre.depth.v3.api.pb@100ms@{symbol}" }
        }, ct);

        using var pingCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var ping = PingLoopAsync(ws, pingCts.Token);
        var buffer = new byte[64 * 1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var (type, data) = await WebSocketIo.ReceiveAsync(ws, buffer, ct);
                switch (type)
                {
                    case WebSocketMessageType.Close:
                        return;

                    case WebSocketMessageType.Text: // subscribe ack and PONG come as JSON text
                        var text = Encoding.UTF8.GetString(data);
                        if (text.Contains("Not Subscribed", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException($"MEXC refused subscription: {text}");
                        logger.LogDebug("MEXC {Symbol}: {Text}", symbol, text);
                        break;

                    case WebSocketMessageType.Binary: // market data comes as protobuf
                        if (ParseMessage(data) is { } delta) await writer.WriteAsync(delta, ct);
                        break;
                }
            }
        }
        finally
        {
            pingCts.Cancel();
            try { await ping; } catch { /* surfaced by receive */ }
        }
    }

    /// <summary>Public for tests.</summary>
    public static DepthDelta? ParseMessage(byte[] data)
    {
        var msg = PushDataV3ApiWrapper.Parser.ParseFrom(data);
        if (msg.BodyCase != PushDataV3ApiWrapper.BodyOneofCase.PublicAggreDepths) return null;

        var d = msg.PublicAggreDepths;
        return new DepthDelta(
            long.Parse(d.FromVersion, CultureInfo.InvariantCulture),
            long.Parse(d.ToVersion, CultureInfo.InvariantCulture),
            Map(d.Bids),
            Map(d.Asks));
    }

    private static List<PriceLevel> Map(IEnumerable<PublicAggreDepthV3ApiItem> items) =>
        items.Select(i => new PriceLevel(LevelParser.Dec(i.Price), LevelParser.Dec(i.Quantity))).ToList();

    private static async Task PingLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
        while (await timer.WaitForNextTickAsync(ct))
            await WebSocketIo.SendJsonAsync(ws, new { method = "PING" }, ct);
    }
}