using CEX_DEX_Parser.Services;

namespace CEX_DEX_Parser.Tests.Services;

public class SymbolAllowlistTests
{
    private static readonly SymbolAllowlist List = new(["BTC/USDT", "PEPE/USDT"]);

    [Theory]
    [InlineData("BTC/USDT")]
    [InlineData("btc/usdt")]
    [InlineData(" BTC/USDT ")]
    public void KnownSymbol_ResolvesToCanonical(string input)
    {
        Assert.True(List.TryResolve(input, out var canonical));
        Assert.Equal("BTC/USDT", canonical);
    }

    [Theory]
    [InlineData("FAKE1/USDT")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("../test")]                 // what ..%252Ftest becomes after one decode
    [InlineData("BTC/USDT&limit=1000")]     // query injection attempt
    [InlineData("BTC%2FUSDT")]              // still-encoded input must not match
    public void UnknownOrMalicious_IsRejected(string? input)
    {
        Assert.False(List.TryResolve(input, out _));
    }

    [Fact]
    public void OverlongInput_IsRejected()
    {
        Assert.False(List.TryResolve(new string('A', 33), out _));
    }

    [Fact]
    public void FullDecodePath_DoubleEncodedTraversal_IsRejected()
    {
        // ASP.NET hands the controller "..%2Ftest" for a request to /api/prices/..%252Ftest
        var decoded = Uri.UnescapeDataString("..%2Ftest");
        Assert.False(List.TryResolve(decoded, out _));
    }
}