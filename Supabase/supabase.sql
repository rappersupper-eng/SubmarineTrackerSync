begin;
do $$ begin if to_regprocedure('public.stracker_v2(text,text,text,text,integer,jsonb)') is not null then raise exception 'Version 0.2 installed. Use numbered migrations only.'; end if; end $$;
create schema if not exists stracker_private;
revoke all on schema stracker_private from public, anon, authenticated;
create table if not exists stracker_private.teams (
  digest bytea primary key,
  fleet jsonb not null default '{}'
);
alter table stracker_private.teams add column if not exists team_name text not null default '';
alter table stracker_private.teams add column if not exists members jsonb not null default '{}';
alter table stracker_private.teams add column if not exists member_notes jsonb not null default '{}';
-- Existing teams keep their leader. Never infer leadership from display names.
alter table stracker_private.teams add column if not exists leader_member_id text;
do $migration$
begin
  if not exists (select 1 from pg_constraint where conrelid='stracker_private.teams'::regclass
                 and conname='leader_is_member') then
    alter table stracker_private.teams add constraint leader_is_member
      check (leader_member_id is null or members ? leader_member_id);
  end if;
end $migration$;
alter table stracker_private.teams enable row level security;
revoke all on stracker_private.teams from public, anon, authenticated;

-- One random 256-bit capability per team. No table access from clients.
create or replace function public.stracker_sync(secret text, action text, fc text, rev integer, boats jsonb)
returns jsonb language plpgsql security definer set search_path = '' as $$
declare
  k bytea := sha256(convert_to(secret,'UTF8'));
  data jsonb;
  title text;
  roster jsonb;
  notes jsonb;
  member_id text;
  vessel text;
  stamp bigint;
  b jsonb;
  n integer;
  result text := 'ok';
begin
  if secret is null or secret !~ '^[A-F0-9]{64}$' then raise exception 'invalid'; end if;
  if action = 'create' then
    insert into stracker_private.teams(digest) values(k);
  end if;
  select fleet,team_name,members,member_notes into data,title,roster,notes from stracker_private.teams where digest=k for update;
  if not found then raise exception 'unknown'; end if;
  if action in ('member','pickup','leave','note') then
    if coalesce(boats->>'Token','') !~ '^[A-F0-9]{64}$' then raise exception 'invalid token'; end if;
    member_id:=encode(sha256(convert_to(secret || (boats->>'Token'),'UTF8')),'hex');
    if action='member' then
      if fc is null or char_length(trim(fc)) not between 1 and 32 or fc ~ '[[:cntrl:]#]' then raise exception 'invalid member'; end if;
      if not (roster ? member_id) and (select count(*) from jsonb_object_keys(roster))>=100 then raise exception 'member limit'; end if;
      roster:=jsonb_set(roster,array[member_id],to_jsonb(trim(fc)));
      update stracker_private.teams set members=roster where digest=k;
    elsif action='note' then
      if not (roster ? member_id) or fc is null or char_length(fc)>100 or fc ~ '[[:cntrl:]]' then raise exception 'invalid note'; end if;
      if trim(fc)='' then notes:=notes-member_id;
      else notes:=jsonb_set(notes,array[member_id],to_jsonb(trim(fc))); end if;
      update stracker_private.teams set member_notes=notes where digest=k;
    elsif action='leave' then
      roster:=roster-member_id;
      notes:=notes-member_id;
      update stracker_private.teams set members=roster,member_notes=notes where digest=k;
    else
      vessel:=boats->>'Boat';
      stamp:=(boats->>'At')::bigint;
      if not (roster ? member_id) or stamp is null or stamp not between extract(epoch from now())-86400 and extract(epoch from now())+300
         or not exists(select 1 from jsonb_array_elements(data->fc->'Boats') x where x->>'Id'=vessel)
         then raise exception 'invalid pickup'; end if;
      if coalesce((data#>>array[fc,'Pickups',vessel,'At'])::bigint,0)<stamp then
        data:=jsonb_set(data,array[fc,'Pickups'],coalesce(data->fc->'Pickups','{}') ||
          jsonb_build_object(vessel,jsonb_build_object('At',stamp,'By',roster->>member_id,'Member',member_id)));
        update stracker_private.teams set fleet=data where digest=k;
      end if;
    end if;
  elsif action = 'rename' or (action='create' and fc is not null and fc not in ('','0')) then
    if fc is null or char_length(trim(fc)) not between 1 and 40 or fc ~ '[[:cntrl:]#]' then
      raise exception 'invalid name';
    end if;
    title := trim(fc);
    update stracker_private.teams set team_name=title where digest=k;
  elsif action = 'labels' then
    if fc is null or not (data ? fc) or jsonb_typeof(boats) is distinct from 'object'
       or length(boats::text)>2048 then raise exception 'invalid labels'; end if;
    if exists (select 1 from jsonb_each(boats) e where
        (e.key <> '0' and not exists (select 1 from jsonb_array_elements(data->fc->'Boats') x where x->>'Id'=e.key))
        or jsonb_typeof(e.value)<>'string' or char_length(e.value #>> '{}')>100
        or (e.value #>> '{}') ~ '[[:cntrl:]#]') then raise exception 'invalid label'; end if;
    if (data->fc->>'Rev')::integer is distinct from rev then result:='conflict';
    else
      data:=jsonb_set(data,array[fc,'Labels'],boats);
      update stracker_private.teams set fleet=data where digest=k;
    end if;
  elsif action = 'write' then
    if fc is null or fc !~ '^[1-9][0-9]{0,19}$' or fc::numeric > 18446744073709551615
      or fc='1' or jsonb_typeof(boats) is distinct from 'array'
      or jsonb_array_length(boats) not between 1 and 4 or length(boats::text)>1024
      then raise exception 'invalid fleet'; end if;
    for b in select value from jsonb_array_elements(boats) loop
      if jsonb_typeof(b) <> 'object' or b - 'Id' - 'Rank' - 'Return' <> '{}'
        or not (b ?& array['Id','Rank','Return'])
        or jsonb_typeof(b->'Id') <> 'number' or jsonb_typeof(b->'Rank') <> 'number'
        or jsonb_typeof(b->'Return') <> 'number'
        or (b->>'Id') !~ '^[1-9][0-9]{0,9}$' or (b->>'Id')::bigint > 4294967295
        or (b->>'Rank') !~ '^[1-9][0-9]{0,2}$'
        or (b->>'Return') !~ '^[0-9]{1,10}$' or (b->>'Return')::bigint > 4294967295
        then raise exception 'invalid boat'; end if;
    end loop;
    if (select count(distinct value->>'Id') from jsonb_array_elements(boats)) <> jsonb_array_length(boats)
      then raise exception 'duplicate'; end if;
-- Merge under the team lock, including writes from older clients.
    select jsonb_agg(v.item order by v.priority,v.pos) into boats from (
      select jsonb_build_object('Id',coalesce(o.item->'Id',i.item->'Id'),
          'Rank',greatest((o.item->>'Rank')::integer,(i.item->>'Rank')::integer),
          'Return',greatest((o.item->>'Return')::bigint,(i.item->>'Return')::bigint)) as item,
          (o.pos is null) as priority,coalesce(o.pos,i.pos) as pos
      from jsonb_array_elements(data->fc->'Boats') with ordinality o(item,pos)
      full join jsonb_array_elements(boats) with ordinality i(item,pos)
        on (o.item->>'Id')=(i.item->>'Id')
      order by priority,pos limit 4
    ) v;
    n := coalesce((data->fc->>'Rev')::integer,0);
    if rev is distinct from n then result := 'conflict';
    elsif n=0 and (select count(*) from jsonb_object_keys(data))>=10 then result := 'full';
    elsif data->fc->'Boats' is distinct from boats then
      data := jsonb_set(data,array[fc],coalesce(data->fc,'{}'::jsonb) || jsonb_build_object('Rev',n+1,'Boats',boats));
      update stracker_private.teams set fleet=data where digest=k;
    end if;
  elsif action not in ('read','create') or action is null then raise exception 'action'; end if;
  return jsonb_build_object('Status',result,'Fleet',data,'TeamName',title,'Members',roster,'Notes',notes);
end $$;
revoke all on function public.stracker_sync(text,text,text,integer,jsonb) from public, anon, authenticated;
grant execute on function public.stracker_sync(text,text,text,integer,jsonb) to anon;
commit;
