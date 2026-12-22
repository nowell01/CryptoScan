namespace CEX_DEX_Parser.Data.Entities.Watchlist;

public class WatchdogReport
{
    public long Id { get; set; }
    public int TokenId { get; set; }
    public Token Token { get; set; } = null!;
    public DateTime WeekStartUtc { get; set; }
    public string FileName { get; set; } = "";
    public string Caption { get; set; } = "";
    public string Html { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime? SentUtc { get; set; }
}