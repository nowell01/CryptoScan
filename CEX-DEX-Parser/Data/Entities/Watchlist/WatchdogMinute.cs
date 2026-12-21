namespace CEX_DEX_Parser.Data.Entities.Watchlist;

public class WatchdogMinute
{
    public long Id { get; set; }
    public int PairId { get; set; }
    public Pair Pair { get; set; } = null!;
    public int KpiTargetId { get; set; }          // which contract numbers this minute was judged by
    public KpiTarget KpiTarget { get; set; } = null!;
    public DateTime MinuteUtc { get; set; }       // start of the minute

    public int SamplesTotal { get; set; }
    public int SamplesValid { get; set; }
    public int SamplesWithinTarget { get; set; }
    public int SamplesSpreadOk { get; set; }
    public int SamplesBidDepthOk { get; set; }
    public int SamplesAskDepthOk { get; set; }
    public int Resyncs { get; set; }

    public decimal? MidLast { get; set; }
    public decimal? SpreadBpsMedian { get; set; }
    public decimal? SpreadBpsP95 { get; set; }
    public decimal? EffSpreadBpsMedian { get; set; }
    public decimal? EffSpreadBpsP95 { get; set; }
    public decimal? BidDepth1PctMedian { get; set; }
    public decimal? AskDepth1PctMedian { get; set; }
    public decimal? BidDepth2PctMedian { get; set; }
    public decimal? AskDepth2PctMedian { get; set; }
    public decimal? BidDepth5PctMedian { get; set; }
    public decimal? AskDepth5PctMedian { get; set; }
}