begin;
create function public.stracker_condition(secret text,credential text,action text,fc text,rev integer,boats jsonb)
returns jsonb language plpgsql security definer set search_path='' as $$
declare
 snapshot jsonb;
 current_fc jsonb;
 item record;
begin
 -- This read obtains the same team lock and applies the same membership filter as timer writes.
 snapshot:=public.stracker_v2(secret,credential,'read','',0,null);
 current_fc:=snapshot->'Fleet'->fc;
 if action is distinct from 'condition' or current_fc is null or jsonb_typeof(boats) is distinct from 'object'
    or boats='{}' or length(boats::text)>256 then raise exception 'access denied'; end if;
 if rev is distinct from (current_fc->>'Rev')::integer then return snapshot||'{"Status":"conflict"}'; end if;
 for item in select * from jsonb_each(boats) loop
   if jsonb_typeof(item.value)<>'number' or item.value::text !~ '^[0-9]{1,5}$' or item.value::text::integer>30000
     or not exists(select from jsonb_array_elements(current_fc->'Boats') b where b->>'Id'=item.key)
     then raise exception 'invalid condition'; end if;
 end loop;
 current_fc:=current_fc||jsonb_build_object('Condition',coalesce(current_fc->'Condition','{}')||boats,'Rev',rev+1);
 update stracker_private.teams set fleet=jsonb_set(fleet,array[fc],current_fc) where digest=sha256(convert_to(secret,'UTF8'));
 return jsonb_set(snapshot,array['Fleet',fc],current_fc);
end $$;
revoke all on function public.stracker_condition(text,text,text,text,integer,jsonb) from public,anon,authenticated;
grant execute on function public.stracker_condition(text,text,text,text,integer,jsonb) to anon;
commit;
