using CEX_DEX_Parser.DTOs;
using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services;
using Microsoft.AspNetCore.Mvc;

namespace CEX_DEX_Parser.Controllers
{
    [ApiController]
    [Route("api/prices")]
    public class PricesController : ControllerBase
    {
        private readonly PriceCache _cache;
        private readonly ExchangeService _exchangeService;

        public PricesController(PriceCache cache, ExchangeService exchangeService)
        {
            _cache = cache;
            _exchangeService = exchangeService;
        }

        // GET: api/prices — served from memory, refreshed every 30 s by PriceMonitorService
        [HttpGet]
        public ActionResult<IEnumerable<PriceComparisonDTO>> GetAll()
        {
            var all = _cache.All;
            if (all.Count == 0)
                return StatusCode(503, new { message = "Prices are warming up, try again in a few seconds." });

            Response.Headers["X-Prices-Updated"] = _cache.UpdatedAt.ToString("O");
            return all.Select(ToDto).ToList();
        }

        // GET: api/prices/{symbol}  — cache first; live fetch only for untracked symbols
        [HttpGet("{symbol}")]
        public async Task<ActionResult<PriceComparisonDTO>> GetBySymbol(string symbol)
        {
            var decoded = Uri.UnescapeDataString(symbol);

            var comparison = _cache.Get(decoded) ?? await _exchangeService.GetComparisonAsync(decoded);
            if (comparison == null)
                return NotFound(new { message = $"Error: Could not fetch prices for {decoded}." });

            return ToDto(comparison);
        }
        private static PriceComparisonDTO ToDto(PriceComparison c) => new()
        {
            Symbol = c.Symbol,
            Spread = c.Spread,
            SpreadPercent = c.SpreadPercent,
            HighestExchange = c.HighestExchange,
            LowestExchange = c.LowestExchange,
            Prices = c.Prices.Select(p => new ExchangePriceDTO
            {
                Exchange = p.Exchange,
                Symbol = p.Symbol,
                Price = p.Price,
                Volume24h = p.Volume24h,
                Timestamp = p.Timestamp
            }).ToList()
        };
    }
}
