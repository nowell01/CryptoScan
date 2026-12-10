using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CEX_DEX_Parser.Data.Configurations;

public class VenueConfiguration : IEntityTypeConfiguration<Venue>
{
    public void Configure(EntityTypeBuilder<Venue> b)
    {
        b.Property(v => v.Id).ValueGeneratedNever();
        b.Property(v => v.Code).HasMaxLength(32).IsRequired();
        b.HasIndex(v => v.Code).IsUnique();
        b.Property(v => v.Name).HasMaxLength(64).IsRequired();
        b.Property(v => v.Kind).HasConversion<string>().HasMaxLength(8);
        b.Property(v => v.ApiBaseUrl).HasMaxLength(256);

        b.HasData(
            new Venue { Id = 1, Code = "gate", Name = "Gate", Kind = VenueKind.Cex, ApiBaseUrl = "https://api.gateio.ws/api/v4" },
            new Venue { Id = 2, Code = "mexc", Name = "MEXC", Kind = VenueKind.Cex, ApiBaseUrl = "https://api.mexc.com" });
    }
}