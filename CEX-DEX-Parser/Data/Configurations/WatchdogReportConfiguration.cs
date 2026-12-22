using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CEX_DEX_Parser.Data.Configurations.Watchlist;

public sealed class WatchdogReportConfiguration : IEntityTypeConfiguration<WatchdogReport>
{
    public void Configure(EntityTypeBuilder<WatchdogReport> b)
    {
        b.Property(r => r.FileName).HasMaxLength(128).IsRequired();
        b.Property(r => r.Caption).HasMaxLength(1024).IsRequired();
        b.Property(r => r.Html).IsRequired();

        // One report per token per week, enforced by the database
        b.HasIndex(r => new { r.TokenId, r.WeekStartUtc }).IsUnique();
        b.HasOne(r => r.Token).WithMany().HasForeignKey(r => r.TokenId).OnDelete(DeleteBehavior.Restrict);
    }
}