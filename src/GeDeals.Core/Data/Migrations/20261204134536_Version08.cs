using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version08 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "any_fall",
                table: "shop_targets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<short>(
                name: "look_again_days",
                table: "shop_targets",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "remind_month",
                table: "shop_targets",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "start_price",
                table: "shop_targets",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "proof_began_at",
                table: "shop_lists",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "round_began_at",
                table: "shop_lists",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "whole_began_at",
                table: "shop_lists",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "checked_price",
                table: "shop_items",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "gone_on",
                table: "shop_items",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "left_out",
                table: "shop_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "shop_ref",
                table: "shop_items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "site_kind",
                table: "shop_items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "shops_repaired",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "evidence",
                table: "flips",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "hoped_price_gel",
                table: "flips",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "pieces",
                table: "flips",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "planned",
                table: "flips",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "sales",
                table: "flips",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'");

            migrationBuilder.AddColumn<DateOnly>(
                name: "sell_by",
                table: "flips",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "selling_fee_pct",
                table: "flips",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<long>(
                name: "shop_product_id",
                table: "flips",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_shop_targets_look_again_days",
                table: "shop_targets",
                sql: "look_again_days in (3, 7, 14)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_shop_targets_remind_month",
                table: "shop_targets",
                sql: "remind_month between 1 and 12");

            migrationBuilder.CreateIndex(
                name: "ix_shop_items_shop_ref",
                table: "shop_items",
                column: "shop_ref");

            migrationBuilder.CreateIndex(
                name: "ix_flips_shop_product_id",
                table: "flips",
                column: "shop_product_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_flips_pieces",
                table: "flips",
                sql: "pieces >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_flips_selling_fee_pct",
                table: "flips",
                sql: "selling_fee_pct between 0 and 50");

            migrationBuilder.AddForeignKey(
                name: "fk_flips_shop_products_shop_product_id",
                table: "flips",
                column: "shop_product_id",
                principalTable: "shop_products",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_flips_shop_products_shop_product_id",
                table: "flips");

            migrationBuilder.DropCheckConstraint(
                name: "ck_shop_targets_look_again_days",
                table: "shop_targets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_shop_targets_remind_month",
                table: "shop_targets");

            migrationBuilder.DropIndex(
                name: "ix_shop_items_shop_ref",
                table: "shop_items");

            migrationBuilder.DropIndex(
                name: "ix_flips_shop_product_id",
                table: "flips");

            migrationBuilder.DropCheckConstraint(
                name: "ck_flips_pieces",
                table: "flips");

            migrationBuilder.DropCheckConstraint(
                name: "ck_flips_selling_fee_pct",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "any_fall",
                table: "shop_targets");

            migrationBuilder.DropColumn(
                name: "look_again_days",
                table: "shop_targets");

            migrationBuilder.DropColumn(
                name: "remind_month",
                table: "shop_targets");

            migrationBuilder.DropColumn(
                name: "start_price",
                table: "shop_targets");

            migrationBuilder.DropColumn(
                name: "proof_began_at",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "round_began_at",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "whole_began_at",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "checked_price",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "gone_on",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "left_out",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "shop_ref",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "site_kind",
                table: "shop_items");

            migrationBuilder.DropColumn(
                name: "shops_repaired",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "evidence",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "hoped_price_gel",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "pieces",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "planned",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "sales",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "sell_by",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "selling_fee_pct",
                table: "flips");

            migrationBuilder.DropColumn(
                name: "shop_product_id",
                table: "flips");
        }
    }
}
