using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CEX_DEX_Parser.Migrations
{
    /// <inheritdoc />
    public partial class AddWatchlistKpiModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tokens",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    chain = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    contract_address = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tokens", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "venues",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    api_base_url = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_venues", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pairs",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    token_id = table.Column<int>(type: "integer", nullable: false),
                    venue_id = table.Column<int>(type: "integer", nullable: false),
                    venue_symbol = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    quote_asset = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pairs", x => x.id);
                    table.ForeignKey(
                        name: "fk_pairs_tokens_token_id",
                        column: x => x.token_id,
                        principalTable: "tokens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pairs_venues_venue_id",
                        column: x => x.venue_id,
                        principalTable: "venues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "kpi_targets",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    pair_id = table.Column<int>(type: "integer", nullable: false),
                    max_spread_bps = table.Column<decimal>(type: "numeric", nullable: false),
                    spread_order_size_usd = table.Column<decimal>(type: "numeric", nullable: false),
                    depth_band_pct = table.Column<decimal>(type: "numeric", nullable: false),
                    min_depth_usd_per_side = table.Column<decimal>(type: "numeric", nullable: false),
                    min_uptime_pct = table.Column<decimal>(type: "numeric", nullable: false),
                    effective_from = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    contract_ref = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kpi_targets", x => x.id);
                    table.CheckConstraint("ck_kpi_targets_depth_band_pct", "depth_band_pct > 0 AND depth_band_pct <= 50");
                    table.CheckConstraint("ck_kpi_targets_effective_window", "effective_to IS NULL OR effective_to > effective_from");
                    table.CheckConstraint("ck_kpi_targets_max_spread_bps", "max_spread_bps > 0");
                    table.CheckConstraint("ck_kpi_targets_min_depth_usd_per_side", "min_depth_usd_per_side >= 0");
                    table.CheckConstraint("ck_kpi_targets_min_uptime_pct", "min_uptime_pct >= 0 AND min_uptime_pct <= 100");
                    table.CheckConstraint("ck_kpi_targets_spread_order_size_usd", "spread_order_size_usd > 0");
                    table.ForeignKey(
                        name: "fk_kpi_targets_pairs_pair_id",
                        column: x => x.pair_id,
                        principalTable: "pairs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "venues",
                columns: new[] { "id", "api_base_url", "code", "kind", "name" },
                values: new object[,]
                {
                    { 1, "https://api.gateio.ws/api/v4", "gate", "Cex", "Gate" },
                    { 2, "https://api.mexc.com", "mexc", "Cex", "MEXC" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_kpi_targets_pair_id_effective_from",
                table: "kpi_targets",
                columns: new[] { "pair_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "ux_kpi_targets_one_open_per_pair",
                table: "kpi_targets",
                column: "pair_id",
                unique: true,
                filter: "effective_to IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_pairs_token_id",
                table: "pairs",
                column: "token_id");

            migrationBuilder.CreateIndex(
                name: "ix_pairs_venue_id_venue_symbol",
                table: "pairs",
                columns: new[] { "venue_id", "venue_symbol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tokens_chain_contract_address",
                table: "tokens",
                columns: new[] { "chain", "contract_address" },
                unique: true,
                filter: "contract_address IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tokens_symbol",
                table: "tokens",
                column: "symbol");

            migrationBuilder.CreateIndex(
                name: "ix_venues_code",
                table: "venues",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kpi_targets");

            migrationBuilder.DropTable(
                name: "pairs");

            migrationBuilder.DropTable(
                name: "tokens");

            migrationBuilder.DropTable(
                name: "venues");
        }
    }
}
