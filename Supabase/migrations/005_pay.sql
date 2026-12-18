begin;
alter table stracker_private.teams add column ledger_id uuid unique not null default gen_random_uuid();
alter table stracker_private.teams add column costs jsonb not null default '{}';
create table stracker_private.settlements (
 team uuid not null,company text not null,revision int not null,document jsonb not null,
 payments jsonb not null default '{}',cleared_at bigint,cleared_by text,cleared_revision int,resolution text,
 primary key(team,company,revision)
);
create unique index one_locked_fc on stracker_private.settlements(team,company) where cleared_at is null;
alter table stracker_private.settlements enable row level security;
revoke all on stracker_private.settlements from public,anon,authenticated;

create function stracker_private.capture_complete(entry jsonb,stamp bigint) returns boolean
language sql immutable set search_path='' as $$
 select coalesce((entry->>'Complete')::boolean and (entry->>'At')::bigint between stamp-86400 and stamp+5
  and entry->'Pages' ?& array['1','2','3','4','5']
  and not exists(select from jsonb_each(entry->'Pages') p where
     p.value->>'At' is distinct from entry->>'At' or
     p.value->>'Revision' is distinct from entry#>>'{Pages,1,Revision}' or
     p.value->>'Member' is distinct from entry#>>'{Pages,1,Member}' or
     jsonb_typeof(p.value->'Items') is distinct from 'object'),false)
$$;

-- An older client can also capture a verified empty chest.
create function stracker_private.record_withdrawal() returns trigger
language plpgsql security definer set search_path='' as $$
declare slot record; stamp bigint:=floor(extract(epoch from clock_timestamp()));
begin
 for slot in select * from jsonb_each(new.chest) loop
   if slot.value->>'At' is not distinct from old.chest->slot.key->>'At'
      or not stracker_private.capture_complete(slot.value,stamp) then continue; end if;
   if exists(select from jsonb_each(slot.value->'Pages') p cross join lateral jsonb_object_keys(p.value->'Items') i(id)
      where i.id ~ '^2250[0-7](:HQ)?$') then continue; end if;
   update stracker_private.settlements set cleared_at=stamp,cleared_by=slot.value#>>'{Pages,1,Member}',
      cleared_revision=(slot.value#>>'{Pages,1,Revision}')::int
    where team=new.ledger_id and company=slot.key and cleared_at is null
      and revision<(slot.value#>>'{Pages,1,Revision}')::int
      and (slot.value->>'At')::bigint>(document->>'ClosedAt')::bigint;
 end loop;
 return new;
end $$;
create trigger verify_withdrawal after update of chest on stracker_private.teams
 for each row execute function stracker_private.record_withdrawal();

create function stracker_private.preserve_claims() returns trigger
language plpgsql security definer set search_path='' as $$
begin
 if exists(select from stracker_private.settlements s where s.team=old.ledger_id and
    (s.cleared_at is null or exists(select from jsonb_each(s.document->'Shares') a
       where (a.value->>'Amount')::bigint>0 and not s.payments ? a.key))) then
    raise exception 'unsettled claims'; end if;
 return old;
end $$;
create trigger preserve_claims before delete on stracker_private.teams
 for each row execute function stracker_private.preserve_claims();
revoke all on function stracker_private.record_withdrawal(),stracker_private.preserve_claims(),
 stracker_private.capture_complete(jsonb,bigint) from public,anon,authenticated;

create function stracker_private.quote(entry jsonb,policy jsonb,recipients jsonb,stamp bigint)
returns jsonb language plpgsql immutable set search_path='' as $$
declare
 prices constant jsonb:='{"22500":8000,"22501":9000,"22502":10000,"22503":13000,"22504":27000,"22505":28500,"22506":30000,"22507":34500}';
 counts jsonb:='{}'; gross bigint:=0; fee bigint; net bigint; item record; qty bigint;
 who record; n int; shares jsonb:='{}'; details jsonb;
begin
 if not stracker_private.capture_complete(entry,stamp) then return jsonb_build_object('Error','incomplete'); end if;
 if exists(select from jsonb_each(entry->'Pages') p cross join lateral jsonb_object_keys(p.value->'Items') i(id)
     where i.id ~ '^2250[0-7]:HQ$') then return jsonb_build_object('Error','quality'); end if;
 for item in select * from jsonb_each_text(prices) loop
   select coalesce(sum((p.value->'Items'->>item.key)::bigint),0) into qty from jsonb_each(entry->'Pages') p;
   counts:=counts||jsonb_build_object(item.key,qty);
   gross:=gross+qty*item.value::bigint;
 end loop;
 if gross=0 then return jsonb_build_object('Error','empty'); end if;
 -- Integer division floors nonnegative costs. One percent equals 100 basis points.
 fee:=case policy->>'Mode' when 'percent' then gross*(policy->>'Value')::bigint/10000
      when 'fixed' then (policy->>'Value')::bigint else 0 end;
 if fee>gross then return jsonb_build_object('Error','cost'); end if;
 select count(*) into n from jsonb_object_keys(recipients);
 if n=0 then return jsonb_build_object('Error','members'); end if;
 net:=gross-fee;
 for who in select key,value,row_number() over(order by key collate "C") as pos from jsonb_each_text(recipients) loop
    shares:=shares||jsonb_build_object(who.key,jsonb_build_object('Name',who.value,
      'Amount',net/n+case when who.pos<=net%n then 1 else 0 end));
 end loop;
 details:=jsonb_build_object('Revision',entry->'Revision','Captured',entry->'At','Policy',policy,
  'Prices',prices,'Counts',counts,'Gross',gross,'Cost',fee,'Net',net,'Shares',shares);
 return details||jsonb_build_object('Fingerprint',encode(sha256(convert_to(details::text,'UTF8')),'hex'));
end $$;
revoke all on function stracker_private.quote(jsonb,jsonb,jsonb,bigint) from public,anon,authenticated;

create function public.stracker_pay(secret text,credential text,action text,fc text,rev integer,boats jsonb)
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
     draft:=stracker_private.quote(entry,policy,recipients,stamp);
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
     draft:=stracker_private.quote(entry,policy,recipients,stamp);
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
