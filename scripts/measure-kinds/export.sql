-- Read only. One JSON line per stored shop item with what ShopSorter gives ShopKinds: psql -X -A -t -f export.sql -o items.jsonl
select json_build_object('id', i.id, 'r', i.read_on, 's', i.site_kind, 't', i.title, 'l', l.kind_code, 'c', k.kind_code, 'k', i.kind_code,
    'p', case when i.asked_in is null and i.price_for = 'Piece' and not coalesce(i.price_from, false) and i.price > 0 then i.price end)
from shop_items i
left join shop_lists l on l.source_code = i.read_on and l.key = i.list_key
left join site_kinds k on k.source_code = i.read_on and k.site_kind = i.site_kind
where i.read_on not in ('typed', 'saved');
