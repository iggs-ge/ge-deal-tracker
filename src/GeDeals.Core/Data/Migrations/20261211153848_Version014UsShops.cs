using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <summary>US Shopify shops (docs/PLAN_0.14.md, section 8): only adds. pg_trgm, us_shops, us_items, us_prices, us_hours and settings.us_lane.</summary>
    public partial class Version014UsShops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.AddColumn<string>(
                name: "us_lane",
                table: "settings",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.CreateTable(
                name: "us_hours",
                columns: table => new
                {
                    hour = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requests = table.Column<int>(type: "integer", nullable: false),
                    bytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_us_hours", x => x.hour);
                });

            migrationBuilder.CreateTable(
                name: "us_items",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    source_code = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    brand = table.Column<string>(type: "text", nullable: true),
                    site_kind = table.Column<string>(type: "text", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    sku = table.Column<string>(type: "text", nullable: true),
                    device_key = table.Column<string>(type: "text", nullable: true),
                    maker_key = table.Column<string>(type: "text", nullable: true),
                    lego_set = table.Column<string>(type: "text", nullable: true),
                    condition = table.Column<string>(type: "text", nullable: false),
                    grams = table.Column<int>(type: "integer", nullable: true),
                    price_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    old_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    price_from = table.Column<bool>(type: "boolean", nullable: false),
                    in_stock = table.Column<bool>(type: "boolean", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    gone_on = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_us_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_us_items_sources_source_code",
                        column: x => x.source_code,
                        principalTable: "sources",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "us_shops",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    host = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    group_code = table.Column<string>(type: "text", nullable: true),
                    country = table.Column<string>(type: "text", nullable: true),
                    currency = table.Column<string>(type: "text", nullable: true),
                    products_count = table.Column<int>(type: "integer", nullable: true),
                    ships_to_us = table.Column<bool>(type: "boolean", nullable: true),
                    grams_share = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: true),
                    rank = table.Column<int>(type: "integer", nullable: true),
                    from_list = table.Column<string>(type: "text", nullable: true),
                    source_code = table.Column<string>(type: "text", nullable: true),
                    sells_used = table.Column<bool>(type: "boolean", nullable: false),
                    off_by_owner = table.Column<bool>(type: "boolean", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    checked_on = table.Column<DateOnly>(type: "date", nullable: true),
                    next_check_on = table.Column<DateOnly>(type: "date", nullable: true),
                    next_page = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    round_started_on = table.Column<DateOnly>(type: "date", nullable: true),
                    round_done_on = table.Column<DateOnly>(type: "date", nullable: true),
                    only_first_page = table.Column<bool>(type: "boolean", nullable: false),
                    last_read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    robots_text = table.Column<string>(type: "text", nullable: true),
                    robots_read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    refused_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_us_shops", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "us_prices",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    us_item_id = table.Column<long>(type: "bigint", nullable: false),
                    price_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    old_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    price_from = table.Column<bool>(type: "boolean", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    first_day = table.Column<DateOnly>(type: "date", nullable: false),
                    last_day = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_us_prices", x => x.id);
                    table.ForeignKey(
                        name: "fk_us_prices_us_items_us_item_id",
                        column: x => x.us_item_id,
                        principalTable: "us_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_us_items_device_key",
                table: "us_items",
                column: "device_key");

            migrationBuilder.CreateIndex(
                name: "ix_us_items_kind_code_price_usd",
                table: "us_items",
                columns: new[] { "kind_code", "price_usd" });

            migrationBuilder.CreateIndex(
                name: "ix_us_items_lego_set",
                table: "us_items",
                column: "lego_set");

            migrationBuilder.CreateIndex(
                name: "ix_us_items_maker_key",
                table: "us_items",
                column: "maker_key");

            migrationBuilder.CreateIndex(
                name: "ix_us_items_seen_on",
                table: "us_items",
                column: "seen_on");

            migrationBuilder.CreateIndex(
                name: "ix_us_items_source_code_external_id",
                table: "us_items",
                columns: new[] { "source_code", "external_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_us_items_title",
                table: "us_items",
                column: "title")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_us_prices_us_item_id_first_day",
                table: "us_prices",
                columns: new[] { "us_item_id", "first_day" });

            migrationBuilder.CreateIndex(
                name: "ix_us_shops_host",
                table: "us_shops",
                column: "host",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_us_shops_next_check_on",
                table: "us_shops",
                column: "next_check_on");

            migrationBuilder.CreateIndex(
                name: "ix_us_shops_source_code",
                table: "us_shops",
                column: "source_code");

            migrationBuilder.CreateIndex(
                name: "ix_us_shops_state_group_code",
                table: "us_shops",
                columns: new[] { "state", "group_code" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "us_hours");

            migrationBuilder.DropTable(
                name: "us_prices");

            migrationBuilder.DropTable(
                name: "us_shops");

            migrationBuilder.DropTable(
                name: "us_items");

            // The way back: the sources of US shops, and what was counted for them, go with their tables. No Georgian row is touched.
            migrationBuilder.Sql("""
                delete from collection_runs where source_code in (select code from sources where reader = 'shopify-us');
                delete from source_usage where source_code in (select code from sources where reader = 'shopify-us');
                delete from source_days where source_code in (select code from sources where reader = 'shopify-us');
                delete from alerts where source_code in (select code from sources where reader = 'shopify-us');
                delete from sources where reader = 'shopify-us';
                """);

            migrationBuilder.DropColumn(
                name: "us_lane",
                table: "settings");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
