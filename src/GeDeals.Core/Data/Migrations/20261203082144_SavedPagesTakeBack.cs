using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class SavedPagesTakeBack : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset?[]>(
                name: "market_seen_before",
                table: "listings",
                type: "timestamp with time zone[]",
                nullable: false,
                defaultValue: new DateTimeOffset?[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "market_seen_before",
                table: "listings");
        }
    }
}
