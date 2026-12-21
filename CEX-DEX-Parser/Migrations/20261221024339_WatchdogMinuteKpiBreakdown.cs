using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CEX_DEX_Parser.Migrations
{
    /// <inheritdoc />
    public partial class WatchdogMinuteKpiBreakdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "samples_ask_depth_ok",
                table: "watchdog_minutes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "samples_bid_depth_ok",
                table: "watchdog_minutes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "samples_spread_ok",
                table: "watchdog_minutes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "ck_watchdog_minutes_kpi_breakdown",
                table: "watchdog_minutes",
                sql: "samples_spread_ok <= samples_valid AND samples_bid_depth_ok <= samples_valid AND samples_ask_depth_ok <= samples_valid AND samples_within_target <= LEAST(samples_spread_ok, samples_bid_depth_ok, samples_ask_depth_ok)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_watchdog_minutes_kpi_breakdown",
                table: "watchdog_minutes");

            migrationBuilder.DropColumn(
                name: "samples_ask_depth_ok",
                table: "watchdog_minutes");

            migrationBuilder.DropColumn(
                name: "samples_bid_depth_ok",
                table: "watchdog_minutes");

            migrationBuilder.DropColumn(
                name: "samples_spread_ok",
                table: "watchdog_minutes");
        }
    }
}
