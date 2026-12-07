namespace CEX_DEX_Parser.Data.Entities.Watchlist;

public class Venue
{
    public int Id { get; set; }                 // set manually, see Step 2
    public string Code { get; set; } = "";      // "gate", "mexc": stable key used in code
    public string Name { get; set; } = "";      // display name
    public VenueKind Kind { get; set; }
    public string? ApiBaseUrl { get; set; }

    public List<Pair> Pairs { get; set; } = [];
}