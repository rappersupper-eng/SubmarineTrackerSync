begin;
alter table stracker_private.teams
 add column if not exists secured boolean not null default false,
 add column if not exists officers jsonb not null default '{}',
 add column if not exists assignments jsonb not null default '{}',
 add column if not exists requests jsonb not null default '{}',
 add column if not exists devices jsonb not null default '{}',
 add column if not exists disabled jsonb not null default '{}';

-- Keep the existing validated boat merge private. Serialize activation with legacy calls.
alter function public.stracker_sync(text,text,text,integer,jsonb) set schema stracker_private;
revoke all on function stracker_private.stracker_sync(text,text,text,integer,jsonb) from public,anon,authenticated;
create function public.stracker_sync(secret text, action text, fc text, rev integer, boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
begin
 perform pg_advisory_xact_lock(hashtextextended(secret,0));
 if exists(select from stracker_private.teams where digest=sha256(convert_to(secret,'UTF8')) and secured for update)
 then raise exception 'Update auf SubmarineTrackerSync 0.2.0 erforderlich'; end if;
 return stracker_private.stracker_sync(secret,action,fc,rev,boats);
end $$;
revoke all on function public.stracker_sync(text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_sync(text,text,text,integer,jsonb) to anon;

create function public.stracker_v2(secret text, credential text, action text, fc text, rev integer, boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 k bytea:=sha256(convert_to(secret,'UTF8'));
 device text:=encode(sha256(convert_to(secret||credential,'UTF8')),'hex');
 me text;
 t stracker_private.teams%rowtype;
 boss boolean;
 admin boolean;
 target text:=boats->>'Target';
 nick text:=trim(boats->>'Alias');
 response jsonb;
 visible jsonb;
 catalog jsonb;
 stamp bigint;
 vessel text;
begin
 if coalesce(secret,'')!~'^[A-F0-9]{64}$' or coalesce(credential,'')!~'^[A-F0-9]{64}$'
    or action is null then raise exception 'invalid'; end if;
 perform pg_advisory_xact_lock(hashtextextended(secret,0));
 if action='create' then
   perform stracker_private.stracker_sync(secret,'create',fc,0,null);
   perform stracker_private.stracker_sync(secret,'member',nick,0,jsonb_build_object('Token',credential));
   update stracker_private.teams set leader_member_id=device,secured=true where digest=k;
 end if;
 select * into t from stracker_private.teams where digest=k for update;
 if not found or t.disabled ? device then raise exception 'access denied'; end if;
 me:=coalesce(t.devices->>device,device);
 if not t.members ? me then
   if action='join' and not (t.requests ? device) then
     if coalesce(length(nick),0) not between 1 and 32 or nick ~ '[[:cntrl:]#]' or
        (select count(*) from jsonb_object_keys(t.requests))>=100 then raise exception 'invalid request'; end if;
     update stracker_private.teams set requests=requests||jsonb_build_object(device,nick) where digest=k;
   elsif not (t.requests ? device) or action not in ('read','join') then raise exception 'access denied';
   end if;
   return '{"Status":"pending","Fleet":{},"TeamName":""}'::jsonb;
 end if;
 boss:=coalesce(t.leader_member_id=me,false);
 admin:=boss or t.officers ? me;
 if action in ('grant','revoke') and admin and t.members ? target and t.fleet ? fc
    and (boss or (target<>me and coalesce(t.assignments->me ? fc,false))) then
   update stracker_private.teams set assignments=jsonb_set(assignments,array[target],
     case when action='grant' then coalesce(assignments->target,'{}')||jsonb_build_object(fc,true)
     else coalesce(assignments->target,'{}')-fc end) where digest=k;
 elsif action in ('approve','reject') and admin and t.requests ? target then
   if action='approve' and (select count(*) from jsonb_object_keys(t.members))>=100 then raise exception 'full'; end if;
   update stracker_private.teams set requests=requests-target,
     members=case when action='approve' then members||jsonb_build_object(target,requests->target) else members end,
     assignments=assignments-target where digest=k;
 elsif action='activate' and boss and not t.secured and boats->>'Confirm'='yes' then
   update stracker_private.teams set secured=true where digest=k;
 elsif action in ('promote','demote','transfer') and boss and t.members ? target and target<>me then
   if action='transfer' then
     if boats->>'Confirm' is distinct from 'yes' then raise exception 'confirm'; end if;
     update stracker_private.teams set leader_member_id=target,officers=(officers-target)||jsonb_build_object(me,true) where digest=k;
   else
     update stracker_private.teams set officers=case when action='promote' then officers||jsonb_build_object(target,true) else officers-target end where digest=k;
   end if;
 elsif action='delete' and boss and boats->>'Confirm'='yes' then
   delete from stracker_private.teams where digest=k;
   return '{"Status":"deleted","Fleet":{},"TeamName":""}'::jsonb;
 elsif action='move' and t.secured and t.requests ? target and boats->>'Confirm'='yes' then
   update stracker_private.teams set devices=(devices-device)||jsonb_build_object(target,me),
     disabled=disabled||jsonb_build_object(device,true),requests=requests-target where digest=k;
   return '{"Status":"moved","Fleet":{},"TeamName":""}'::jsonb;
 elsif action='leave' and not boss then
   update stracker_private.teams set members=members-me,member_notes=member_notes-me,
    officers=officers-me,assignments=assignments-me,devices=devices-device where digest=k;
   return '{"Status":"left","Fleet":{},"TeamName":""}'::jsonb;
 elsif action='member' then
   if coalesce(length(trim(fc)),0) not between 1 and 32 or fc ~ '[[:cntrl:]#]' then raise exception 'alias'; end if;
   update stracker_private.teams set members=members||jsonb_build_object(me,trim(fc)) where digest=k;
 elsif action='note' then
   if fc is null or length(fc)>100 or fc ~ '[[:cntrl:]]' then raise exception 'note'; end if;
   update stracker_private.teams set member_notes=case when trim(fc)='' then member_notes-me
     else member_notes||jsonb_build_object(me,trim(fc)) end where digest=k;
 elsif action='rename' and boss then
   perform stracker_private.stracker_sync(secret,action,fc,rev,null);
 elsif action in ('write','labels','pickup','share') then
   if action='share' and boss and not t.fleet ? fc then
     response:=stracker_private.stracker_sync(secret,'write',fc,rev,boats);
     if response->>'Status'='ok' then
       update stracker_private.teams set assignments=jsonb_set(assignments,array[me],
        coalesce(assignments->me,'{}')||jsonb_build_object(fc,true)) where digest=k;
     end if;
   elsif not (t.fleet ? fc and (not t.secured or coalesce(t.assignments->me ? fc,false))) or fc is null or action='share'
     then raise exception 'access denied';
   elsif action='pickup' then
     vessel:=boats->>'Boat';
     stamp:=(boats->>'At')::bigint;
     if stamp is null or stamp not between extract(epoch from now())-86400 and extract(epoch from now())+300
       or not exists(select from jsonb_array_elements(t.fleet->fc->'Boats') x where x->>'Id'=vessel)
       then raise exception 'invalid pickup'; end if;
     if coalesce((t.fleet#>>array[fc,'Pickups',vessel,'At'])::bigint,0)<stamp then
       update stracker_private.teams set fleet=jsonb_set(fleet,array[fc,'Pickups'],coalesce(fleet->fc->'Pickups','{}')||
         jsonb_build_object(vessel,jsonb_build_object('At',stamp,'By',members->>me,'Member',me))) where digest=k;
     end if;
   else response:=stracker_private.stracker_sync(secret,action,fc,rev,boats);
   end if;
 elsif action not in ('join','read','create') then raise exception 'access denied'; end if;

 select * into t from stracker_private.teams where digest=k;
 boss:=coalesce(t.leader_member_id=me,false);
 admin:=boss or t.officers ? me;
 select coalesce(jsonb_object_agg(key,value),'{}') into visible from jsonb_each(t.fleet)
   where not t.secured or t.assignments->me ? key;
 select coalesce(jsonb_object_agg(key,coalesce(value#>>'{Labels,0}',key)),'{}') into catalog
   from jsonb_each(t.fleet) where boss or (admin and t.assignments->me ? key);
 return jsonb_build_object('Status',coalesce(response->>'Status','ok'),'Fleet',visible,'TeamName',t.team_name,
   'Members',t.members,'Notes',t.member_notes,'Access',jsonb_build_object('Me',me,'Leader',t.leader_member_id,
   'Secured',t.secured,'Officers',t.officers,'Catalog',catalog,
   'Requests',case when admin then t.requests else '{}' end,
   'Assignments',case when boss then t.assignments when admin then
     (select coalesce(jsonb_object_agg(key,filtered),'{}') from
       (select a.key,(select coalesce(jsonb_object_agg(f.key,true),'{}') from jsonb_each(a.value) f where catalog ? f.key) filtered
       from jsonb_each(t.assignments) a) q) else '{}' end));
end $$;
revoke all on function public.stracker_v2(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_v2(text,text,text,text,integer,jsonb) to anon;
commit;
