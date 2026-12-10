using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version011Markets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "key_error",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "key_worked_at",
                table: "sources",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "market",
                table: "sources",
                type: "text",
                nullable: false,
                defaultValue: "GE");

            migrationBuilder.CreateTable(
                name: "abroad_searches",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    market = table.Column<string>(type: "text", nullable: false),
                    source_code = table.Column<string>(type: "text", nullable: true),
                    product_id = table.Column<long>(type: "bigint", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    brand = table.Column<string>(type: "text", nullable: true),
                    words = table.Column<string>(type: "text", nullable: true),
                    conditions = table.Column<string[]>(type: "text[]", nullable: false),
                    max_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    made_by = table.Column<string>(type: "text", nullable: false),
                    weight_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    box_cm = table.Column<int[]>(type: "integer[]", nullable: true),
                    paused = table.Column<bool>(type: "boolean", nullable: false),
                    read_at = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_abroad_searches", x => x.id);
                    table.ForeignKey(
                        name: "fk_abroad_searches_shop_products_product_id",
                        column: x => x.product_id,
                        principalTable: "shop_products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_abroad_searches_sources_source_code",
                        column: x => x.source_code,
                        principalTable: "sources",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_abroad_searches_product_id",
                table: "abroad_searches",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_abroad_searches_source_code",
                table: "abroad_searches",
                column: "source_code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "abroad_searches");

            migrationBuilder.DropColumn(
                name: "key_error",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "key_worked_at",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "market",
                table: "sources");
        }
    }
}
