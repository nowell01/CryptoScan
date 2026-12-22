using CEX_DEX_Parser.Data.Entities;
using CEX_DEX_Parser.Data.Entities.Watchlist;
using CEX_DEX_Parser.Models;
using Microsoft.EntityFrameworkCore;

namespace CEX_DEX_Parser.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<AlertLog> AlertLogs => Set<AlertLog>();
        public DbSet<PriceSnapshot> PriceSnapshots => Set<PriceSnapshot>();
        public DbSet<ExchangePriceRow> ExchangePrices => Set<ExchangePriceRow>();
        public DbSet<TelegramSubscriber> TelegramSubscribers => Set<TelegramSubscriber>();
        public DbSet<Venue> Venues => Set<Venue>();
        public DbSet<Token> Tokens => Set<Token>();
        public DbSet<Pair> Pairs => Set<Pair>();
        public DbSet<KpiTarget> KpiTargets => Set<KpiTarget>();
        public DbSet<WatchdogMinute> WatchdogMinutes => Set<WatchdogMinute>();
        public DbSet<WatchdogBreach> WatchdogBreaches => Set<WatchdogBreach>();
        public DbSet<WatchdogReport> WatchdogReports => Set<WatchdogReport>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            // alert_logs
            b.Entity<AlertLog>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.Id).HasMaxLength(36);
                e.Property(x => x.Symbol).HasMaxLength(20).IsRequired();
                e.Property(x => x.HighExchange).HasMaxLength(32).IsRequired();
                e.Property(x => x.LowExchange).HasMaxLength(32).IsRequired();
                // decimals: no HasPrecision -> unbounded numeric (exact for PEPE/SHIB and BTC)
                e.HasIndex(x => x.TriggeredAt);
                e.HasIndex(x => new { x.Symbol, x.TriggeredAt });
            });

            // price_snapshots
            b.Entity<PriceSnapshot>(e =>
            {
                e.Property(x => x.Symbol).HasMaxLength(20).IsRequired();
                e.Property(x => x.HighestExchange).HasMaxLength(32).IsRequired();
                e.Property(x => x.LowestExchange).HasMaxLength(32).IsRequired();
                e.HasIndex(x => new { x.Symbol, x.CapturedAt });
                e.HasIndex(x => x.CapturedAt);  // for time-range queries and the retention delete

                e.HasMany(x => x.Prices)
                 .WithOne(p => p.Snapshot)
                 .HasForeignKey(p => p.SnapshotId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // exchange_prices
            b.Entity<ExchangePriceRow>(e =>
            {
                e.ToTable("exchange_prices");
                e.Property(x => x.Exchange).HasMaxLength(32).IsRequired();
                e.Property(x => x.Symbol).HasMaxLength(20).IsRequired();
                e.HasIndex(x => new { x.Symbol, x.Exchange, x.Timestamp });
            });

            // telegram_subscribers
            b.Entity<TelegramSubscriber>(e =>
            {
                e.HasKey(x => x.ChatId);
                e.Property(x => x.ChatId).HasMaxLength(32);
            });

            // watchlist: venues, tokens, pairs, kpi_targets
            // Picks up every IEntityTypeConfiguration<T> in this project (Data/Configurations/*)
            b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }
    }
}