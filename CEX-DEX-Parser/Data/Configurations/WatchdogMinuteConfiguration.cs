using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CEX_DEX_Parser.Data.Configurations.Watchlist;

public sealed class WatchdogMinuteConfiguration : IEntityTypeConfiguration<WatchdogMinute>
{
    public void Configure(EntityTypeBuilder<WatchdogMinute> b)
    {
        b.HasIndex(m => new { m.PairId, m.MinuteUtc }).IsUnique();

        // Restrict: evidence must never disappear because someone deleted a pair or target.
        b.HasOne(m => m.Pair).WithMany().HasForeignKey(m => m.PairId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(m => m.KpiTarget).WithMany().HasForeignKey(m => m.KpiTargetId).OnDelete(DeleteBehavior.Restrict);

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_watchdog_minutes_samples",
                "samples_valid >= 0 AND samples_valid <= samples_total AND samples_within_target <= samples_valid");
            t.HasCheckConstraint("ck_watchdog_minutes_resyncs", "resyncs >= 0");
            t.HasCheckConstraint("ck_watchdog_minutes_kpi_breakdown",
                "samples_spread_ok <= samples_valid AND samples_bid_depth_ok <= samples_valid AND samples_ask_depth_ok <= samples_valid " +
                "AND samples_within_target <= LEAST(samples_spread_ok, samples_bid_depth_ok, samples_ask_depth_ok)");
        });
    }
}