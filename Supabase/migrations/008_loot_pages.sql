begin;
-- Only registered managers can request a sale through the existing authenticated RPC.
-- Keep raw inventory, material limits and historical settlements unchanged.
create function stracker_private.sale_pages(entry jsonb,scope jsonb,stamp bigint)
returns jsonb language plpgsql immutable set search_path='' as $$
declare selected jsonb; oldest bigint;
begin
 if jsonb_typeof(scope) is distinct from 'array' or entry is null then return null; end if;
 if jsonb_array_length(scope) not between 1 and 5 or exists(
    select from jsonb_array_elements(scope) i where jsonb_typeof(i)<>'number' or i::text !~ '^[1-5]$')
    then return null; end if;
 select jsonb_object_agg(p.key,p.value),min((p.value->>'At')::bigint) into selected,oldest
 from jsonb_each(entry->'Pages') p where p.key in (select jsonb_array_elements_text(scope))
 and (p.value->>'At')::bigint between stamp-86400 and stamp+5
 and (p.value->>'Revision')::int between 1 and (entry->>'Revision')::int
 and coalesce(p.value->>'Member','')<>'' and jsonb_typeof(p.value->'Items')='object';
 if selected is null or (select count(*) from jsonb_object_keys(selected))<>jsonb_array_length(scope) then return null; end if;
 return jsonb_build_object('Pages',selected,'At',oldest,'Revision',entry->'Revision');
end $$;
revoke all on function stracker_private.sale_pages(jsonb,jsonb,bigint) from public,anon,authenticated;

create function stracker_private.quote_pages(entry jsonb,policy jsonb,recipients jsonb,stamp bigint,scope jsonb)
returns jsonb language plpgsql immutable set search_path='' as $$
declare
 prices constant jsonb:='{"22500":8000,"22501":9000,"22502":10000,"22503":13000,"22504":27000,"22505":28500,"22506":30000,"22507":34500}';
 counts jsonb:='{}'; gross bigint:=0; fee bigint; net bigint; item record; qty bigint;
 who record; n int; shares jsonb:='{}'; details jsonb;
begin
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

-- A partial withdrawal is valid only for a scoped document and a new joint
-- capture of every originally billed page. The current client settings cannot unlock it.
create or replace function stracker_private.record_withdrawal() returns trigger
language plpgsql security definer set search_path='' as $$
declare slot record; stamp bigint:=floor(extract(epoch from clock_timestamp()));
 scope jsonb; checked jsonb; first_page jsonb;
begin
 for slot in select * from jsonb_each(new.chest) loop
   if slot.value->>'At' is not distinct from old.chest->slot.key->>'At' then continue; end if;
   select document->'LootPages' into scope from stracker_private.settlements
    where team=new.ledger_id and company=slot.key and cleared_at is null;
   if not found then continue; end if;
   if scope is null then
     if not stracker_private.capture_complete(slot.value,stamp) then continue; end if;
     checked:=slot.value;
   else
     checked:=stracker_private.sale_pages(slot.value,scope,stamp);
     if checked is null then continue; end if;
   end if;
   select value into first_page from jsonb_each(checked->'Pages') limit 1;
   if exists(select from jsonb_each(checked->'Pages') p where
      p.value->>'At' is distinct from slot.value->>'At' or
      p.value->>'Revision' is distinct from slot.value->>'Revision' or
      p.value->>'Member' is distinct from first_page->>'Member') then continue; end if;
   if exists(select from jsonb_each(checked->'Pages') p cross join lateral jsonb_object_keys(p.value->'Items') i(id)
      where i.id ~ '^2250[0-7](:HQ)?$') then continue; end if;
   update stracker_private.settlements set cleared_at=stamp,cleared_by=first_page->>'Member',
      cleared_revision=(first_page->>'Revision')::int
    where team=new.ledger_id and company=slot.key and cleared_at is null
      and revision<(first_page->>'Revision')::int
      and (slot.value->>'At')::bigint>(document->>'ClosedAt')::bigint;
 end loop;
 return new;
end $$;

create or replace function public.stracker_pay(secret text,credential text,action text,fc text,rev integer,boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 snapshot jsonb; t stracker_private.teams%rowtype; actor text; boss boolean; manager boolean;
 stamp bigint; entry jsonb; policy jsonb; draft jsonb; recipients jsonb;
 history jsonb; personal jsonb; books jsonb:='{}'; result text:='ok';
 mode_name text:=boats->>'Mode'; amount bigint; target text:=boats->>'Target';
 reason text:=trim(boats->>'Reason'); held integer; company_id text;
begin
 -- Serialize with captures, membership changes and FC grants.
 snapshot:=public.stracker_chest(secret,credential,'inventory','',0,null);
 select * into strict t from stracker_private.teams where digest=sha256(convert_to(secret,'UTF8')) for update;
 actor:=snapshot#>>'{Access,Me}';
 boss:=coalesce(t.leader_member_id=actor,false);
 manager:=boss or t.officers ? actor;
 stamp:=floor(extract(epoch from clock_timestamp()));
 if action is null or action not in ('pay_read','pay_cost','pay_close','pay_paid','pay_resolve') then raise exception 'action'; end if;
 if action<>'pay_read' then
   if not manager or fc is null or not (snapshot->'Fleet' ? fc) then raise exception 'access denied'; end if;
   policy:=coalesce(t.costs->fc,'{"Mode":"off","Value":0,"Revision":0}');
   entry:=t.chest->fc;
   if action='pay_cost' then
     if mode_name is null or mode_name not in ('off','fixed','percent') or coalesce(boats->>'Value','') !~ '^[0-9]{1,11}$'
        then raise exception 'invalid cost'; end if;
     amount:=(boats->>'Value')::bigint;
     if (mode_name='percent' and amount>10000) or (mode_name='off' and amount<>0) then raise exception 'range'; end if;
     if rev is distinct from (policy->>'Revision')::int then result:='changed';
     else
       t.costs:=t.costs||jsonb_build_object(fc,jsonb_build_object('Mode',mode_name,'Value',amount,'Revision',rev+1));
       update stracker_private.teams set costs=t.costs where digest=t.digest;
       result:='saved';
     end if;
   elsif boats->>'Confirm' is distinct from 'yes' then raise exception 'confirmation required';
   elsif action='pay_paid' then
     update stracker_private.settlements set payments=payments||jsonb_build_object(target,
       jsonb_build_object('At',stamp,'By',actor,'Name',t.members->>actor))
       where team=t.ledger_id and company=fc and revision=rev and not payments ? target
         and (document#>>array['Shares',target,'Amount'])::bigint>0;
     result:=case when found then 'paid' else 'changed' end;
   elsif action='pay_resolve' then
     if not boss then raise exception 'access denied'; end if;
     if coalesce(length(reason),0) not between 8 and 180 or reason ~ '[[:cntrl:]]' then raise exception 'invalid reason'; end if;
     if stracker_private.capture_complete(entry,stamp) and rev=(entry->>'Revision')::int then
       update stracker_private.settlements set cleared_at=stamp,cleared_by=actor,cleared_revision=rev,resolution=reason
        where team=t.ledger_id and company=fc and revision=(boats->>'Held')::int and cleared_at is null
         and (entry#>>'{Pages,1,Revision}')::int>revision and (entry->>'At')::bigint>(document->>'ClosedAt')::bigint;
       result:=case when found then 'resolved' else 'changed' end;
     else result:='changed'; end if;
   else
     select coalesce(jsonb_object_agg(key,value),'{}') into recipients from jsonb_each(t.members) where t.assignments->key ? fc;
     draft:=stracker_private.quote_pages(entry,policy,recipients,stamp,boats->'LootPages'->fc);
     if draft ? 'Error' or rev is distinct from (entry->>'Revision')::int or
       boats->>'Fingerprint' is distinct from draft->>'Fingerprint' or boats->'Prices' is distinct from draft->'Prices'
       or exists(select from stracker_private.settlements where team=t.ledger_id and company=fc and cleared_at is null)
       then result:='changed';
     else
       insert into stracker_private.settlements(team,company,revision,document) values
        (t.ledger_id,fc,rev,draft||jsonb_build_object('ClosedAt',stamp,'By',actor,'ByName',t.members->>actor))
        on conflict do nothing;
       result:=case when found then 'closed' else 'changed' end;
     end if;
   end if;
 end if;
 if manager then
   for company_id in select jsonb_object_keys(snapshot->'Fleet') loop
     entry:=t.chest->company_id;
     policy:=coalesce(t.costs->company_id,'{"Mode":"off","Value":0,"Revision":0}');
     select coalesce(jsonb_object_agg(key,value),'{}') into recipients from jsonb_each(t.members) where t.assignments->key ? company_id;
     select coalesce(jsonb_agg(document||jsonb_build_object('Payments',payments,'ClearedAt',cleared_at,
        'ClearedBy',cleared_by,'ClearedRevision',cleared_revision,'Reason',resolution) order by revision desc),'[]'),
        max(revision) filter(where cleared_at is null)
       into history,held from stracker_private.settlements where team=t.ledger_id and company=company_id;
     draft:=stracker_private.quote_pages(entry,policy,recipients,stamp,boats->'LootPages'->company_id);
     books:=books||jsonb_build_object(company_id,jsonb_build_object('Policy',policy,'Preview',draft,'History',history,'Held',held));
   end loop;
 end if;
 select coalesce(jsonb_agg(jsonb_build_object('Fc',company,'Revision',revision,'ClosedAt',document->'ClosedAt',
    'Amount',document#>array['Shares',actor,'Amount'],'Payment',payments->actor)
    order by (document->>'ClosedAt')::bigint desc,company,revision desc),'[]') into personal
    from stracker_private.settlements where team=t.ledger_id and document->'Shares' ? actor;
 return snapshot||jsonb_build_object('Status',result,'Ledger',jsonb_build_object('Books',books,'Mine',personal));
end $$;
revoke all on function public.stracker_pay(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_pay(text,text,text,text,integer,jsonb) to anon;
commit;
