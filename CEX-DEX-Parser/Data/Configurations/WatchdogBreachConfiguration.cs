using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CEX_DEX_Parser.Data.Configurations.Watchlist;

public sealed class WatchdogBreachConfiguration : IEntityTypeConfiguration<WatchdogBreach>
{
    public void Configure(EntityTypeBuilder<WatchdogBreach> b)
    {
        // At most one open breach per pair, enforced by the database.
        b.HasIndex(x => x.PairId).IsUnique().HasFilter("ended_utc IS NULL");
        b.HasIndex(x => new { x.PairId, x.StartedUtc });

        b.HasOne(x => x.Pair).WithMany().HasForeignKey(x => x.PairId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.KpiTarget).WithMany().HasForeignKey(x => x.KpiTargetId).OnDelete(DeleteBehavior.Restrict);

        b.ToTable(t => t.HasCheckConstraint("ck_watchdog_breaches_period",
            "ended_utc IS NULL OR ended_utc > started_utc"));
    }
}