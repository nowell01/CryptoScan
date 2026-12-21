using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CEX_DEX_Parser.Migrations
{
    /// <inheritdoc />
    public partial class WatchdogMinutes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "watchdog_minutes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    pair_id = table.Column<int>(type: "integer", nullable: false),
                    kpi_target_id = table.Column<int>(type: "integer", nullable: false),
                    minute_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    samples_total = table.Column<int>(type: "integer", nullable: false),
                    samples_valid = table.Column<int>(type: "integer", nullable: false),
                    samples_within_target = table.Column<int>(type: "integer", nullable: false),
                    resyncs = table.Column<int>(type: "integer", nullable: false),
                    mid_last = table.Column<decimal>(type: "numeric", nullable: true),
                    spread_bps_median = table.Column<decimal>(type: "numeric", nullable: true),
                    spread_bps_p95 = table.Column<decimal>(type: "numeric", nullable: true),
                    eff_spread_bps_median = table.Column<decimal>(type: "numeric", nullable: true),
                    eff_spread_bps_p95 = table.Column<decimal>(type: "numeric", nullable: true),
                    bid_depth1pct_median = table.Column<decimal>(type: "numeric", nullable: true),
                    ask_depth1pct_median = table.Column<decimal>(type: "numeric", nullable: true),
                    bid_depth2pct_median = table.Column<decimal>(type: "numeric", nullable: true),
                    ask_depth2pct_median = table.Column<decimal>(type: "numeric", nullable: true),
                    bid_depth5pct_median = table.Column<decimal>(type: "numeric", nullable: true),
                    ask_depth5pct_median = table.Column<decimal>(type: "numeric", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_watchdog_minutes", x => x.id);
                    table.CheckConstraint("ck_watchdog_minutes_resyncs", "resyncs >= 0");
                    table.CheckConstraint("ck_watchdog_minutes_samples", "samples_valid >= 0 AND samples_valid <= samples_total AND samples_within_target <= samples_valid");
                    table.ForeignKey(
                        name: "fk_watchdog_minutes_kpi_targets_kpi_target_id",
                        column: x => x.kpi_target_id,
                        principalTable: "kpi_targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_watchdog_minutes_pairs_pair_id",
                        column: x => x.pair_id,
                        principalTable: "pairs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_watchdog_minutes_kpi_target_id",
                table: "watchdog_minutes",
                column: "kpi_target_id");

            migrationBuilder.CreateIndex(
                name: "ix_watchdog_minutes_pair_id_minute_utc",
                table: "watchdog_minutes",
                columns: new[] { "pair_id", "minute_utc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "watchdog_minutes");
        }
    }
}
