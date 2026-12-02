using CEX_DEX_Parser.Models;

namespace CEX_DEX_Parser.Services
{
    public class PriceCache
    {
        private volatile IReadOnlyList<PriceComparison> _all = Array.Empty<PriceComparison>();
        public DateTime UpdatedAt { get; private set; }

        public IReadOnlyList<PriceComparison> All => _all;

        public PriceComparison? Get(string symbol) =>
            _all.FirstOrDefault(c => string.Equals(c.Symbol, symbol, StringComparison.OrdinalIgnoreCase));

        public void Set(IEnumerable<PriceComparison> comparisons)
        {
            _all = comparisons.ToList();
            UpdatedAt = DateTime.UtcNow;
        }
    }
}