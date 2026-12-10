using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version012Changes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "kind_index_weeks",
                columns: table => new
                {
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    week = table.Column<DateOnly>(type: "date", nullable: false),
                    link = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: true),
                    index_value = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    matched_items = table.Column<int>(type: "integer", nullable: false),
                    matched_products = table.Column<int>(type: "integer", nullable: false),
                    shops = table.Column<int>(type: "integer", nullable: false),
                    left_out = table.Column<int>(type: "integer", nullable: false),
                    median_change_pct = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    gap = table.Column<string>(type: "text", nullable: true),
                    written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kind_index_weeks", x => new { x.kind_code, x.week });
                });

            migrationBuilder.CreateTable(
                name: "price_changes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    old_price_id = table.Column<long>(type: "bigint", nullable: false),
                    new_price_id = table.Column<long>(type: "bigint", nullable: false),
                    old_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    new_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    change_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    change_pct = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    old_last_day = table.Column<DateOnly>(type: "date", nullable: false),
                    new_first_day = table.Column<DateOnly>(type: "date", nullable: false),
                    check_first = table.Column<bool>(type: "boolean", nullable: false),
                    offer_started = table.Column<bool>(type: "boolean", nullable: false),
                    offer_ended = table.Column<bool>(type: "boolean", nullable: false),
                    written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_price_changes", x => x.id);
                    table.ForeignKey(
                        name: "fk_price_changes_shop_items_item_id",
                        column: x => x.item_id,
                        principalTable: "shop_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_price_changes_shop_prices_new_price_id",
                        column: x => x.new_price_id,
                        principalTable: "shop_prices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_price_changes_shop_prices_old_price_id",
                        column: x => x.old_price_id,
                        principalTable: "shop_prices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_price_changes_change_pct",
                table: "price_changes",
                column: "change_pct");

            migrationBuilder.CreateIndex(
                name: "ix_price_changes_item_id",
                table: "price_changes",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "ix_price_changes_new_first_day",
                table: "price_changes",
                column: "new_first_day");

            migrationBuilder.CreateIndex(
                name: "ix_price_changes_new_price_id",
                table: "price_changes",
                column: "new_price_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_price_changes_old_price_id",
                table: "price_changes",
                column: "old_price_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kind_index_weeks");

            migrationBuilder.DropTable(
                name: "price_changes");
        }
    }
}
