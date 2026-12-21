namespace CEX_DEX_Parser.Data.Entities.Watchlist;

public class WatchdogBreach
{
    public long Id { get; set; }
    public int PairId { get; set; }
    public Pair Pair { get; set; } = null!;
    public int KpiTargetId { get; set; }
    public KpiTarget KpiTarget { get; set; } = null!;
    public DateTime StartedUtc { get; set; }      // first failing minute
    public DateTime? EndedUtc { get; set; }       // first minute of the OK run that closed it
    public DateTime? AlertSentUtc { get; set; }
    public DateTime? ResolvedSentUtc { get; set; }
}