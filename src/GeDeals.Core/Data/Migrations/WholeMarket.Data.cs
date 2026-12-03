namespace GeDeals.Core.Data.Migrations;

/// <summary>What the migration WholeMarket does besides tables and columns. It removes nothing that was collected or entered, only
/// results that are calculated again at the next start.</summary>
public partial class WholeMarket
{
    /// <summary>Search filters on jsonb, for the listings that are still offered.</summary>
    private const string Indexes = """
        create index ix_listings_active_make_model on listings (category, lower(attributes->>'make'), lower(attributes->>'model')) where status = 'Active';
        create index ix_listings_active_brand_model on listings (category, lower(attributes->>'brand'), lower(attributes->>'model')) where status = 'Active';
        create index ix_listings_active_place on listings (category, lower(city), lower(attributes->>'district')) where status = 'Active';
        create index ix_listings_first_seen on listings (first_seen desc);
        """;

    private const string Existing = """
        update sources set blocked_kind = case when blocked_reason like 'The page says%' then 'RateLimited' else 'Refused' end,
                           retry_after = case when blocked_reason like 'The page says%' then blocked_at + interval '1 day' end
        where blocked_at is not null;

        -- It limited the app on 2026-12-03 after a few dozen pages.
        update sources set daily_page_limit = 10, min_seconds_between_requests = greatest(min_seconds_between_requests, 60) where code = 'ssge';

        -- Only where the user has not chosen another number.
        update settings set data = jsonb_set(data, '{minComparables}', '12') where data->>'minComparables' = '8';
        update settings set data = jsonb_set(data, '{suspiciousBelowPct}', '30') where (data->>'suspiciousBelowPct')::numeric = 50;

        -- Found by the old rules, which called 85 of 239 flats good. They are kept, but the customer is not led to them.
        -- focus_targets.last_evaluated_at stays empty, so the first evaluation with the new rules is silent too.
        update deals set status = 'Dismissed';

        insert into listing_versions (listing_id, seen_at, title, category, deal_type, seller_type, city, area_m2, attributes)
        select id, first_seen, title, category, deal_type, seller_type, city, area_m2, attributes from listings order by id;

        insert into advice_history (listing_id, at, rule_version, verdict, confidence, comparables, price_gel, market_price_gel,
                                    below_market_pct, max_buy_gel, net_profit_gel)
        select v.listing_id, v.computed_at, 1, v.verdict, v.confidence, v.comparables, l.price_gel, v.market_price_gel,
               v.below_market_pct, v.max_buy_gel, v.net_profit_gel
        from listing_valuations v join listings l on l.id = v.listing_id order by v.listing_id;

        -- Kept in the history above. Here they would be shown as advice, with profits up to 748,694 GEL, until the first calculation
        -- with the new rules. "Not calculated yet" is true, and it tells the app to calculate before it opens.
        -- The old groups keep their daily prices for analytics. They mix things the new ones separate, so no listing points to them.
        delete from listing_valuations;
        update listings set group_id = null;

        insert into source_usage (source_code, day, kind, pages)
        select source_code, (started_at at time zone interval '4 hours')::date, kind, sum(pages_fetched)
        from collection_runs group by 1, 2, 3 having sum(pages_fetched) > 0;

        -- The same table as Catalog/SearchText.cs. Two-letter results first, the rest one by one.
        update listings set search_text = t.text
        from (
            select id, translate(
                replace(replace(replace(replace(replace(replace(replace(replace(replace(
                    lower(concat_ws(' ', title, city, attributes->>'district', attributes->>'make', attributes->>'brand', attributes->>'model',
                                    attributes->>'partType', attributes->>'subcategory')),
                    'ჟ', 'zh'), 'ღ', 'gh'), 'შ', 'sh'), 'ჩ', 'ch'), 'ც', 'ts'), 'ძ', 'dz'), 'წ', 'ts'), 'ჭ', 'ch'), 'ხ', 'kh'),
                'აბგდევზთიკლმნოპრსტუფქყჯჰ', 'abgdevztiklmnoprstupkqjh') as text
            from listings) t
        where t.id = listings.id;
        """;
}
