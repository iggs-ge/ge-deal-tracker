using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version013Gone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "item_disappearances",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    product_id = table.Column<long>(type: "bigint", nullable: false),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    source_code = table.Column<string>(type: "text", nullable: false),
                    list_key = table.Column<string>(type: "text", nullable: true),
                    first_seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    last_seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    gone_on = table.Column<DateOnly>(type: "date", nullable: false),
                    back_on = table.Column<DateOnly>(type: "date", nullable: true),
                    round_on = table.Column<DateOnly>(type: "date", nullable: true),
                    round_share = table.Column<decimal>(type: "numeric(6,4)", precision: 6, scale: 4, nullable: true),
                    why_left_out = table.Column<string>(type: "text", nullable: true),
                    backfilled = table.Column<bool>(type: "boolean", nullable: false),
                    written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_disappearances", x => x.id);
                    table.ForeignKey(
                        name: "fk_item_disappearances_shop_items_item_id",
                        column: x => x.item_id,
                        principalTable: "shop_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "list_rounds",
                columns: table => new
                {
                    source_code = table.Column<string>(type: "text", nullable: false),
                    list_key = table.Column<string>(type: "text", nullable: false),
                    round_done_on = table.Column<DateOnly>(type: "date", nullable: false),
                    live_items = table.Column<int>(type: "integer", nullable: false),
                    gone_items = table.Column<int>(type: "integer", nullable: false),
                    back_next_round = table.Column<int>(type: "integer", nullable: true),
                    rotating = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_list_rounds", x => new { x.source_code, x.list_key, x.round_done_on });
                    table.ForeignKey(
                        name: "fk_list_rounds_sources_source_code",
                        column: x => x.source_code,
                        principalTable: "sources",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_item_disappearances_item_id",
                table: "item_disappearances",
                column: "item_id",
                filter: "back_on is null");

            migrationBuilder.CreateIndex(
                name: "ix_item_disappearances_kind_code_gone_on",
                table: "item_disappearances",
                columns: new[] { "kind_code", "gone_on" });

            // The backfill (docs/PLAN_0.13.md, section 5.5): only the new tables are written.
            migrationBuilder.Sql(GeDeals.Core.Shops.Disappearances.BackfillSql);

            migrationBuilder.CreateIndex(
                name: "ix_item_disappearances_product_id",
                table: "item_disappearances",
                column: "product_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "item_disappearances");

            migrationBuilder.DropTable(
                name: "list_rounds");
        }
    }
}
