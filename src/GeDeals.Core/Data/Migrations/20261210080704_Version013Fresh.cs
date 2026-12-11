using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Version013Fresh : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "seen_7d",
                table: "source_days",
                type: "integer",
                nullable: true);

            // The rows of before can be told only where it is sure (docs/research/reading-check-2026-12-08.md): abroad the number is the offers that may be
            // shown, as before; a site whose first good was read at most 7 days before the row had all its goods seen in those 7 days. The others stay null
            // ("not counted that day"). Only the new column is written.
            migrationBuilder.Sql("""
                update source_days d set seen_7d = d.seen_2d
                where exists (select 1 from sources s where s.code = d.source_code and s.market <> 'GE');
                update source_days d set seen_7d = d.goods
                from (select read_on, min(first_seen_at) as first_seen_at from shop_items group by read_on) f
                where f.read_on = d.source_code and d.seen_7d is null and d.at - interval '7 days' <= f.first_seen_at;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "seen_7d",
                table: "source_days");
        }
    }
}
