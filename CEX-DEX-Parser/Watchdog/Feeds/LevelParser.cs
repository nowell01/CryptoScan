using System.Globalization;
using System.Text.Json;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Watchdog.Feeds;

internal static class LevelParser
{
    public static decimal Dec(string s) =>
        decimal.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

    // Parses [["price","qty"], ...]. Gate WS, Gate REST and MEXC REST all use this shape.
    public static List<PriceLevel> FromJson(JsonElement array)
    {
        var list = new List<PriceLevel>(array.GetArrayLength());
        foreach (var lvl in array.EnumerateArray())
            list.Add(new PriceLevel(Dec(lvl[0].GetString()!), Dec(lvl[1].GetString()!)));
        return list;
    }

    public static List<PriceLevel> FromJson(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var arr) ? FromJson(arr) : [];
}