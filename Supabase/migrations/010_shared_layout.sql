begin;
-- Team layout is separate from individual transfer consent and retained inventory.
create or replace function stracker_private.layout_pages(cfg jsonb,n int)
returns jsonb language plpgsql immutable set search_path='' as $$
declare
 a int; b int; extra int; tab int; id int; rows_on boolean; pages int[]:='{}';
begin
 if n not in (1,3,4,5) or jsonb_typeof(cfg) is distinct from 'object' or
    not (cfg ?& array['UseRows','FirstBox','SecondBox','Overflow','Tabs','Boundaries','LastRow','RowOrder']) or
    cfg-array['UseRows','FirstBox','SecondBox','Overflow','Tabs','Boundaries','LastRow','RowOrder'] <> '{}' or
    jsonb_typeof(cfg->'UseRows') is distinct from 'boolean' or
    (cfg->'FirstBox')::text !~ '^[1-5]$' or (cfg->'SecondBox')::text !~ '^[0-5]$' or
    (cfg->'Overflow')::text !~ '^[0-5]$' or (cfg->'LastRow')::text !~ '^([4-9]|10)$' or
    jsonb_typeof(cfg->'Tabs') is distinct from 'object' or
    jsonb_typeof(cfg->'Boundaries') is distinct from 'array' or jsonb_typeof(cfg->'RowOrder') is distinct from 'array'
 then raise exception 'invalid layout'; end if;
 if jsonb_array_length(cfg->'Boundaries')<>3 or jsonb_array_length(cfg->'RowOrder')<>4 or
    not (cfg->'RowOrder' @> '[22500,22501,22502,22503]'::jsonb) or
    exists(select from jsonb_array_elements(cfg->'RowOrder') i where i::text !~ '^2250[0-3]$') or
    exists(select from jsonb_array_elements(cfg->'Boundaries') i where i::text !~ '^[1-9]$') or
    exists(select from jsonb_each(cfg->'Tabs') i where i.key !~ '^2250[0-7]$' or i.value::text !~ '^(-1|[0-5])$')
 then raise exception 'invalid layout'; end if;
 if not ((cfg#>>'{Boundaries,0}')::int < (cfg#>>'{Boundaries,1}')::int and
         (cfg#>>'{Boundaries,1}')::int < (cfg#>>'{Boundaries,2}')::int and
         (cfg#>>'{Boundaries,2}')::int < (cfg->>'LastRow')::int)
 then raise exception 'invalid layout'; end if;
 a:=(cfg->>'FirstBox')::int; b:=(cfg->>'SecondBox')::int;
 extra:=(cfg->>'Overflow')::int; rows_on:=(cfg->>'UseRows')::boolean;
 if rows_on and (greatest(a,b,extra)>n or a=b or (extra>0 and extra in (a,b))) then return '[]'; end if;
 for id in 22500..22507 loop
   tab:=coalesce((cfg->'Tabs'->>id::text)::int,0);
   if tab=-1 then continue; end if;
   if tab>n or (rows_on and tab>0 and tab not in (a,b)) then return '[]'; end if;
   if tab=0 and rows_on then
     tab:=case when id>=22504 and b>0 then b else a end;
     if extra>0 then pages:=array_append(pages,extra); end if;
   end if;
   pages:=array_append(pages,tab);
 end loop;
 return (select coalesce(jsonb_agg(i order by i),'[]'::jsonb) from generate_series(1,n) i
         where 0=any(pages) or i=any(pages));
end $$;
revoke all on function stracker_private.layout_pages(jsonb,int) from public,anon,authenticated;

create or replace function public.stracker_chest(secret text,credential text,action text,fc text,rev integer,boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 snapshot jsonb;
 k bytea:=sha256(convert_to(secret,'UTF8'));
 member text;
 stock jsonb;
 entry jsonb;
 page record;
 line record;
 at_sec bigint:=floor(extract(epoch from clock_timestamp()));
 captured bigint;
 result text:='ok';
 pages jsonb;
 updated jsonb;
 manager boolean;
 capacity int;
 detected int;
begin
 snapshot:=public.stracker_v2(secret,credential,'read','',0,null);
 if snapshot#>>'{Access,Secured}' is distinct from 'true' then raise exception 'activate roles first'; end if;
 member:=snapshot#>>'{Access,Me}';
 select coalesce(jsonb_object_agg(key,value),'{}') into stock
   from jsonb_each((select chest from stracker_private.teams where digest=k)) where (snapshot->'Fleet') ? key;
 if action='capture' then
   -- Pre-0.6 readers cannot distinguish an unloaded tab from an empty tab.
   result:='upgrade';
 elsif action in ('limits','capture_checked','capacity','layout') then
   if fc is null or not (snapshot->'Fleet' ? fc) then raise exception 'access denied'; end if;
   manager:=coalesce(member=snapshot#>>'{Access,Leader}' or (snapshot#>'{Access,Officers}' ? member),false);
   if action in ('limits','capacity','layout') and not manager
     then raise exception 'access denied'; end if;
   entry:=coalesce(stock->fc,'{}');
   if rev is distinct from coalesce((entry->>'Revision')::int,0) then result:='conflict';
   elsif action='layout' then
     if boats is null or stracker_private.layout_pages(boats,coalesce((entry->>'PageCount')::int,5))='[]' then
       raise exception 'invalid layout';
     end if;
     entry:=entry||jsonb_build_object('TeamLayout',boats,'LayoutVersion',rev+1);
   elsif action='capacity' then
     if jsonb_typeof(boats->'Count') is distinct from 'number' or (boats->>'Count') !~ '^[01345]$'
       then raise exception 'invalid capacity'; end if;
     capacity:=(boats->>'Count')::int;
     entry:=entry||jsonb_build_object('ManualPages',capacity,
       'PageCount',coalesce(nullif(capacity,0),(entry->>'DetectedPages')::int,5));
   elsif action='limits' then
     if jsonb_typeof(boats) is distinct from 'object' or not (boats ?& array['10155','10373']) or
        boats-'10155'-'10373'<>'{}' or exists(select from jsonb_each(boats) v where jsonb_typeof(v.value)<>'number' or v.value::text !~ '^[0-9]{1,6}$')
       then raise exception 'invalid limits'; end if;
     entry:=entry||jsonb_build_object('Limits',boats);
   else
     captured:=(boats->>'At')::bigint;
     pages:=boats->'Pages';
     if captured is null or captured not between at_sec-30 and at_sec+5 or
        captured<=coalesce((entry->>'At')::bigint,0) then result:='stale';
     elsif jsonb_typeof(pages) is distinct from 'object' or pages='{}' or length(pages::text)>8192 then
       raise exception 'invalid capture';
     else
       if jsonb_typeof(boats->'Evidence') is distinct from 'object' then raise exception 'missing evidence'; end if;
       -- A positive FC rank is independent of the current member's chest access.
       -- Missing tabs never reduce capacity. Only managers can report a rank.
       if manager and (boats->>'Rank') ~ '^([1-9]|[12][0-9]|30)$' then
         detected:=case when (boats->>'Rank')::int>=15 then 5 when (boats->>'Rank')::int>=10 then 4
                        when (boats->>'Rank')::int>=3 then 3 else 1 end;
         if not exists(select from jsonb_object_keys(pages) i where i>detected::text)
            and detected>=coalesce((entry->>'DetectedPages')::int,0) then
           entry:=entry||jsonb_build_object('DetectedPages',detected,
             'PageCount',coalesce(nullif((entry->>'ManualPages')::int,0),detected));
         end if;
       end if;
       -- Keep one whole snapshot only. Never copy a previous LastFull into itself.
       if entry->>'Complete'='true' then
         entry:=entry||jsonb_build_object('LastFull',jsonb_build_object('Complete',true,'At',entry->'At','Pages',entry->'Pages'));
       end if;
       updated:=coalesce(entry->'Pages','{}');
       for page in select * from jsonb_each(pages) loop
         if page.key !~ '^[1-5]$' or jsonb_typeof(page.value)<>'object' then raise exception 'invalid page'; end if;
         if coalesce(boats#>>array['Evidence',page.key],'') not in ('manual','items')
            or (page.value='{}'::jsonb and boats#>>array['Evidence',page.key]<>'manual')
            then raise exception 'unconfirmed page'; end if;
         for line in select * from jsonb_each(page.value) loop
           if line.key !~ '^(2250[0-7]|10155|10373)(:HQ)?$' or jsonb_typeof(line.value)<>'number'
             or line.value::text !~ '^[1-9][0-9]{0,4}$' or line.value::text::int>49950 then raise exception 'invalid item'; end if;
         end loop;
         if (select sum(ceil(value::text::numeric/999)) from jsonb_each(page.value))>50 then raise exception 'capacity'; end if;
         updated:=updated||jsonb_build_object(page.key,jsonb_build_object('Items',page.value,'At',captured,'Member',member,'Revision',rev+1,'Evidence',boats#>>array['Evidence',page.key]));
       end loop;
       if pages ?& array['1','2','3','4','5'] then entry:=entry-'LastFull'; end if;
       entry:=entry||jsonb_build_object('At',captured,'Pages',updated,'Complete',pages ?& array['1','2','3','4','5']);
     end if;
   end if;
   if result='ok' then
     if entry ? 'TeamLayout' and (action='layout' or entry->'PageCount' is distinct from stock->fc->'PageCount') then
       entry:=entry||jsonb_build_object('TeamPages',stracker_private.layout_pages(entry->'TeamLayout',coalesce((entry->>'PageCount')::int,5)));
     end if;
     entry:=entry||jsonb_build_object('Revision',rev+1);
     update stracker_private.teams set chest=jsonb_set(chest,array[fc],entry) where digest=k;
     stock:=stock||jsonb_build_object(fc,entry);
   end if;
 elsif action is distinct from 'inventory' then raise exception 'invalid action'; end if;
 return snapshot||jsonb_build_object('Stock',stock,'Status',result,'CheckedPages',true);
end $$;
revoke all on function public.stracker_chest(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_chest(text,text,text,text,integer,jsonb) to anon;

create or replace function stracker_private.quote_pages(entry jsonb,policy jsonb,recipients jsonb,stamp bigint,scope jsonb)
returns jsonb language plpgsql immutable set search_path='' as $$
declare
 prices constant jsonb:='{"22500":8000,"22501":9000,"22502":10000,"22503":13000,"22504":27000,"22505":28500,"22506":30000,"22507":34500}';
 counts jsonb:='{}'; gross bigint:=0; fee bigint; net bigint; item record; qty bigint;
 who record; n int; shares jsonb:='{}'; details jsonb;
begin
 -- Legacy hints are honored only until the first team publication.
 if entry ? 'TeamLayout' then scope:=coalesce(entry->'TeamPages','[]'::jsonb); end if;
 if coalesce((entry->>'PageCount')::int,5)<5 then
   if scope is null then
     select jsonb_agg(i order by i) into scope from generate_series(1,(entry->>'PageCount')::int) i;
   elsif jsonb_typeof(scope)='array' then
     if exists(select from jsonb_array_elements_text(scope) i where i>entry->>'PageCount') then
       return jsonb_build_object('LootPages',scope,'Error','incomplete');
     end if;
   end if;
 end if;
 if scope is null then return stracker_private.quote(entry,policy,recipients,stamp); end if;
 entry:=stracker_private.sale_pages(entry,scope,stamp);
 if entry is null then return jsonb_build_object('LootPages',scope,'Error','incomplete'); end if;
 if exists(select from jsonb_each(entry->'Pages') p cross join lateral jsonb_object_keys(p.value->'Items') i(id)
     where i.id ~ '^2250[0-7]:HQ$') then return jsonb_build_object('LootPages',scope,'Error','quality'); end if;
 for item in select * from jsonb_each_text(prices) loop
   select coalesce(sum((p.value->'Items'->>item.key)::bigint),0) into qty from jsonb_each(entry->'Pages') p;
   counts:=counts||jsonb_build_object(item.key,qty);
   gross:=gross+qty*item.value::bigint;
 end loop;
 if gross=0 then return jsonb_build_object('LootPages',scope,'Error','empty'); end if;
 -- Integer division floors nonnegative costs. One percent equals 100 basis points.
 fee:=case policy->>'Mode' when 'percent' then gross*(policy->>'Value')::bigint/10000
      when 'fixed' then (policy->>'Value')::bigint else 0 end;
 if fee>gross then return jsonb_build_object('LootPages',scope,'Error','cost'); end if;
 select count(*) into n from jsonb_object_keys(recipients);
 if n=0 then return jsonb_build_object('LootPages',scope,'Error','members'); end if;
 net:=gross-fee;
 for who in select key,value,row_number() over(order by key collate "C") as pos from jsonb_each_text(recipients) loop
    shares:=shares||jsonb_build_object(who.key,jsonb_build_object('Name',who.value,
      'Amount',net/n+case when who.pos<=net%n then 1 else 0 end));
 end loop;
 details:=jsonb_build_object('LootPages',scope,'Revision',entry->'Revision','Captured',entry->'At','Policy',policy,
  'Prices',prices,'Counts',counts,'Gross',gross,'Cost',fee,'Net',net,'Shares',shares);
 return details||jsonb_build_object('Fingerprint',encode(sha256(convert_to(details::text,'UTF8')),'hex'));
end $$;
revoke all on function stracker_private.quote_pages(jsonb,jsonb,jsonb,bigint,jsonb) from public,anon,authenticated;

commit;
