using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CEX_DEX_Parser.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceSnapshotCapturedAtIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_price_snapshots_captured_at",
                table: "price_snapshots",
                column: "captured_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_price_snapshots_captured_at",
                table: "price_snapshots");
        }
    }
}
