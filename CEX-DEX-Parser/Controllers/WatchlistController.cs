using CEX_DEX_Parser.Services.Watchlist;
using Microsoft.AspNetCore.Mvc;

namespace CEX_DEX_Parser.Controllers;

[ApiController]
[Route("api/watchlist")]
public class WatchlistController(IWatchlistStore store, IWebHostEnvironment env) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WatchedPair>>> Get([FromQuery] DateTime? asOf, CancellationToken ct)
    {
        if (!env.IsDevelopment()) return NotFound();

        var at = asOf?.ToUniversalTime() ?? DateTime.UtcNow;
        return Ok(await store.GetActiveAsync(at, ct));
    }
}