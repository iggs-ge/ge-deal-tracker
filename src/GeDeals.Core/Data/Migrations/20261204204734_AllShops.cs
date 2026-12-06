using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using NpgsqlTypes;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AllShops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "first_for_me",
                table: "sources",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "look",
                table: "sources",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reader",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reader_row",
                table: "sources",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rules_answer",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "rules_answered_on",
                table: "sources",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "site_goods",
                table: "sources",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "terms_read_on",
                table: "sources",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "terms_url",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "terms_words",
                table: "sources",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "trouble",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "trouble_since",
                table: "sources",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "evidence",
                table: "shops",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "condition",
                table: "shop_products",
                type: "text",
                nullable: false,
                defaultValue: "New");

            migrationBuilder.AddColumn<long[]>(
                name: "apart",
                table: "shop_products",
                type: "bigint[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "fact_key",
                table: "shop_products",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "facts",
                table: "shop_products",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<bool>(
                name: "kind_chosen",
                table: "shop_products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "shop_prices",
                type: "text",
                nullable: false,
                defaultValue: "GEL");

            migrationBuilder.AddColumn<string>(
                name: "condition",
                table: "shop_prices",
                type: "text",
                nullable: false,
                defaultValue: "New");

            migrationBuilder.AddColumn<bool>(
                name: "price_from",
                table: "shop_prices",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<short>(
                name: "gap_days",
                table: "shop_prices",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<int>(
                name: "round_cards",
                table: "shop_lists",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "whole_cards",
                table: "shop_lists",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "asked",
                table: "shop_items",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "asked_in",
                table: "shop_items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attributes",
                table: "shop_items",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "condition",
                table: "shop_items",
                type: "text",
                nullable: false,
                defaultValue: "New");

            migrationBuilder.AddColumn<bool>(
                name: "price_from",
                table: "shop_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "published_on",
                table: "shop_items",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "stock_count",
                table: "shop_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "variant_of",
                table: "shop_items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "facts_version",
                table: "settings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "finds_version",
                table: "settings",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "finds",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    product_id = table.Column<long>(type: "bigint", nullable: true),
                    listing_id = table.Column<long>(type: "bigint", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    condition = table.Column<string>(type: "text", nullable: false),
                    brand = table.Column<string>(type: "text", nullable: true),
                    shops = table.Column<string[]>(type: "text[]", nullable: false),
                    sizes = table.Column<string[]>(type: "text[]", nullable: false),
                    sizes_sure = table.Column<bool>(type: "boolean", nullable: false),
                    for_whom = table.Column<string>(type: "text", nullable: true),
                    price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(14,4)", precision: 14, scale: 4, nullable: true),
                    unit = table.Column<string>(type: "text", nullable: true),
                    price_from = table.Column<bool>(type: "boolean", nullable: false),
                    asked = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    asked_in = table.Column<string>(type: "text", nullable: true),
                    gone = table.Column<bool>(type: "boolean", nullable: false),
                    offer_pct = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    prices = table.Column<short>(type: "smallint", nullable: false),
                    model_key = table.Column<string>(type: "text", nullable: true),
                    rank = table.Column<short>(type: "smallint", nullable: false),
                    rank_pct = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    offer_until = table.Column<DateOnly>(type: "date", nullable: true),
                    facts = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'"),
                    words = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: false),
                    gap_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    gap_pct = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    gap_reason = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_finds", x => x.id);
                    table.CheckConstraint("ck_finds_what", "(product_id is null) <> (listing_id is null)");
                    table.ForeignKey(
                        name: "fk_finds_listings_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_finds_shop_products_product_id",
                        column: x => x.product_id,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "niche_marks",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    followed = table.Column<bool>(type: "boolean", nullable: false),
                    hidden = table.Column<bool>(type: "boolean", nullable: false),
                    told = table.Column<JsonElement>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_niche_marks", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "niches",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    facts = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'"),
                    signs = table.Column<JsonElement>(type: "jsonb", nullable: false),
                    against = table.Column<JsonElement>(type: "jsonb", nullable: false),
                    goods = table.Column<int>(type: "integer", nullable: false),
                    sellers = table.Column<int>(type: "integer", nullable: false),
                    ideas = table.Column<JsonElement>(type: "jsonb", nullable: false),
                    begin_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    left_over_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    most_to_pay_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    lowest_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    lowest_product_id = table.Column<long>(type: "bigint", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    early_until = table.Column<DateOnly>(type: "date", nullable: true),
                    calculated_on = table.Column<DateOnly>(type: "date", nullable: false),
                    first_shown_on = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_niches", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "shop_stock",
                columns: table => new
                {
                    item_id = table.Column<long>(type: "bigint", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    stock = table.Column<string>(type: "text", nullable: false),
                    stock_count = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_stock", x => new { x.item_id, x.day });
                    table.ForeignKey(
                        name: "fk_shop_stock_shop_items_item_id",
                        column: x => x.item_id,
                        principalTable: "shop_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "site_kinds",
                columns: table => new
                {
                    source_code = table.Column<string>(type: "text", nullable: false),
                    site_kind = table.Column<string>(type: "text", nullable: false),
                    kind_code = table.Column<string>(type: "text", nullable: false),
                    chosen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_site_kinds", x => new { x.source_code, x.site_kind });
                });

            // The first day of reading, which /shops and the ideas ask.
            migrationBuilder.CreateIndex(
                name: "ix_shop_items_first_seen_at",
                table: "shop_items",
                column: "first_seen_at");

            migrationBuilder.CreateIndex(
                name: "ix_shop_products_fact_key",
                table: "shop_products",
                column: "fact_key");

            migrationBuilder.CreateIndex(
                name: "ix_finds_kind_code_price",
                table: "finds",
                columns: new[] { "kind_code", "price" });

            migrationBuilder.CreateIndex(
                name: "ix_finds_kind_code_rank_rank_pct",
                table: "finds",
                columns: new[] { "kind_code", "rank", "rank_pct" });

            migrationBuilder.CreateIndex(
                name: "ix_finds_listing_id",
                table: "finds",
                column: "listing_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_finds_model_key",
                table: "finds",
                column: "model_key");

            migrationBuilder.CreateIndex(
                name: "ix_finds_product_id",
                table: "finds",
                column: "product_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_finds_rank_rank_pct_price_id",
                table: "finds",
                columns: new[] { "rank", "rank_pct", "price", "id" },
                descending: new[] { false, true, false, false });

            migrationBuilder.CreateIndex(
                name: "ix_finds_gap_gel_id",
                table: "finds",
                columns: new[] { "gap_gel", "id" },
                descending: new[] { true, false },
                filter: "gap_gel > 0");

            migrationBuilder.CreateIndex(
                name: "ix_finds_offer_until",
                table: "finds",
                column: "offer_until",
                filter: "offer_pct is not null");

            migrationBuilder.CreateIndex(
                name: "ix_finds_shops",
                table: "finds",
                column: "shops")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_finds_words",
                table: "finds",
                column: "words")
                .Annotation("Npgsql:IndexMethod", "gin");

            // The phones of breezy.ge were a kind of their own. Their condition says it now.
            migrationBuilder.Sql("""
                update shop_items set condition = 'Used' where read_on = 'breezy';
                update shop_prices set condition = 'Used' where item_id in (select id from shop_items where read_on = 'breezy');
                update shop_products p set condition = 'Used' where exists (select 1 from shop_items i where i.product_id = p.id and i.read_on = 'breezy');
                update shop_items set kind_code = case kind_code when 'used-phones' then 'phones' when 'used-laptops' then 'laptops' when 'used-tablets' then 'tablets' when 'used-watches' then 'smart-watches' else 'tech' end where kind_code in ('used', 'used-phones', 'used-laptops', 'used-tablets', 'used-watches');
                update shop_products set kind_code = case kind_code when 'used-phones' then 'phones' when 'used-laptops' then 'laptops' when 'used-tablets' then 'tablets' when 'used-watches' then 'smart-watches' else 'tech' end where kind_code in ('used', 'used-phones', 'used-laptops', 'used-tablets', 'used-watches');
                update shop_lists set kind_code = case kind_code when 'used-phones' then 'phones' when 'used-laptops' then 'laptops' when 'used-tablets' then 'tablets' when 'used-watches' then 'smart-watches' else 'tech' end where kind_code in ('used', 'used-phones', 'used-laptops', 'used-tablets', 'used-watches');
                update shop_targets set kind_code = case kind_code when 'used-phones' then 'phones' when 'used-laptops' then 'laptops' when 'used-tablets' then 'tablets' when 'used-watches' then 'smart-watches' else 'tech' end where kind_code in ('used', 'used-phones', 'used-laptops', 'used-tablets', 'used-watches');
                """);
            migrationBuilder.Sql(AnalyticsViews.CreateMarket);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AnalyticsViews.DropMarket);
            // The version before knows none of these sites.
            migrationBuilder.Sql("""
                create temp table new_sites on commit drop as select code from sources where reader is not null or look is not null;
                create temp table new_goods on commit drop as select id, product_id from shop_items where read_on in (select code from new_sites);
                delete from alerts where source_code in (select code from new_sites);
                delete from collection_runs where source_code in (select code from new_sites);
                delete from source_usage where source_code in (select code from new_sites);
                delete from shop_prices where item_id in (select id from new_goods);
                delete from shop_items where id in (select id from new_goods);
                delete from shop_products p where id in (select product_id from new_goods)
                    and not exists (select 1 from shop_items i where i.product_id = p.id) and not exists (select 1 from shop_targets t where t.product_id = p.id);
                delete from shops s where code = own_source_code and code in (select code from new_sites)
                    and not exists (select 1 from shop_items i where i.shop_code = s.code) and not exists (select 1 from shop_targets t where t.shop_code = s.code);
                update shops set own_source_code = null where own_source_code in (select code from new_sites);
                delete from sources where code in (select code from new_sites);
                """);

            migrationBuilder.DropTable(
                name: "finds");

            migrationBuilder.DropIndex(
                name: "ix_shop_items_first_seen_at",
                table: "shop_items");

            migrationBuilder.DropTable(
                name: "niche_marks");

            migrationBuilder.DropTable(
                name: "niches");

            migrationBuilder.DropTable(
                name: "shop_stock");

            migrationBuilder.DropTable(
                name: "site_kinds");

            migrationBuilder.DropIndex(
                name: "ix_shop_products_fact_key",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "first_for_me",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "look",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "reader",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "reader_row",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "rules_answer",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "rules_answered_on",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "site_goods",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "terms_read_on",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "terms_url",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "terms_words",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "trouble",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "trouble_since",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "evidence",
                table: "shops");

            migrationBuilder.DropColumn(
                name: "condition",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "apart",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "fact_key",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "facts",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "kind_chosen",
                table: "shop_products");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "shop_prices");

            migrationBuilder.DropColumn(
                name: "condition",
                table: "shop_prices");

            migrationBuilder.DropColumn(
                name: "price_from",
                table: "shop_prices");

            migrationBuilder.DropColumn(
                name: "gap_days",
                table: "shop_prices");

            migrationBuilder.DropColumn(
                name: "round_cards",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "whole_cards",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "asked",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "asked_in",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "attributes",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "condition",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "price_from",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "published_on",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "stock_count",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "variant_of",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "facts_version",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "finds_version",
                table: "settings");

            migrationBuilder.Sql(AnalyticsViews.CreateShops);
        }
    }
}
