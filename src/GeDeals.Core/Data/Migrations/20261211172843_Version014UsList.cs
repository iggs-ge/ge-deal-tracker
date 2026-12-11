using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <summary>The list of US shops (docs/PLAN_0.14.md, section 6): only adds. us_shops.dns_check and check_tries, us_hours.checks, an index for the order of the check.</summary>
    public partial class Version014UsList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "check_tries",
                table: "us_shops",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "dns_check",
                table: "us_shops",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "checks",
                table: "us_hours",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "ix_us_shops_state_rank",
                table: "us_shops",
                columns: new[] { "state", "rank" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_us_shops_state_rank",
                table: "us_shops");

            migrationBuilder.DropColumn(
                name: "check_tries",
                table: "us_shops");

            migrationBuilder.DropColumn(
                name: "dns_check",
                table: "us_shops");

            migrationBuilder.DropColumn(
                name: "checks",
                table: "us_hours");
        }
    }
}
