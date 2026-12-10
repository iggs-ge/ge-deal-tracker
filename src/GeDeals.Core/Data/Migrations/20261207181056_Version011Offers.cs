using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version011Offers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "abroad_offers",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    source_code = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    market = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    condition = table.Column<string>(type: "text", nullable: false),
                    price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "text", nullable: false),
                    shipping = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    delivery_from = table.Column<DateOnly>(type: "date", nullable: true),
                    delivery_to = table.Column<DateOnly>(type: "date", nullable: true),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    url = table.Column<string>(type: "text", nullable: false),
                    site_kind = table.Column<string>(type: "text", nullable: true),
                    kind_code = table.Column<string>(type: "text", nullable: true),
                    device_key = table.Column<string>(type: "text", nullable: true),
                    gtin13 = table.Column<string>(type: "text", nullable: true),
                    maker_key = table.Column<string>(type: "text", nullable: true),
                    us_key = table.Column<string>(type: "text", nullable: false),
                    weight_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    box_cm = table.Column<int[]>(type: "integer[]", nullable: true),
                    search_id = table.Column<int>(type: "integer", nullable: true),
                    source_rank = table.Column<int>(type: "integer", nullable: true),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    show_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    delete_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_abroad_offers", x => x.id);
                    table.ForeignKey(
                        name: "fk_abroad_offers_abroad_searches_search_id",
                        column: x => x.search_id,
                        principalTable: "abroad_searches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_abroad_offers_sources_source_code",
                        column: x => x.source_code,
                        principalTable: "sources",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_abroad_offers_delete_at",
                table: "abroad_offers",
                column: "delete_at");

            migrationBuilder.CreateIndex(
                name: "ix_abroad_offers_device_key",
                table: "abroad_offers",
                column: "device_key");

            migrationBuilder.CreateIndex(
                name: "ix_abroad_offers_gtin13",
                table: "abroad_offers",
                column: "gtin13");

            migrationBuilder.CreateIndex(
                name: "ix_abroad_offers_maker_key",
                table: "abroad_offers",
                column: "maker_key");

            migrationBuilder.CreateIndex(
                name: "ix_abroad_offers_search_id",
                table: "abroad_offers",
                column: "search_id");

            migrationBuilder.CreateIndex(
                name: "ix_abroad_offers_source_code_external_id_search_id",
                table: "abroad_offers",
                columns: new[] { "source_code", "external_id", "search_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "abroad_offers");
        }
    }
}
