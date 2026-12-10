using CEX_DEX_Parser.Data.Entities.Watchlist;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public class TokenConfiguration : IEntityTypeConfiguration<Token>
{
    public void Configure(EntityTypeBuilder<Token> b)
    {
        b.Property(t => t.Symbol).HasMaxLength(32).IsRequired();
        b.Property(t => t.Name).HasMaxLength(128).IsRequired();
        b.Property(t => t.Chain).HasMaxLength(32);
        b.Property(t => t.ContractAddress).HasMaxLength(128);

        b.HasIndex(t => new { t.Chain, t.ContractAddress })
         .IsUnique()
         .HasFilter("contract_address IS NOT NULL");
        b.HasIndex(t => t.Symbol);
    }
}