namespace GeDeals.Core.Data;

/// <summary>
/// The stable interface for analytics (docs/TECHNICAL.md, section 3.3): tables may change, these names and columns stay. A change is a
/// new migration that drops and creates the views. Days are Tbilisi days. Columns are only added, at the end.
/// </summary>
public static class AnalyticsViews
{
    public const string Schema = "analytics";

    /// <summary>View names, also the names of the CSV exports, and the column that a period filters.</summary>
    public static readonly IReadOnlyDictionary<string, string> DayColumns = new Dictionary<string, string>
    {
        ["price_history"] = "day",
        ["daily_market_prices"] = "day",
        ["listing_lifetimes"] = "first_seen_day",
        ["listing_changes"] = "day",
        ["advice_history"] = "day",
    };

    public const string Drop = "drop schema if exists analytics cascade;";

    public const string Create = """
        create schema analytics;

        create view analytics.price_history as
        select s.id as snapshot_id, s.listing_id, l.source_code, l.external_id, l.category, l.category_code, l.group_id, l.city, l.area_m2,
               s.seen_at, (s.seen_at at time zone interval '4 hours')::date as day, s.reason, s.status,
               s.price, s.currency, s.price_gel, s.price_usd,
               case when l.category = 'real_estate' and l.area_m2 > 0 then round(s.price_gel / l.area_m2, 2) end as price_per_m2_gel,
               s.views, s.promoted, s.site_order_date
        from listing_snapshots s join listings l on l.id = s.listing_id;

        create view analytics.daily_market_prices as
        select m.day, m.group_id, g.name as group_name, g.category, p.category_code, g.product_id, p.name as product_name, g.city,
               m.basis, m.comparables, m.confidence, g.alike_by_title,
               m.p25gel as p25_gel, m.median_gel, m.p75gel as p75_gel, m.median_usd,
               m.p25per_m2gel as p25_per_m2_gel, m.median_per_m2gel as median_per_m2_gel, m.p75per_m2gel as p75_per_m2_gel,
               m.median_per_m2usd as median_per_m2_usd,
               m.active_count, m.removed_count, m.days_on_market, m.trend_pct
        from market_prices m join product_groups g on g.id = m.group_id left join products p on p.id = g.product_id;

        create view analytics.listing_lifetimes as
        select l.id as listing_id, l.source_code, l.external_id, l.category, l.category_code, l.group_id, l.city, l.seller_type, l.deal_type,
               l.status, l.first_seen, (l.first_seen at time zone interval '4 hours')::date as first_seen_day, l.last_seen, l.removed_at,
               l.site_posted_date,
               round((extract(epoch from coalesce(l.removed_at, l.last_seen) - coalesce(l.site_posted_date, l.first_seen)) / 86400)::numeric, 1)
                   as days_on_site,
               h.first_price_gel, l.price_gel as last_price_gel, h.lowest_price_gel, h.highest_price_gel,
               round(100 * (l.price_gel / nullif(h.first_price_gel, 0) - 1), 2) as price_change_pct,
               h.price_changes, h.price_drops, h.snapshots
        from listings l
        left join lateral (
            select (array_agg(s.price_gel order by s.seen_at, s.id) filter (where s.price_gel is not null))[1] as first_price_gel,
                   min(s.price_gel) as lowest_price_gel, max(s.price_gel) as highest_price_gel,
                   count(*) filter (where s.price <> s.before and s.currency = s.before_currency) as price_changes,
                   count(*) filter (where s.price <= 0.99 * s.before and s.currency = s.before_currency) as price_drops,
                   count(*) as snapshots
            from (select x.*, lag(x.price) over w as before, lag(x.currency) over w as before_currency
                  from listing_snapshots x where x.listing_id = l.id window w as (order by x.seen_at, x.id)) s
        ) h on true;

        create view analytics.listing_changes as
        select v.id as version_id, v.listing_id, l.source_code, l.external_id, v.seen_at, (v.seen_at at time zone interval '4 hours')::date as day,
               v.title, v.category, v.category_code, v.deal_type, v.seller_type, v.city, v.area_m2, v.attributes
        from listing_versions v join listings l on l.id = v.listing_id;

        create view analytics.advice_history as
        select a.id as advice_id, a.listing_id, l.source_code, l.external_id, l.category, l.category_code, l.group_id,
               a.at, (a.at at time zone interval '4 hours')::date as day, a.rule_version, a.verdict, a.confidence, a.comparables,
               a.price_gel, a.market_price_gel, a.below_market_pct, a.max_buy_gel, a.net_profit_gel
        from advice_history a join listings l on l.id = a.listing_id;
        """;
}
