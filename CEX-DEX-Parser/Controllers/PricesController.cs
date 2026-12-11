using CEX_DEX_Parser.DTOs;
using CEX_DEX_Parser.Mappers;
using CEX_DEX_Parser.Models;
using CEX_DEX_Parser.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CEX_DEX_Parser.Controllers
{
    [ApiController]
    [Route("api/prices")]
    [EnableRateLimiting("api")]
    public class PricesController : ControllerBase
    {
        private readonly PriceCache _cache;
        private readonly ExchangeService _exchangeService;
        private readonly SymbolAllowlist _allowlist;

        public PricesController(PriceCache cache, ExchangeService exchangeService, SymbolAllowlist allowlist)
        {
            _cache = cache;
            _exchangeService = exchangeService;
            _allowlist = allowlist;
        }

        // GET: api/prices — served from memory, refreshed every 30 s by PriceMonitorService
        [HttpGet]
        public ActionResult<IEnumerable<PriceComparisonDTO>> GetAll()
        {
            var all = _cache.All;
            if (all.Count == 0)
                return StatusCode(503, new { message = "Prices are warming up, try again in a few seconds." });

            Response.Headers["X-Prices-Updated"] = _cache.UpdatedAt.ToString("O");
            return all.Select(PriceComparisonMapper.ToDto).ToList();
        }

        // GET: api/prices/{symbol}  — cache first; live fetch only for untracked symbols
        [HttpGet("{symbol}")]
        public ActionResult<PriceComparisonDTO> GetBySymbol(string symbol)
        {
            // Route values keep %2F encoded ("BTC%2FUSDT"), so decode exactly once…
            var decoded = Uri.UnescapeDataString(symbol);

            // …then accept only an exact tracked symbol. Unknown or malicious input stops here.
            if (!_allowlist.TryResolve(decoded, out var canonical))
                return NotFound(new { message = "Unknown symbol." });

            // Only PriceMonitorService talks to exchanges. A miss means the first 30 s cycle hasn't finished.
            var comparison = _cache.Get(canonical);
            if (comparison is null)
            {
                Response.Headers.RetryAfter = "30";
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { message = "Prices are warming up. Try again shortly." });
            }

            return PriceComparisonMapper.ToDto(comparison);
        }
    }
}
