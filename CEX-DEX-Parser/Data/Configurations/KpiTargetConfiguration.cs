using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class KpiTargetConfiguration : IEntityTypeConfiguration<KpiTarget>
{
    public void Configure(EntityTypeBuilder<KpiTarget> b)
    {
        b.Property(t => t.ContractRef).HasMaxLength(256);

        b.HasOne(t => t.Pair).WithMany(p => p.KpiTargets)
         .HasForeignKey(t => t.PairId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(t => new { t.PairId, t.EffectiveFrom });

        b.HasIndex(t => t.PairId)
         .IsUnique()
         .HasFilter("effective_to IS NULL")
         .HasDatabaseName("ux_kpi_targets_one_open_per_pair");

        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_kpi_targets_max_spread_bps", "max_spread_bps > 0");
            t.HasCheckConstraint("ck_kpi_targets_spread_order_size_usd", "spread_order_size_usd > 0");
            t.HasCheckConstraint("ck_kpi_targets_depth_band_pct", "depth_band_pct > 0 AND depth_band_pct <= 50");
            t.HasCheckConstraint("ck_kpi_targets_min_depth_usd_per_side", "min_depth_usd_per_side >= 0");
            t.HasCheckConstraint("ck_kpi_targets_min_uptime_pct", "min_uptime_pct >= 0 AND min_uptime_pct <= 100");
            t.HasCheckConstraint("ck_kpi_targets_effective_window", "effective_to IS NULL OR effective_to > effective_from");
        });
    }
}