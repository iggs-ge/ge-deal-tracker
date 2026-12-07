using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version010Now : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "list_page",
                table: "shop_items",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "round_seen_at",
                table: "shop_items",
                type: "timestamp with time zone",
                nullable: true);

            // A round that runs at the upgrade goes on as before: what it saw is in seen_at (docs/PLAN_0.10.md, section 7.2). A new column, filled once.
            migrationBuilder.Sql("update shop_items set round_seen_at = seen_at where list_key is not null");

            migrationBuilder.AddColumn<int>(
                name: "update_id",
                table: "collection_runs",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "shop_updates",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    asked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    scope = table.Column<string>(type: "text", nullable: false),
                    product_id = table.Column<long>(type: "bigint", nullable: true),
                    find = table.Column<string>(type: "jsonb", nullable: true),
                    source_code = table.Column<string>(type: "text", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    not_before = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    plan = table.Column<string>(type: "jsonb", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_updates", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_collection_runs_update_id",
                table: "collection_runs",
                column: "update_id");

            migrationBuilder.CreateIndex(
                name: "ix_shop_updates_asked_at",
                table: "shop_updates",
                column: "asked_at");

            migrationBuilder.AddForeignKey(
                name: "fk_collection_runs_shop_updates_update_id",
                table: "collection_runs",
                column: "update_id",
                principalTable: "shop_updates",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_collection_runs_shop_updates_update_id",
                table: "collection_runs");

            migrationBuilder.DropTable(
                name: "shop_updates");

            migrationBuilder.DropIndex(
                name: "ix_collection_runs_update_id",
                table: "collection_runs");

            migrationBuilder.DropColumn(
                name: "list_page",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "round_seen_at",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "update_id",
                table: "collection_runs");
        }
    }
}
