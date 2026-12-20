begin;
set local role anon;
do $$
declare s text:=repeat('1',64); a text:=repeat('A',64); b text:=repeat('B',64); c text:=repeat('C',64);
 v jsonb:='[{"Id":2,"Rank":4,"Return":100}]';
 opt jsonb:='{"Alias":"Luna","Companies":["2"],"Officer":true,"Hours":24}';
 r jsonb; issued_reply jsonb; ticket jsonb; target jsonb;
begin
 perform public.stracker_v2(s,a,'create','Team',0,'{"Alias":"A"}');
 perform public.stracker_v2(s,a,'share','2',0,v);
 perform public.stracker_v2(s,a,'share','3',0,v);
 issued_reply:=public.stracker_invite(s,a,'issue',opt);
 ticket:=jsonb_build_object('Ticket',issued_reply->>'Ticket');
 if issued_reply ? 'Code' or public.stracker_invite(s,a,'list',null)::text like '%'||(issued_reply->>'Ticket')||'%' then raise exception 'exposed secret'; end if;
 begin
   perform public.stracker_invite('',a,'redeem',ticket);
   raise exception 'duplicate account';
 exception when others then if sqlerrm<>'existing device or team full' then raise; end if; end;
 r:=public.stracker_invite('',b,'redeem',ticket||'{"Companies":["3"],"Alias":"Other"}');
 if r->>'Alias' is distinct from 'Luna' or r->>'Code' is distinct from s then raise exception 'redeem'; end if;
 begin
   perform public.stracker_invite('',c,'redeem',ticket);
   raise exception 'replay';
 exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 r:=public.stracker_v2(s,b,'read','',0,null);
 target:=jsonb_build_object('Target',r#>>'{Access,Me}');
 if not (r->'Fleet' ? '2') or r->'Fleet' ? '3' or not (r#>'{Access,Officers}' ? (target->>'Target')) then raise exception 'rights'; end if;
 r:=public.stracker_v2(s,b,'member','New name',0,null);
 if r->'Members'->>(target->>'Target') is distinct from 'New name' or not (r->'Fleet' ? '2') then raise exception 'rename'; end if;
 begin
   perform public.stracker_invite(s,b,'issue',opt);
   raise exception 'officer elevation';
 exception when others then if sqlerrm<>'access denied' then raise; end if; end;
 opt:=opt||'{"Officer":false}';
 begin
   perform public.stracker_invite(s,b,'issue',opt||'{"Companies":["3"]}');
   raise exception 'foreign FC';
 exception when others then if sqlerrm<>'access denied' then raise; end if; end;
 issued_reply:=public.stracker_invite(s,b,'issue',opt);
 perform public.stracker_invite(s,a,'revoke',jsonb_build_object('Id',issued_reply->'Id'));
 begin
   perform public.stracker_invite('',c,'redeem',issued_reply);
   raise exception 'revoked';
 exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 issued_reply:=public.stracker_invite(s,b,'issue',opt);
 perform public.stracker_v2(s,a,'revoke','2',0,target);
 begin
   perform public.stracker_invite('',c,'redeem',issued_reply);
   raise exception 'lost FC';
 exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 foreach r in array array['{"Hours":0}'::jsonb,'{"Hours":169}','{"Alias":"#"}'] loop
   begin
     perform public.stracker_invite(s,a,'issue',opt||r);
     raise exception 'invalid options accepted';
   exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 end loop;
end $$;
reset role;
do $$
declare s text:=repeat('1',64); a text:=repeat('A',64); issued_reply jsonb;
begin
 issued_reply:=public.stracker_invite(s,a,'issue','{"Alias":"Test","Companies":[],"Officer":false,"Hours":1}');
 update stracker_private.invites set expires=0 where id=(issued_reply->>'Id')::uuid;
 begin
   perform public.stracker_invite('',repeat('C',64),'redeem',issued_reply);
   raise exception 'expired';
 exception when others then if sqlerrm<>'invalid invitation' then raise; end if; end;
 if has_table_privilege('anon','stracker_private.invites','select') then raise exception 'public access'; end if;
end $$;
rollback;
