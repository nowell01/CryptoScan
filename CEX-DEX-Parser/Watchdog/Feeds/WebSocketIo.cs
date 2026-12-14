using System.Net.WebSockets;
using System.Text.Json;

namespace CEX_DEX_Parser.Watchdog.Feeds;

internal static class WebSocketIo
{
    public static async Task<(WebSocketMessageType Type, byte[] Data)> ReceiveAsync(
        ClientWebSocket ws, byte[] buffer, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        ValueWebSocketReceiveResult r;
        do
        {
            r = await ws.ReceiveAsync(buffer.AsMemory(), ct);
            ms.Write(buffer, 0, r.Count);
        } while (!r.EndOfMessage);
        return (r.MessageType, ms.ToArray());
    }

    public static Task SendJsonAsync(ClientWebSocket ws, object payload, CancellationToken ct) =>
        ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(payload), WebSocketMessageType.Text, true, ct);
}