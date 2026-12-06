using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version09 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "flip_id",
                table: "alerts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_alerts_flip_id",
                table: "alerts",
                column: "flip_id");

            migrationBuilder.AddForeignKey(
                name: "fk_alerts_flips_flip_id",
                table: "alerts",
                column: "flip_id",
                principalTable: "flips",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_alerts_flips_flip_id",
                table: "alerts");

            migrationBuilder.DropIndex(
                name: "ix_alerts_flip_id",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "flip_id",
                table: "alerts");
        }
    }
}
