begin;
do $$
declare
 s text:=repeat('1',64); a text:=repeat('A',64); b text:=repeat('B',64); c text:=repeat('C',64);
 cfg jsonb:='{"Alias":"Crew","Officer":false,"Companies":[],"Hours":24}';
 first_inv jsonb; second_inv jsonb; candidate jsonb; copied jsonb; response jsonb;
begin
 perform public.stracker_v2(s,a,'create','Copy',0,'{"Alias":"Lead"}');
 first_inv:=public.stracker_invite(s,a,'issue',cfg);
 second_inv:=public.stracker_invite(s,a,'issue',cfg||'{"Alias":"Heidi","Officer":true}');
 copied:=public.stracker_invite(s,a,'copy',first_inv);
 if copied->>'Ticket' is distinct from first_inv->>'Ticket' or copied->>'Id' is distinct from first_inv->>'Id'
    or copied ? 'Code' then raise exception 'wrong selection'; end if;
 if public.stracker_invite(s,a,'list',null)::text like '%'||(copied->>'Ticket')||'%' then raise exception 'roster leak'; end if;
 -- Simulate a pre-012 row. Both codes must share the same single-use lock.
 update stracker_private.invites set copy_cipher=null where id=(second_inv->>'Id')::uuid;
 copied:=public.stracker_invite(s,a,'copy',second_inv);
 if copied->>'Ticket' is null or copied->>'Ticket'=second_inv->>'Ticket' or
    public.stracker_invite(s,a,'copy',second_inv) is distinct from copied then raise exception 'unstable copy'; end if;
 response:=public.stracker_invite('',b,'redeem',second_inv);
 if response->>'Alias' is distinct from 'Heidi' then raise exception 'old ticket lost'; end if;
 begin
   perform public.stracker_invite('',c,'redeem',copied);
   raise exception 'dual redemption';
 exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 begin
   perform public.stracker_invite(s,b,'copy',first_inv);
   raise exception 'other officer copied';
 exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 perform public.stracker_invite(s,a,'revoke',first_inv);
 candidate:=public.stracker_invite(s,b,'issue',cfg);
 if public.stracker_invite(s,b,'copy',candidate)->>'Ticket' is distinct from candidate->>'Ticket' then raise exception 'own copy'; end if;
 update stracker_private.invites set expires=0 where id=(candidate->>'Id')::uuid;
 perform public.stracker_invite(s,a,'list',null);
 foreach response in array array[first_inv,second_inv,candidate] loop
   begin
     perform public.stracker_invite(s,a,'copy',response);
     raise exception 'closed invite copied';
   exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 end loop;
 if exists(select from stracker_private.invites where team=sha256(convert_to(s,'UTF8'))
    and (copy_cipher is not null or ticket_hash is not null or wrapped is not null or legacy_hash is not null or legacy_wrapped is not null))
 then raise exception 'expired or consumed credentials retained'; end if;
 raise notice 'COPY INVITES OK';
end $$;
rollback;
