using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version010Same : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "device_key",
                table: "shop_products",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "shop_not_same",
                columns: table => new
                {
                    product_a = table.Column<long>(type: "bigint", nullable: false),
                    product_b = table.Column<long>(type: "bigint", nullable: false),
                    said_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    skip_until = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_not_same", x => new { x.product_a, x.product_b });
                    table.ForeignKey(
                        name: "fk_shop_not_same_shop_products_product_a",
                        column: x => x.product_a,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_shop_not_same_shop_products_product_b",
                        column: x => x.product_b,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_device_key",
                table: "shop_products",
                column: "device_key");

            migrationBuilder.CreateIndex(
                name: "ix_shop_not_same_product_b",
                table: "shop_not_same",
                column: "product_b");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "shop_not_same");

            migrationBuilder.DropIndex(
                name: "ix_shop_products_device_key",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "device_key",
                table: "shop_products");
        }
    }
}
