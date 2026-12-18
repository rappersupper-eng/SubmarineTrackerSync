begin;
alter table stracker_private.teams add column chest jsonb not null default '{}';

create function public.stracker_chest(secret text,credential text,action text,fc text,rev integer,boats jsonb)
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
begin
 snapshot:=public.stracker_v2(secret,credential,'read','',0,null);
 if snapshot#>>'{Access,Secured}' is distinct from 'true' then raise exception 'activate roles first'; end if;
 member:=snapshot#>>'{Access,Me}';
 select coalesce(jsonb_object_agg(key,value),'{}') into stock
   from jsonb_each((select chest from stracker_private.teams where digest=k)) where (snapshot->'Fleet') ? key;
 if action in ('limits','capture') then
   if fc is null or not (snapshot->'Fleet' ? fc) then raise exception 'access denied'; end if;
   if action='limits' and member is distinct from snapshot#>>'{Access,Leader}' and not (snapshot#>'{Access,Officers}' ? member)
     then raise exception 'access denied'; end if;
   entry:=coalesce(stock->fc,'{}');
   if rev is distinct from coalesce((entry->>'Revision')::int,0) then result:='conflict';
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
       updated:=coalesce(entry->'Pages','{}');
       for page in select * from jsonb_each(pages) loop
         if page.key !~ '^[1-5]$' or jsonb_typeof(page.value)<>'object' then raise exception 'invalid page'; end if;
         for line in select * from jsonb_each(page.value) loop
           if line.key !~ '^(2250[0-7]|10155|10373)(:HQ)?$' or jsonb_typeof(line.value)<>'number'
             or line.value::text !~ '^[1-9][0-9]{0,4}$' or line.value::text::int>49950 then raise exception 'invalid item'; end if;
         end loop;
         if (select sum(ceil(value::text::numeric/999)) from jsonb_each(page.value))>50 then raise exception 'capacity'; end if;
         updated:=updated||jsonb_build_object(page.key,jsonb_build_object('Items',page.value,'At',captured,'Member',member,'Revision',rev+1));
       end loop;
       entry:=entry||jsonb_build_object('At',captured,'Pages',updated,'Complete',pages ?& array['1','2','3','4','5']);
     end if;
   end if;
   if result='ok' then
     entry:=entry||jsonb_build_object('Revision',rev+1);
     update stracker_private.teams set chest=jsonb_set(chest,array[fc],entry) where digest=k;
     stock:=stock||jsonb_build_object(fc,entry);
   end if;
 elsif action is distinct from 'inventory' then raise exception 'invalid action'; end if;
 return snapshot||jsonb_build_object('Stock',stock,'Status',result);
end $$;
revoke all on function public.stracker_chest(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_chest(text,text,text,text,integer,jsonb) to anon;
commit;
