using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version010Right : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "repaired_010",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "repaired_010",
                table: "settings");
        }
    }
}
