begin;
create table if not exists stracker_private.automation_lease (
 team bytea references stracker_private.teams(digest) on delete cascade,
 company text not null, holder text not null, ticket text not null, expires timestamptz not null,
 primary key(team,company)
);
alter table stracker_private.automation_lease enable row level security;
revoke all on stracker_private.automation_lease from public,anon,authenticated;

create or replace function public.stracker_lease(secret text,credential text,action text,fc text,rev integer,boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 snapshot jsonb;
 k bytea:=sha256(convert_to(secret,'UTF8'));
 member text;
 request_id text:=boats->>'Ticket';
begin
 snapshot:=public.stracker_v2(secret,credential,'read','',0,null);
 member:=snapshot#>>'{Access,Me}';
 if member is null or snapshot#>>'{Access,Secured}' is distinct from 'true'
    or (snapshot->'Fleet' ? fc) is distinct from true then raise exception 'access denied'; end if;
 if request_id is null or request_id !~ '^[a-f0-9]{32}$' then raise exception 'invalid ticket'; end if;
 if action='lease_start' then
   insert into stracker_private.automation_lease as l values(k,fc,member,request_id,clock_timestamp()+interval '150 seconds')
   on conflict(team,company) do update set holder=excluded.holder,ticket=excluded.ticket,expires=excluded.expires
   where l.expires<=clock_timestamp();
 elsif action='lease_extend' then
   update stracker_private.automation_lease set expires=clock_timestamp()+interval '150 seconds'
   where team=k and company=fc and holder=member and ticket=request_id and expires>clock_timestamp();
 elsif action='lease_finish' then
   delete from stracker_private.automation_lease where team=k and company=fc and holder=member and ticket=request_id;
 else raise exception 'invalid action'; end if;
 if found then return '{"Status":"ok"}'::jsonb; end if;
 return '{"Status":"busy"}'::jsonb;
end $$;
revoke all on function public.stracker_lease(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_lease(text,text,text,text,integer,jsonb) to anon;
commit;
