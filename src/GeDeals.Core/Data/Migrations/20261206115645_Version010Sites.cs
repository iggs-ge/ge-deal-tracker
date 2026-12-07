using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version010Sites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "no_robots_answer",
                table: "sources",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "closed_on",
                table: "shop_lists",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "moved_at",
                table: "shop_lists",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "moved_to",
                table: "shop_lists",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "no_robots_answer",
                table: "sources");

            migrationBuilder.DropColumn(
                name: "closed_on",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "moved_at",
                table: "shop_lists");

            migrationBuilder.DropColumn(
                name: "moved_to",
                table: "shop_lists");
        }
    }
}
