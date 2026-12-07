namespace CEX_DEX_Parser.Data.Entities.Watchlist;

public class Token
{
    public int Id { get; set; }
    public string Symbol { get; set; } = "";          // "ABC"
    public string Name { get; set; } = "";            // "ABC Protocol"
    public string? Chain { get; set; }                // "bsc", "eth", ...
    public string? ContractAddress { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<Pair> Pairs { get; set; } = [];
}