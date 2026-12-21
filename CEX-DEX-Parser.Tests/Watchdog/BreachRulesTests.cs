using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Watchdog.Kpi;
using static CEX_DEX_Parser.Tests.Watchdog.KpiCalculatorTests;

namespace CEX_DEX_Parser.Tests.Watchdog;

public class BreachRulesTests
{
    private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    private static WatchdogMinute Fail(int i) => M(T0.AddMinutes(i), 60, 10);
    private static WatchdogMinute Ok(int i) => M(T0.AddMinutes(i), 60, 60);
    private static WatchdogMinute Unknown(int i) => M(T0.AddMinutes(i), 5, 0);

    [Theory]
    [InlineData(20, 0, MinuteState.Unknown)]
    [InlineData(60, 29, MinuteState.Fail)]
    [InlineData(60, 30, MinuteState.Ok)]   // exactly half is OK
    public void Classify(int valid, int within, MinuteState expected) =>
        Assert.Equal(expected, BreachRules.Classify(M(T0, valid, within)));

    [Fact]
    public void TrailingFails_CountedFromFirstFailure()
    {
        var rows = new[] { Ok(0) }.Concat(Enumerable.Range(1, 10).Select(Fail)).ToList();

        var (len, start) = BreachRules.TrailingRun(rows, MinuteState.Fail);

        Assert.Equal(10, len);
        Assert.Equal(T0.AddMinutes(1), start);
    }

    [Fact]
    public void UnknownMinutes_DoNotBreakTheRun()
    {
        var rows = new List<WatchdogMinute> { Fail(0), Fail(1), Unknown(2), Fail(3) };
        Assert.Equal(3, BreachRules.TrailingRun(rows, MinuteState.Fail).Length);
    }

    [Fact]
    public void OkMinute_BreaksTheRun()
    {
        var rows = new List<WatchdogMinute> { Fail(0), Ok(1), Fail(2), Fail(3) };
        Assert.Equal(2, BreachRules.TrailingRun(rows, MinuteState.Fail).Length);
    }
}