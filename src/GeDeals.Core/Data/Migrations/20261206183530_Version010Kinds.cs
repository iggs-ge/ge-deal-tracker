using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version010Kinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "overruled_kind",
                table: "shop_items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "cheap_for_kind",
                table: "finds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_shop_items_overruled_kind",
                table: "shop_items",
                column: "overruled_kind",
                filter: "overruled_kind is not null");

            migrationBuilder.CreateIndex(
                name: "ix_finds_cheap_for_kind_rank_rank_pct_price_id",
                table: "finds",
                columns: new[] { "cheap_for_kind", "rank", "rank_pct", "price", "id" },
                descending: new[] { false, false, true, false, false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_shop_items_overruled_kind",
                table: "shop_items");

            migrationBuilder.DropIndex(
                name: "ix_finds_cheap_for_kind_rank_rank_pct_price_id",
                table: "finds");

            migrationBuilder.DropColumn(
                name: "overruled_kind",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "cheap_for_kind",
                table: "finds");
        }
    }
}
