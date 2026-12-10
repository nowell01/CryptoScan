namespace CEX_DEX_Parser.Data.Entities.Watchlist;
/*
 * A pair is one token on one venue, and it's the thing the collector polls. 
 * VenueSymbol is stored exactly as each exchange formats it, so the collector 
 * never has to build symbol strings itself. Each exchange formats them differently, 
 * which is a common source of bugs. IsActive = false pauses monitoring without deleting any history.
 */
public class Pair
{
    public int Id { get; set; }

    public int TokenId { get; set; }
    public Token Token { get; set; } = null!;

    public int VenueId { get; set; }
    public Venue Venue { get; set; } = null!;

    public string VenueSymbol { get; set; } = "";   // exactly as the exchange API expects: "ABC_USDT" on Gate, "ABCUSDT" on MEXC
    public string QuoteAsset { get; set; } = "USDT";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<KpiTarget> KpiTargets { get; set; } = [];
}