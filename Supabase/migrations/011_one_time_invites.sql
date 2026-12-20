begin;
create schema if not exists extensions;
create extension if not exists pgcrypto with schema extensions;

create table stracker_private.invites(
 id uuid primary key default gen_random_uuid(),
 team bytea not null references stracker_private.teams(digest) on delete cascade,
 issuer text not null,
 alias text not null,
 officer boolean not null,
 companies jsonb not null,
 ticket_hash bytea unique,
 wrapped bytea,
 issued bigint not null,
 expires bigint not null,
 finished bigint,
 redeemed_by text,
 revoked_by text,
 check ((finished is null and ticket_hash is not null and wrapped is not null)
    or (finished is not null and ticket_hash is null and wrapped is null))
);
alter table stracker_private.invites enable row level security;
revoke all on stracker_private.invites from public,anon,authenticated;
create index invites_team_time on stracker_private.invites(team,issued desc);

create function public.stracker_invite(secret text,credential text,action text,options jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 k bytea; dev text; actor text; boss boolean; ticket text; stamp bigint;
 t stracker_private.teams%rowtype;
 inv stracker_private.invites%rowtype;
 nick text; promote boolean; fcs jsonb; hours int; roster jsonb;
 response jsonb:='{}';
begin
 if credential is null or credential !~ '^[A-F0-9]{64}$' or action is null then raise exception 'invalid'; end if;
 if action='redeem' then
   ticket:=options->>'Ticket';
   if ticket is null or ticket !~ '^[A-F0-9]{64}$' then raise exception 'invalid invitation'; end if;
   select team into k from stracker_private.invites where ticket_hash=sha256(convert_to(ticket,'UTF8'));
   if not found then raise exception 'invalid invitation'; end if;
 else
   if secret is null or secret !~ '^[A-F0-9]{64}$' or action not in ('issue','list','revoke') then raise exception 'invalid'; end if;
   k:=sha256(convert_to(secret,'UTF8'));
 end if;
 -- All mutations take the team lock before locking a ticket, including revocation.
 select * into t from stracker_private.teams where digest=k for update;
 if not found or not t.secured then raise exception 'access denied'; end if;
 stamp:=floor(extract(epoch from clock_timestamp()));
 if action='redeem' then
   select * into inv from stracker_private.invites
    where team=k and ticket_hash=sha256(convert_to(ticket,'UTF8')) and finished is null and expires>stamp for update;
   if not found then raise exception 'invalid invitation'; end if;
   boss:=coalesce(t.leader_member_id=inv.issuer,false);
   if not (t.members ? inv.issuer) or (not boss and (inv.officer or not (t.officers ? inv.issuer))) or
      exists(select from jsonb_object_keys(inv.companies) f where not (t.fleet ? f) or
        (not boss and not coalesce(t.assignments->inv.issuer ? f,false)))
   then raise exception 'invalid invitation'; end if;
   secret:=extensions.pgp_sym_decrypt(inv.wrapped,ticket);
   if sha256(convert_to(secret,'UTF8')) is distinct from k then raise exception 'invalid invitation'; end if;
   dev:=encode(sha256(convert_to(secret||credential,'UTF8')),'hex');
   if t.disabled ? dev or t.devices ? dev or t.members ? dev or t.requests ? dev or
      (select count(*) from jsonb_object_keys(t.members))>=100 then raise exception 'existing device or team full'; end if;
   update stracker_private.teams set members=members||jsonb_build_object(dev,inv.alias),
     assignments=assignments||jsonb_build_object(dev,inv.companies),
     officers=case when inv.officer then officers||jsonb_build_object(dev,true) else officers-dev end
     where digest=k;
   update stracker_private.invites set finished=stamp,redeemed_by=dev,wrapped=null,ticket_hash=null where id=inv.id;
   return jsonb_build_object('Code',secret,'Alias',inv.alias);
 end if;
 dev:=encode(sha256(convert_to(secret||credential,'UTF8')),'hex');
 actor:=coalesce(t.devices->>dev,dev);
 boss:=coalesce(t.leader_member_id=actor,false);
 if t.disabled ? dev or not (t.members ? actor) or not (boss or t.officers ? actor) then raise exception 'access denied'; end if;
 update stracker_private.invites set finished=expires,ticket_hash=null,wrapped=null
   where team=k and finished is null and expires<=stamp;
 delete from stracker_private.invites where team=k and finished<stamp-7776000;
 if action='issue' then
   nick:=btrim(options->>'Alias');
   if jsonb_typeof(options->'Alias') is distinct from 'string' or length(nick) not between 1 and 32
      or nick ~ '[[:cntrl:]#]' or nick !~ '[^[:space:]]'
      or jsonb_typeof(options->'Officer') is distinct from 'boolean'
      or jsonb_typeof(options->'Companies') is distinct from 'array'
      or coalesce((options->'Hours')::text,'') !~ '^([1-9]|[1-9][0-9]|1[0-5][0-9]|16[0-8])$'
   then raise exception 'invalid invitation'; end if;
   hours:=(options->>'Hours')::int;
   promote:=(options->>'Officer')::boolean;
   if promote and not boss then raise exception 'access denied'; end if;
   if jsonb_array_length(options->'Companies')>10 or exists(select from jsonb_array_elements(options->'Companies') item
      where jsonb_typeof(item)<>'string') then raise exception 'invalid companies'; end if;
   if exists(select from jsonb_array_elements_text(options->'Companies') f where not (t.fleet ? f)
       or (not boss and not coalesce(t.assignments->actor ? f,false))) then raise exception 'access denied'; end if;
   select coalesce(jsonb_object_agg(f,true),'{}') into fcs from jsonb_array_elements_text(options->'Companies') f;
   if (select count(*) from stracker_private.invites where team=k and finished is null)>=100 then raise exception 'too many invitations'; end if;
   ticket:=upper(encode(extensions.gen_random_bytes(32),'hex'));
   insert into stracker_private.invites(team,issuer,alias,officer,companies,ticket_hash,wrapped,issued,expires)
    values(k,actor,nick,promote,fcs,sha256(convert_to(ticket,'UTF8')),
       extensions.pgp_sym_encrypt(secret,ticket,'cipher-algo=aes256'),stamp,stamp+hours*3600) returning * into inv;
   response:=jsonb_build_object('Ticket',ticket,'Id',inv.id);
 elsif action='revoke' then
   update stracker_private.invites set finished=stamp,revoked_by=actor,wrapped=null,ticket_hash=null
    where team=k and id=(options->>'Id')::uuid and finished is null and (boss or issuer=actor);
   if not found then raise exception 'invalid invitation'; end if;
 end if;
 select coalesce(jsonb_agg(jsonb_build_object('Id',i.id,'Alias',i.alias,'Officer',i.officer,
    'Companies',i.companies,'Issuer',i.issuer,'Expires',i.expires,'Issued',i.issued,
    'State',case when i.redeemed_by is not null then 'Eingelöst' when i.revoked_by is not null then 'Widerrufen'
       when i.finished is not null then 'Abgelaufen' else 'Offen' end)
    order by (i.finished is null) desc,i.issued desc),'[]') into roster
   from (select * from stracker_private.invites where team=k and (boss or issuer=actor)
         order by (finished is null) desc,issued desc limit 200) i;
 return response||jsonb_build_object('Invites',roster);
end $$;
revoke all on function public.stracker_invite(text,text,text,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_invite(text,text,text,jsonb) to anon;
commit;
