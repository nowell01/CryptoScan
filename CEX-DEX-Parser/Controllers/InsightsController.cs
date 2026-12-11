using CEX_DEX_Parser.Services.Insights;
using CEX_DEX_Parser.Services.LLM;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CEX_DEX_Parser.Controllers 
{
    [ApiController]
    [Route("api/insights")]
    public class InsightsController(AlertInsightsService insights, ILogger<InsightsController> logger)
        : ControllerBase
    {
        private static readonly int[] AllowedHours = [1, 6, 24, 168, 336];

        [HttpGet("summary")]
        [EnableRateLimiting("llm")]
        public async Task<IActionResult> Summary([FromQuery] int hours = 24, CancellationToken ct = default)
        {
            if (!AlertInsightsService.AllowedHours.Contains(hours))
                return BadRequest(new { error = $"hours must be one of: {string.Join(", ", AlertInsightsService.AllowedHours)}" });

            try
            {
                return Ok(await insights.GetSummaryAsync(hours, ct));
            }
            catch (LlmException ex)
            {
                logger.LogWarning(ex, "AI summary failed");
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { error = "AI summary temporarily unavailable" });
            }
        }
    }
}