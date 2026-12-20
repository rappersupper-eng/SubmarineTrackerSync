begin;
alter table stracker_private.teams add column if not exists company_buffs jsonb not null default '{}';

create or replace function public.stracker_buffs(secret text,credential text,action text,fc text,rev integer,boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 k bytea:=sha256(convert_to(secret,'UTF8'));
 snapshot jsonb; member text; all_fc jsonb; entry jsonb; item jsonb; old_item jsonb;
 visible jsonb; stamp bigint; observed bigint; slots jsonb:='[]'; ended jsonb:='[]';
 result text:='ok'; empty_since bigint;
begin
 snapshot:=public.stracker_v2(secret,credential,'read','',0,null);
 member:=snapshot#>>'{Access,Me}';
 if snapshot#>>'{Access,Secured}' is distinct from 'true' or nullif(member,'') is null then
   raise exception 'access denied';
 end if;
 select company_buffs into strict all_fc from stracker_private.teams where digest=k for update;
 stamp:=floor(extract(epoch from clock_timestamp()));
 if action in ('buff_set','buff_capture') then
   if fc is null or (snapshot->'Fleet' ? fc) is not true then raise exception 'access denied'; end if;
   entry:=coalesce(all_fc->fc,'{}');
   if action='buff_set' and not coalesce(member=snapshot#>>'{Access,Leader}' or
       (snapshot#>'{Access,Officers}' ? member),false) then raise exception 'access denied'; end if;
   if rev is distinct from coalesce((entry->>'Revision')::int,0) then result:='conflict';
   elsif action='buff_set' then
     if jsonb_typeof(boats->'Enabled') is distinct from 'boolean' then raise exception 'invalid setting'; end if;
     if (boats->'Enabled') is distinct from (entry->'Enabled') then
       entry:=jsonb_build_object('Enabled',boats->'Enabled','Revision',rev+1);
     end if;
   else
     if entry->>'Enabled' is distinct from 'true' then raise exception 'disabled'; end if;
     observed:=(boats->>'At')::bigint;
     if observed is null or observed not between stamp-60 and stamp+5 or
        observed<=coalesce((entry->>'At')::bigint,0) or
        jsonb_typeof(boats->'Slots') is distinct from 'array' or jsonb_array_length(boats->'Slots')>2
        then raise exception 'invalid capture'; end if;
     for item in select value from jsonb_array_elements(boats->'Slots') loop
       if jsonb_typeof(item->'Name') is distinct from 'string' or length(btrim(item->>'Name')) not between 1 and 120
          or item->>'Name' ~ '[[:cntrl:]]' or coalesce(item->>'Id','') !~ '^[1-9][0-9]{0,4}$'
          or coalesce((item->>'End')::bigint,0) not between observed+1 and observed+86405
          or slots @> jsonb_build_array(jsonb_build_object('Id',(item->>'Id')::int)) then
          raise exception 'invalid buff';
       end if;
       select value into old_item from jsonb_array_elements(entry->'Slots')
         where value->>'Id'=item->>'Id' and abs((value->>'End')::bigint-(item->>'End')::bigint)<=5;
       slots:=slots||jsonb_build_object('Id',(item->>'Id')::int,'Name',coalesce(old_item->>'Name',item->>'Name'),
         'End',coalesce((old_item->>'End')::bigint,(item->>'End')::bigint));
     end loop;
     -- Keep expirations across the desktop polling interval, even if a slot was refilled.
     select coalesce(jsonb_agg(distinct value),'[]') into ended
       from jsonb_array_elements(coalesce(entry->'Ended','[]')||coalesce(entry->'Slots','[]'))
       where (value->>'End')::bigint between observed-120 and observed
       and not slots @> jsonb_build_array(value);
     if jsonb_array_length(slots)<2 then
       empty_since:=case when jsonb_array_length(slots)=jsonb_array_length(entry->'Slots')
         then coalesce((entry->>'EmptySince')::bigint,observed) else observed end;
     end if;
     entry:=entry||jsonb_build_object('Slots',slots,'At',observed,'Revision',rev+1,'Ended',ended,'EmptySince',empty_since);
   end if;
   if result='ok' then
     all_fc:=jsonb_set(all_fc,array[fc],entry);
     update stracker_private.teams set company_buffs=all_fc where digest=k;
   end if;
 elsif action is distinct from 'buff_read' then raise exception 'invalid action';
 end if;
 select coalesce(jsonb_object_agg(key,value||jsonb_build_object('Stale',coalesce((value->>'At')::bigint,0)<=stamp-900)),'{}')
   into visible from jsonb_each(all_fc) where snapshot->'Fleet' ? key and (action<>'buff_read' or fc='' or key=fc);
 return jsonb_build_object('Status',result,'Access',jsonb_build_object('Secured',true,'Me',member),'Buffs',visible);
end $$;
revoke all on function public.stracker_buffs(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_buffs(text,text,text,text,integer,jsonb) to anon;
commit;
