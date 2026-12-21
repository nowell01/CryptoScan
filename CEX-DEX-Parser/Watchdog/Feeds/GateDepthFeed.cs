using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Watchdog.Feeds;

public sealed class GateDepthFeed(IHttpClientFactory httpFactory) : IDepthFeed
{
    private static readonly Uri WsUri = new("wss://api.gateio.ws/ws/v4/");
    private const string Channel = "spot.order_book_update";

    public string VenueCode => "gate";

    public async Task<BookSnapshot> GetSnapshotAsync(string symbol, CancellationToken ct)
    {
        var http = httpFactory.CreateClient("gate");
        var url = $"api/v4/spot/order_book?currency_pair={Uri.EscapeDataString(symbol)}&limit=100&with_id=true";
        await using var stream = await http.GetStreamAsync(url, ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        return new BookSnapshot(
            root.GetProperty("id").GetInt64(),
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
            time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            channel = Channel,
            @event = "subscribe",
            payload = new[] { symbol, "100ms" }
        }, ct);

        using var pingCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var ping = PingLoopAsync(ws, pingCts.Token);
        var buffer = new byte[64 * 1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var (type, data) = await WebSocketIo.ReceiveAsync(ws, buffer, ct);
                if (type == WebSocketMessageType.Close) return;
                if (ParseMessage(data) is { } delta) await writer.WriteAsync(delta, ct);
            }
        }
        finally
        {
            pingCts.Cancel();
            try { await ping; } catch { /* a dead socket shows up as a receive error */ }
        }
    }

    /// <summary>Public for tests. Returns null for acks, pongs and other channels.</summary>
    public static DepthDelta? ParseMessage(byte[] data)
    {
        using var doc = JsonDocument.Parse(data);
        var root = doc.RootElement;

        if (root.TryGetProperty("error", out var err) && err.ValueKind != JsonValueKind.Null)
            throw new InvalidOperationException($"Gate WS error: {err}");

        if (!root.TryGetProperty("channel", out var ch) || ch.GetString() != Channel) return null;
        if (!root.TryGetProperty("event", out var ev) || ev.GetString() != "update") return null;

        var r = root.GetProperty("result");
        return new DepthDelta(
            r.GetProperty("U").GetInt64(),
            r.GetProperty("u").GetInt64(),
            LevelParser.FromJson(r, "b"),
            LevelParser.FromJson(r, "a"));
    }

    private static async Task PingLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(ct))
            await WebSocketIo.SendJsonAsync(ws, new
            {
                time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                channel = "spot.ping"
            }, ct);
    }
}