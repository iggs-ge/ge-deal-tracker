using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Shops : Migration
    {
        /// <summary>Written out: later versions can have more of them.</summary>
        private const string Sites = "'ekalata', '2nabiji', 'dressup', 'europroduct', 'zgapari', 'domino', 'gorgia', 'pricechek', 'topsport', 'biblusi'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "read_every_days",
                table: "sources",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "robots_failed_at",
                table: "sources",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "robots_read_at",
                table: "sources",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "robots_text",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "shops",
                table: "settings",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "seen_at",
                table: "alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "shop_item_id",
                table: "alerts",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "shop_target_id",
                table: "alerts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "shop_lists",
                columns: table => new
                {
                    source_code = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "text", nullable: false),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    next_page = table.Column<int>(type: "integer", nullable: false),
                    total_pages = table.Column<int>(type: "integer", nullable: true),
                    round_done_on = table.Column<DateOnly>(type: "date", nullable: true),
                    failed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    left_out = table.Column<int>(type: "integer", nullable: false),
                    cut = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_lists", x => new { x.source_code, x.key });
                    table.ForeignKey(
                        name: "fk_shop_lists_sources_source_code",
                        column: x => x.source_code,
                        principalTable: "sources",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shop_products",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    barcode = table.Column<string>(type: "text", nullable: true),
                    code_key = table.Column<string>(type: "text", nullable: true),
                    name_key = table.Column<string>(type: "text", nullable: true),
                    model_key = table.Column<string>(type: "text", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    brand = table.Column<string>(type: "text", nullable: true),
                    model_code = table.Column<string>(type: "text", nullable: true),
                    colour = table.Column<string>(type: "text", nullable: true),
                    detail = table.Column<string>(type: "text", nullable: true),
                    size_amount = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    size_unit = table.Column<string>(type: "text", nullable: true),
                    for_whom = table.Column<string>(type: "text", nullable: true),
                    search_text = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_products", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shops",
                columns: table => new
                {
                    code = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: true),
                    own_source_code = table.Column<string>(type: "text", nullable: true),
                    private_use = table.Column<bool>(type: "boolean", nullable: false),
                    rules_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shops", x => x.code);
                    table.ForeignKey(
                        name: "fk_shops_sources_own_source_code",
                        column: x => x.own_source_code,
                        principalTable: "sources",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shop_items",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_id = table.Column<long>(type: "bigint", nullable: false),
                    shop_code = table.Column<string>(type: "text", nullable: false),
                    read_on = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    list_key = table.Column<string>(type: "text", nullable: true),
                    title = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: true),
                    barcode = table.Column<string>(type: "text", nullable: true),
                    maker_code = table.Column<string>(type: "text", nullable: true),
                    brand = table.Column<string>(type: "text", nullable: true),
                    size_amount = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    size_unit = table.Column<string>(type: "text", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    place = table.Column<string>(type: "text", nullable: false),
                    stock = table.Column<string>(type: "text", nullable: false),
                    sizes = table.Column<string>(type: "jsonb", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    price_for = table.Column<string>(type: "text", nullable: false),
                    old_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    offer_from = table.Column<DateOnly>(type: "date", nullable: true),
                    offer_until = table.Column<DateOnly>(type: "date", nullable: true),
                    unit_price = table.Column<decimal>(type: "numeric(14,4)", precision: 14, scale: 4, nullable: true),
                    unit = table.Column<string>(type: "text", nullable: true),
                    check_size = table.Column<bool>(type: "boolean", nullable: false),
                    verdict = table.Column<string>(type: "text", nullable: false),
                    facts = table.Column<string>(type: "jsonb", nullable: false),
                    rank = table.Column<short>(type: "smallint", nullable: false),
                    rank_pct = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_shop_items_shop_products_product_id",
                        column: x => x.product_id,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_shop_items_shops_shop_code",
                        column: x => x.shop_code,
                        principalTable: "shops",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shop_targets",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_id = table.Column<long>(type: "bigint", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    brand = table.Column<string>(type: "text", nullable: true),
                    size_amount = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    size_unit = table.Column<string>(type: "text", nullable: true),
                    size_name = table.Column<string>(type: "text", nullable: true),
                    for_whom = table.Column<string>(type: "text", nullable: true),
                    shop_code = table.Column<string>(type: "text", nullable: true),
                    good_price = table.Column<bool>(type: "boolean", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    per_unit = table.Column<bool>(type: "boolean", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    told = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'"),
                    reached = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_targets", x => x.id);
                    table.CheckConstraint("ck_shop_targets_what", "(product_id is null) <> (kind_code is null)");
                    table.ForeignKey(
                        name: "fk_shop_targets_shop_products_product_id",
                        column: x => x.product_id,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_shop_targets_shops_shop_code",
                        column: x => x.shop_code,
                        principalTable: "shops",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shop_prices",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    price_for = table.Column<string>(type: "text", nullable: false),
                    old_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    reduced = table.Column<bool>(type: "boolean", nullable: false),
                    offer_from = table.Column<DateOnly>(type: "date", nullable: true),
                    offer_until = table.Column<DateOnly>(type: "date", nullable: true),
                    first_offer_until = table.Column<DateOnly>(type: "date", nullable: true),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    look_days = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_prices", x => x.id);
                    table.ForeignKey(
                        name: "fk_shop_prices_shop_items_item_id",
                        column: x => x.item_id,
                        principalTable: "shop_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_alerts_shop_item_id",
                table: "alerts",
                column: "shop_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_alerts_shop_target_id",
                table: "alerts",
                column: "shop_target_id");

            migrationBuilder.CreateIndex(
                name: "ix_shop_items_product_id",
                table: "shop_items",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_shop_items_read_on_external_id",
                table: "shop_items",
                columns: new[] { "read_on", "external_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shop_items_seen_on",
                table: "shop_items",
                column: "seen_on");

            migrationBuilder.CreateIndex(
                name: "ix_shop_items_shop_code",
                table: "shop_items",
                column: "shop_code");

            migrationBuilder.CreateIndex(
                name: "ix_shop_prices_item_id_first_seen_at",
                table: "shop_prices",
                columns: new[] { "item_id", "first_seen_at" });

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_barcode",
                table: "shop_products",
                column: "barcode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_code_key",
                table: "shop_products",
                column: "code_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_kind_code",
                table: "shop_products",
                column: "kind_code");

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_model_key",
                table: "shop_products",
                column: "model_key");

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_name_key",
                table: "shop_products",
                column: "name_key");

            migrationBuilder.CreateIndex(
                name: "ix_shop_targets_product_id",
                table: "shop_targets",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_shop_targets_shop_code",
                table: "shop_targets",
                column: "shop_code");

            migrationBuilder.CreateIndex(
                name: "ix_shops_own_source_code",
                table: "shops",
                column: "own_source_code");

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_shop_items_shop_item_id",
                table: "alerts",
                column: "shop_item_id",
                principalTable: "shop_items",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_shop_targets_shop_target_id",
                table: "alerts",
                column: "shop_target_id",
                principalTable: "shop_targets",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql(AnalyticsViews.CreateShops);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The program before this cannot read the new words in old columns. Only what belongs to shops goes.
            migrationBuilder.Sql(AnalyticsViews.DropShops);
            migrationBuilder.Sql($"""
                delete from alerts where kind = 'ShopPrice' or source_code in ({Sites});
                delete from collection_runs where kind in ('Shop', 'Robots') or source_code in ({Sites});
                delete from source_usage where kind in ('Shop', 'Robots') or source_code in ({Sites});
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_alerts_shop_items_shop_item_id",
                table: "alerts");

            migrationBuilder.DropForeignKey(
                name: "fk_alerts_shop_targets_shop_target_id",
                table: "alerts");

            migrationBuilder.DropTable(
                name: "shop_lists");

            migrationBuilder.DropTable(
                name: "shop_prices");

            migrationBuilder.DropTable(
                name: "shop_targets");

            migrationBuilder.DropTable(
                name: "shop_items");

            migrationBuilder.DropTable(
                name: "shop_products");

            migrationBuilder.DropTable(
                name: "shops");

            migrationBuilder.DropIndex(
                name: "ix_alerts_shop_item_id",
                table: "alerts");

            migrationBuilder.DropIndex(
                name: "ix_alerts_shop_target_id",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "read_every_days",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "robots_failed_at",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "robots_read_at",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "robots_text",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "shops",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "seen_at",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "shop_item_id",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "shop_target_id",
                table: "alerts");

            migrationBuilder.Sql($"delete from sources where code in ({Sites});");
        }
    }
}
