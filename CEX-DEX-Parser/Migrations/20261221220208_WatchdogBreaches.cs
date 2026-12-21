using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CEX_DEX_Parser.Migrations
{
    /// <inheritdoc />
    public partial class WatchdogBreaches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "watchdog_breaches",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    pair_id = table.Column<int>(type: "integer", nullable: false),
                    kpi_target_id = table.Column<int>(type: "integer", nullable: false),
                    started_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    alert_sent_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resolved_sent_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_watchdog_breaches", x => x.id);
                    table.CheckConstraint("ck_watchdog_breaches_period", "ended_utc IS NULL OR ended_utc > started_utc");
                    table.ForeignKey(
                        name: "fk_watchdog_breaches_kpi_targets_kpi_target_id",
                        column: x => x.kpi_target_id,
                        principalTable: "kpi_targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_watchdog_breaches_pairs_pair_id",
                        column: x => x.pair_id,
                        principalTable: "pairs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_watchdog_breaches_kpi_target_id",
                table: "watchdog_breaches",
                column: "kpi_target_id");

            migrationBuilder.CreateIndex(
                name: "ix_watchdog_breaches_pair_id",
                table: "watchdog_breaches",
                column: "pair_id",
                unique: true,
                filter: "ended_utc IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_watchdog_breaches_pair_id_started_utc",
                table: "watchdog_breaches",
                columns: new[] { "pair_id", "started_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "watchdog_breaches");
        }
    }
}
