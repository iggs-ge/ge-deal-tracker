using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeDeals.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class GoodsAndServices : Migration
    {
        private const string NotALetter = "[^ა-ჰa-zа-яё]";

        /// <summary>Titles of gancxadebebi.ge that are no offers of a thing, with the words of TitleValues.DealOf. Nothing is removed: a new version of the listing says it.</summary>
        private const string Correct = $"""
            with found as (
                select id, case
                    when t ~ '(^|{NotALetter})(იყიდება|ვყიდი|უფასო|უფასოდ|продаю|продам|продается|продаётся|бесплатно|бесплатная)($|{NotALetter})' then 'Sale'
                    when t ~ '(^|{NotALetter})(ქირავდება|გაქირავდება|გაქირავება|ვაქირავებ|сдается|сдаётся|сдаю|аренда|прокат|for rent)($|{NotALetter})' then 'Rent'
                    when t ~ '(^|{NotALetter})(შეკეთება|რემონტი|მონტაჟი|ჩაბარება|მომსახურება|დამზადება|გადაზიდვა|გაწმენდა|დასუფთავება|ремонт|установка|монтаж)($|{NotALetter})' then 'Unknown'
                    else 'Sale' end as deal_type
                from (select id, regexp_replace(translate(lower(title), 'АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ', 'абвгдеёжзийклмнопрстуфхцчшщъыьэюя'), '([+] ?|под )(მონტაჟი|დამზადება|რემონტი|ремонт|установка|монтаж)', '', 'g') as t
                      from listings where source_code = 'gancxadebebi' and deal_type = 'Sale') titles),
            corrected as (
                update listings l set deal_type = f.deal_type from found f where f.id = l.id and f.deal_type <> 'Sale'
                returning l.id, l.title, l.category, l.category_code, l.deal_type, l.seller_type, l.city, l.area_m2, l.attributes)
            insert into listing_versions (listing_id, seen_at, title, category, category_code, deal_type, seller_type, city, area_m2, attributes)
            select id, now(), title, category, category_code, deal_type, seller_type, city, area_m2, attributes from corrected order by id;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Correct);
            // The advice of rule version 2 is in advice_history. Without these rows the app calculates with version 3 before it opens.
            migrationBuilder.Sql("delete from listing_valuations;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
