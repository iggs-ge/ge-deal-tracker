using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class WholeMarket : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_alerts_listings_listing_id",
                table: "alerts");

            migrationBuilder.DropForeignKey(
                name: "fk_deals_focus_targets_focus_target_id",
                table: "deals");

            migrationBuilder.DropForeignKey(
                name: "fk_deals_listings_listing_id",
                table: "deals");

            migrationBuilder.DropForeignKey(
                name: "fk_deals_rules_rule_id",
                table: "deals");

            migrationBuilder.DropForeignKey(
                name: "fk_listing_snapshots_listings_listing_id",
                table: "listing_snapshots");

            migrationBuilder.AddColumn<string>(
                name: "blocked_kind",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "daily_page_limit",
                table: "sources",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "retry_after",
                table: "sources",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "rules",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_default",
                table: "rules",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "alike_by_title",
                table: "product_groups",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "product_id",
                table: "product_groups",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "median_per_m2usd",
                table: "market_prices",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "p25per_m2gel",
                table: "market_prices",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "p75per_m2gel",
                table: "market_prices",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category_code",
                table: "listings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "search_text",
                table: "listings",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "market_high_gel",
                table: "listing_valuations",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "market_low_gel",
                table: "listing_valuations",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "not_enough_reason",
                table: "listing_valuations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "room_gel",
                table: "listing_valuations",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "site_order_date",
                table: "listing_snapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category_code",
                table: "focus_targets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "focus_targets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_evaluated_at",
                table: "focus_targets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category_code",
                table: "collection_runs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "alerts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reasons",
                table: "alerts",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "advice_history",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    listing_id = table.Column<long>(type: "bigint", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    rule_version = table.Column<int>(type: "integer", nullable: false),
                    verdict = table.Column<string>(type: "text", nullable: false),
                    confidence = table.Column<string>(type: "text", nullable: false),
                    comparables = table.Column<int>(type: "integer", nullable: false),
                    price_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    market_price_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    below_market_pct = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    max_buy_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    net_profit_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_advice_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_advice_history_listings_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "category_nodes",
                columns: table => new
                {
                    code = table.Column<string>(type: "text", nullable: false),
                    parent_code = table.Column<string>(type: "text", nullable: true),
                    category = table.Column<string>(type: "text", nullable: false),
                    label_ka = table.Column<string>(type: "text", nullable: false),
                    label_en = table.Column<string>(type: "text", nullable: false),
                    words = table.Column<string>(type: "text", nullable: false),
                    size = table.Column<string>(type: "text", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    rotation_enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_category_nodes", x => x.code);
                    table.ForeignKey(
                        name: "fk_category_nodes_category_nodes_parent_code",
                        column: x => x.parent_code,
                        principalTable: "category_nodes",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "external_facts",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    source_code = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "text", nullable: false),
                    period = table.Column<string>(type: "text", nullable: false),
                    values = table.Column<string>(type: "jsonb", nullable: false),
                    url = table.Column<string>(type: "text", nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_external_facts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "listing_versions",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    listing_id = table.Column<long>(type: "bigint", nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    category_code = table.Column<string>(type: "text", nullable: true),
                    deal_type = table.Column<string>(type: "text", nullable: false),
                    seller_type = table.Column<string>(type: "text", nullable: false),
                    city = table.Column<string>(type: "text", nullable: true),
                    area_m2 = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    attributes = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_listing_versions", x => x.id);
                    table.ForeignKey(
                        name: "fk_listing_versions_listings_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "source_usage",
                columns: table => new
                {
                    source_code = table.Column<string>(type: "text", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    pages = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_source_usage", x => new { x.source_code, x.day, x.kind });
                });

            migrationBuilder.CreateTable(
                name: "deal_checks",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    category_code = table.Column<string>(type: "text", nullable: false),
                    input = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deal_checks", x => x.id);
                    table.ForeignKey(
                        name: "fk_deal_checks_category_nodes_category_code",
                        column: x => x.category_code,
                        principalTable: "category_nodes",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "live_checks",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "text", nullable: false),
                    category_code = table.Column<string>(type: "text", nullable: false),
                    filters = table.Column<string>(type: "jsonb", nullable: false),
                    keep = table.Column<string>(type: "text", nullable: false),
                    refresh_minutes = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    stop_requested = table.Column<bool>(type: "boolean", nullable: false),
                    source_codes = table.Column<string[]>(type: "text[]", nullable: false),
                    current_source = table.Column<string>(type: "text", nullable: true),
                    pages_planned = table.Column<int>(type: "integer", nullable: false),
                    pages_read = table.Column<int>(type: "integer", nullable: false),
                    listings_read = table.Column<int>(type: "integer", nullable: false),
                    new_count = table.Column<int>(type: "integer", nullable: false),
                    problem = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    focus_target_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_checks", x => x.id);
                    table.ForeignKey(
                        name: "fk_live_checks_category_nodes_category_code",
                        column: x => x.category_code,
                        principalTable: "category_nodes",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_live_checks_focus_targets_focus_target_id",
                        column: x => x.focus_target_id,
                        principalTable: "focus_targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "own_prices",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    category_code = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    attributes = table.Column<string>(type: "jsonb", nullable: false),
                    city = table.Column<string>(type: "text", nullable: true),
                    area_m2 = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "text", nullable: false),
                    price_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    price_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    sold = table.Column<bool>(type: "boolean", nullable: false),
                    seen_on = table.Column<DateOnly>(type: "date", nullable: false),
                    place = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_own_prices", x => x.id);
                    table.ForeignKey(
                        name: "fk_own_prices_category_nodes_category_code",
                        column: x => x.category_code,
                        principalTable: "category_nodes",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "products",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    category = table.Column<string>(type: "text", nullable: false),
                    category_code = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    filters = table.Column<string>(type: "jsonb", nullable: false),
                    search_text = table.Column<string>(type: "text", nullable: false),
                    active_count = table.Column<int>(type: "integer", nullable: false),
                    good_deal_count = table.Column<int>(type: "integer", nullable: false),
                    check_first_count = table.Column<int>(type: "integer", nullable: false),
                    lowest_price_gel = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    last_seen = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_products", x => x.id);
                    table.ForeignKey(
                        name: "fk_products_category_nodes_category_code",
                        column: x => x.category_code,
                        principalTable: "category_nodes",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "source_categories",
                columns: table => new
                {
                    source_code = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    parent_external_id = table.Column<string>(type: "text", nullable: true),
                    category_code = table.Column<string>(type: "text", nullable: false),
                    readable = table.Column<bool>(type: "boolean", nullable: false),
                    next_page = table.Column<int>(type: "integer", nullable: false),
                    total_pages = table.Column<int>(type: "integer", nullable: true),
                    total_count = table.Column<int>(type: "integer", nullable: true),
                    newest_read_on = table.Column<DateOnly>(type: "date", nullable: true),
                    pass_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_full_pass_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_source_categories", x => new { x.source_code, x.external_id });
                    table.ForeignKey(
                        name: "fk_source_categories_category_nodes_category_code",
                        column: x => x.category_code,
                        principalTable: "category_nodes",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "checklist_ticks",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    listing_id = table.Column<long>(type: "bigint", nullable: true),
                    deal_check_id = table.Column<int>(type: "integer", nullable: true),
                    code = table.Column<string>(type: "text", nullable: false),
                    result = table.Column<string>(type: "text", nullable: false),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_checklist_ticks", x => x.id);
                    table.CheckConstraint("ck_checklist_ticks_owner", "(listing_id is null) <> (deal_check_id is null)");
                    table.ForeignKey(
                        name: "fk_checklist_ticks_deal_checks_deal_check_id",
                        column: x => x.deal_check_id,
                        principalTable: "deal_checks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_checklist_ticks_listings_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "live_check_listings",
                columns: table => new
                {
                    live_check_id = table.Column<int>(type: "integer", nullable: false),
                    source_code = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    listing_id = table.Column<long>(type: "bigint", nullable: true),
                    data = table.Column<string>(type: "jsonb", nullable: true),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_live_check_listings", x => new { x.live_check_id, x.source_code, x.external_id });
                    table.ForeignKey(
                        name: "fk_live_check_listings_listings_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_live_check_listings_live_checks_live_check_id",
                        column: x => x.live_check_id,
                        principalTable: "live_checks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_groups_category_family_key",
                table: "product_groups",
                columns: new[] { "category", "family_key" });

            migrationBuilder.CreateIndex(
                name: "ix_product_groups_product_id",
                table: "product_groups",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_listings_category_code_status_last_seen",
                table: "listings",
                columns: new[] { "category_code", "status", "last_seen" });

            migrationBuilder.CreateIndex(
                name: "ix_listing_valuations_verdict_score",
                table: "listing_valuations",
                columns: new[] { "verdict", "score" });

            migrationBuilder.CreateIndex(
                name: "ix_listing_snapshots_seen_at",
                table: "listing_snapshots",
                column: "seen_at")
                .Annotation("Npgsql:IndexMethod", "brin");

            migrationBuilder.CreateIndex(
                name: "ix_focus_targets_category_code",
                table: "focus_targets",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_advice_history_listing_id_at",
                table: "advice_history",
                columns: new[] { "listing_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_category_nodes_parent_code",
                table: "category_nodes",
                column: "parent_code");

            migrationBuilder.CreateIndex(
                name: "ix_checklist_ticks_deal_check_id_code",
                table: "checklist_ticks",
                columns: new[] { "deal_check_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_checklist_ticks_listing_id_code",
                table: "checklist_ticks",
                columns: new[] { "listing_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_deal_checks_category_code",
                table: "deal_checks",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_external_facts_source_code_key_fetched_at",
                table: "external_facts",
                columns: new[] { "source_code", "key", "fetched_at" });

            migrationBuilder.CreateIndex(
                name: "ix_listing_versions_listing_id_seen_at",
                table: "listing_versions",
                columns: new[] { "listing_id", "seen_at" });

            migrationBuilder.CreateIndex(
                name: "ix_live_check_listings_listing_id",
                table: "live_check_listings",
                column: "listing_id");

            migrationBuilder.CreateIndex(
                name: "ix_live_checks_category_code",
                table: "live_checks",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_live_checks_focus_target_id",
                table: "live_checks",
                column: "focus_target_id");

            migrationBuilder.CreateIndex(
                name: "ix_own_prices_category_code",
                table: "own_prices",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_products_category_code",
                table: "products",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_products_category_key",
                table: "products",
                columns: new[] { "category", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_source_categories_category_code",
                table: "source_categories",
                column: "category_code");

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_listings_listing_id",
                table: "alerts",
                column: "listing_id",
                principalTable: "listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_deals_focus_targets_focus_target_id",
                table: "deals",
                column: "focus_target_id",
                principalTable: "focus_targets",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_deals_listings_listing_id",
                table: "deals",
                column: "listing_id",
                principalTable: "listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_deals_rules_rule_id",
                table: "deals",
                column: "rule_id",
                principalTable: "rules",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_focus_targets_category_nodes_category_code",
                table: "focus_targets",
                column: "category_code",
                principalTable: "category_nodes",
                principalColumn: "code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_listing_snapshots_listings_listing_id",
                table: "listing_snapshots",
                column: "listing_id",
                principalTable: "listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_listings_category_nodes_category_code",
                table: "listings",
                column: "category_code",
                principalTable: "category_nodes",
                principalColumn: "code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_product_groups_products_product_id",
                table: "product_groups",
                column: "product_id",
                principalTable: "products",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql(Indexes);
            migrationBuilder.Sql(Existing);
            migrationBuilder.Sql(AnalyticsViews.Create);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AnalyticsViews.Drop);
            migrationBuilder.Sql("drop index ix_listings_active_make_model, ix_listings_active_brand_model, ix_listings_active_place, ix_listings_first_seen;");

            migrationBuilder.DropForeignKey(
                name: "fk_alerts_listings_listing_id",
                table: "alerts");

            migrationBuilder.DropForeignKey(
                name: "fk_deals_focus_targets_focus_target_id",
                table: "deals");

            migrationBuilder.DropForeignKey(
                name: "fk_deals_listings_listing_id",
                table: "deals");

            migrationBuilder.DropForeignKey(
                name: "fk_deals_rules_rule_id",
                table: "deals");

            migrationBuilder.DropForeignKey(
                name: "fk_focus_targets_category_nodes_category_code",
                table: "focus_targets");

            migrationBuilder.DropForeignKey(
                name: "fk_listing_snapshots_listings_listing_id",
                table: "listing_snapshots");

            migrationBuilder.DropForeignKey(
                name: "fk_listings_category_nodes_category_code",
                table: "listings");

            migrationBuilder.DropForeignKey(
                name: "fk_product_groups_products_product_id",
                table: "product_groups");

            migrationBuilder.DropTable(
                name: "advice_history");

            migrationBuilder.DropTable(
                name: "checklist_ticks");

            migrationBuilder.DropTable(
                name: "external_facts");

            migrationBuilder.DropTable(
                name: "listing_versions");

            migrationBuilder.DropTable(
                name: "live_check_listings");

            migrationBuilder.DropTable(
                name: "own_prices");

            migrationBuilder.DropTable(
                name: "products");

            migrationBuilder.DropTable(
                name: "source_categories");

            migrationBuilder.DropTable(
                name: "source_usage");

            migrationBuilder.DropTable(
                name: "deal_checks");

            migrationBuilder.DropTable(
                name: "live_checks");

            migrationBuilder.DropTable(
                name: "category_nodes");

            migrationBuilder.DropIndex(
                name: "ix_product_groups_category_family_key",
                table: "product_groups");

            migrationBuilder.DropIndex(
                name: "ix_product_groups_product_id",
                table: "product_groups");

            migrationBuilder.DropIndex(
                name: "ix_listings_category_code_status_last_seen",
                table: "listings");

            migrationBuilder.DropIndex(
                name: "ix_listing_valuations_verdict_score",
                table: "listing_valuations");

            migrationBuilder.DropIndex(
                name: "ix_listing_snapshots_seen_at",
                table: "listing_snapshots");

            migrationBuilder.DropIndex(
                name: "ix_focus_targets_category_code",
                table: "focus_targets");

            migrationBuilder.DropColumn(
                name: "blocked_kind",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "daily_page_limit",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "retry_after",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "rules");

            migrationBuilder.DropColumn(
                name: "is_default",
                table: "rules");

            migrationBuilder.DropColumn(
                name: "alike_by_title",
                table: "product_groups");

            migrationBuilder.DropColumn(
                name: "product_id",
                table: "product_groups");

            migrationBuilder.DropColumn(
                name: "median_per_m2usd",
                table: "market_prices");

            migrationBuilder.DropColumn(
                name: "p25per_m2gel",
                table: "market_prices");

            migrationBuilder.DropColumn(
                name: "p75per_m2gel",
                table: "market_prices");

            migrationBuilder.DropColumn(
                name: "category_code",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "search_text",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "market_high_gel",
                table: "listing_valuations");

            migrationBuilder.DropColumn(
                name: "market_low_gel",
                table: "listing_valuations");

            migrationBuilder.DropColumn(
                name: "not_enough_reason",
                table: "listing_valuations");

            migrationBuilder.DropColumn(
                name: "room_gel",
                table: "listing_valuations");

            migrationBuilder.DropColumn(
                name: "site_order_date",
                table: "listing_snapshots");

            migrationBuilder.DropColumn(
                name: "category_code",
                table: "focus_targets");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "focus_targets");

            migrationBuilder.DropColumn(
                name: "last_evaluated_at",
                table: "focus_targets");

            migrationBuilder.DropColumn(
                name: "category_code",
                table: "collection_runs");

            migrationBuilder.DropColumn(
                name: "code",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "reasons",
                table: "alerts");

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_listings_listing_id",
                table: "alerts",
                column: "listing_id",
                principalTable: "listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_deals_focus_targets_focus_target_id",
                table: "deals",
                column: "focus_target_id",
                principalTable: "focus_targets",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_deals_listings_listing_id",
                table: "deals",
                column: "listing_id",
                principalTable: "listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_deals_rules_rule_id",
                table: "deals",
                column: "rule_id",
                principalTable: "rules",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_listing_snapshots_listings_listing_id",
                table: "listing_snapshots",
                column: "listing_id",
                principalTable: "listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
