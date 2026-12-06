using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class SavedPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "market_seen_at",
                table: "listings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "saved_at",
                table: "listings",
                type: "timestamp with time zone",
                nullable: true);

            // Until now only the app read lists, and none of them was chosen by price.
            migrationBuilder.Sql("update listings set market_seen_at = last_seen;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "market_seen_at",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "saved_at",
                table: "listings");
        }
    }
}
