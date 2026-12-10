using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class PairConfiguration : IEntityTypeConfiguration<Pair>
{
    public void Configure(EntityTypeBuilder<Pair> b)
    {
        b.Property(p => p.VenueSymbol).HasMaxLength(32).IsRequired();
        b.Property(p => p.QuoteAsset).HasMaxLength(16).IsRequired();

        b.HasOne(p => p.Token).WithMany(t => t.Pairs)
         .HasForeignKey(p => p.TokenId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Venue).WithMany(v => v.Pairs)
         .HasForeignKey(p => p.VenueId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(p => new { p.VenueId, p.VenueSymbol }).IsUnique();
    }
}