begin;
create schema if not exists stracker_private;
revoke all on schema stracker_private from public, anon, authenticated;
create table if not exists stracker_private.teams (
  digest bytea primary key,
  fleet jsonb not null default '{}'
);
alter table stracker_private.teams enable row level security;
revoke all on stracker_private.teams from public, anon, authenticated;

-- One random 256-bit capability per team. No table access from clients.
create or replace function public.stracker_sync(secret text, action text, fc text, rev integer, boats jsonb)
returns jsonb language plpgsql security definer set search_path = '' as $$
declare
  k bytea := sha256(convert_to(secret,'UTF8'));
  data jsonb;
  b jsonb;
  n integer;
  result text := 'ok';
begin
  if secret is null or secret !~ '^[A-F0-9]{64}$' then raise exception 'invalid'; end if;
  if action = 'create' then
    insert into stracker_private.teams(digest) values(k);
  end if;
  select fleet into data from stracker_private.teams where digest=k for update;
  if not found then raise exception 'unknown'; end if;
  if action = 'write' then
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
    n := coalesce((data->fc->>'Rev')::integer,0);
    if rev is distinct from n then result := 'conflict';
    elsif n=0 and (select count(*) from jsonb_object_keys(data))>=10 then result := 'full';
    elsif data->fc->'Boats' is distinct from boats then
      data := jsonb_set(data,array[fc],jsonb_build_object('Rev',n+1,'Boats',boats));
      update stracker_private.teams set fleet=data where digest=k;
    end if;
  elsif action not in ('read','create') or action is null then raise exception 'action'; end if;
  return jsonb_build_object('Status',result,'Fleet',data);
end $$;
revoke all on function public.stracker_sync(text,text,text,integer,jsonb) from public;
grant execute on function public.stracker_sync(text,text,text,integer,jsonb) to anon;
commit;
