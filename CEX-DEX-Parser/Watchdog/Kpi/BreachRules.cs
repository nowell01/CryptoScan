using CEX_DEX_Parser.Data.Entities.Watchlist;

namespace CEX_DEX_Parser.Watchdog.Kpi;

public enum MinuteState { Unknown, Ok, Fail }

public static class BreachRules
{
    public const int OpenAfterFailMinutes = 10;
    public const int CloseAfterOkMinutes = 3;
    public const int MinValidSamples = 30;

    public static MinuteState Classify(WatchdogMinute m) =>
        m.SamplesValid < MinValidSamples ? MinuteState.Unknown
        : m.SamplesWithinTarget * 2 < m.SamplesValid ? MinuteState.Fail
        : MinuteState.Ok;

    /// <summary>
    /// Length and start of the run of <paramref name="state"/> minutes at the END of the list
    /// (oldest → newest). Unknown minutes are skipped: they neither extend nor break the run.
    /// </summary>
    public static (int Length, DateTime? StartUtc) TrailingRun(IReadOnlyList<WatchdogMinute> ordered, MinuteState state)
    {
        var length = 0;
        DateTime? start = null;
        for (var i = ordered.Count - 1; i >= 0; i--)
        {
            var s = Classify(ordered[i]);
            if (s == MinuteState.Unknown) continue;
            if (s != state) break;
            length++;
            start = ordered[i].MinuteUtc;
        }
        return (length, start);
    }
}