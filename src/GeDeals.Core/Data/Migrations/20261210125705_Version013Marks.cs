using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version013Marks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "idea_marks",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    item_id = table.Column<long>(type: "bigint", nullable: true),
                    product_id = table.Column<long>(type: "bigint", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    niche_key = table.Column<string>(type: "text", nullable: true),
                    flip_id = table.Column<int>(type: "integer", nullable: true),
                    price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    reference = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    price_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "text", nullable: true),
                    source_code = table.Column<string>(type: "text", nullable: true),
                    written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_idea_marks", x => x.id);
                    table.ForeignKey(
                        name: "fk_idea_marks_flips_flip_id",
                        column: x => x.flip_id,
                        principalTable: "flips",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_idea_marks_shop_items_item_id",
                        column: x => x.item_id,
                        principalTable: "shop_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_idea_marks_shop_products_product_id",
                        column: x => x.product_id,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "idea_outcomes",
                columns: table => new
                {
                    mark_id = table.Column<long>(type: "bigint", nullable: false),
                    after_days = table.Column<short>(type: "smallint", nullable: false),
                    judged_on = table.Column<DateOnly>(type: "date", nullable: false),
                    result = table.Column<string>(type: "text", nullable: false),
                    reference_now = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    lowest_now = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    change_pct = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_idea_outcomes", x => new { x.mark_id, x.after_days });
                    table.ForeignKey(
                        name: "fk_idea_outcomes_idea_marks_mark_id",
                        column: x => x.mark_id,
                        principalTable: "idea_marks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_idea_marks_day",
                table: "idea_marks",
                column: "day");

            migrationBuilder.CreateIndex(
                name: "ix_idea_marks_flip_id",
                table: "idea_marks",
                column: "flip_id");

            migrationBuilder.CreateIndex(
                name: "ix_idea_marks_item_id",
                table: "idea_marks",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "ix_idea_marks_product_id",
                table: "idea_marks",
                column: "product_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "idea_outcomes");

            migrationBuilder.DropTable(
                name: "idea_marks");
        }
    }
}
