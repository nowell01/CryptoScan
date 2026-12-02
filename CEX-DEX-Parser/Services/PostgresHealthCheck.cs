using CEX_DEX_Parser.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CEX_DEX_Parser.Services
{
    public class PostgresHealthCheck : IHealthCheck
    {
        private readonly IDbContextFactory<AppDbContext> _factory;
        public PostgresHealthCheck(IDbContextFactory<AppDbContext> factory) => _factory = factory;

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
        {
            try
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                return await db.Database.CanConnectAsync(ct)
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy("Cannot connect to Postgres");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Postgres check failed", ex);
            }
        }
    }
}