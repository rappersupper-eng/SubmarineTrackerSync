begin;
set local role anon;
do $$
declare s text:=repeat('1',64); a text:=repeat('2',64); b text:=repeat('3',64);
 target jsonb:=jsonb_build_object('Target',encode(sha256(convert_to(s||b,'UTF8')),'hex'));
 t bigint:=floor(extract(epoch from now())); r jsonb;
 sample jsonb:=jsonb_build_object('At',t-3,'Slots',jsonb_build_array(jsonb_build_object('Id',5,'Name','Test','End',t+60)));
begin
 perform public.stracker_v2(s,a,'create','Buffs',0,'{"Alias":"A"}');
 perform public.stracker_v2(s,a,'share','2',0,'[{"Id":2,"Rank":4,"Return":100}]');
 perform public.stracker_v2(s,b,'join','',0,'{"Alias":"B"}');
 perform public.stracker_v2(s,a,'approve','',0,target);
 perform public.stracker_buffs(s,a,'buff_set','2',0,'{"Enabled":true}');
 r:=public.stracker_buffs(s,b,'buff_read','',0,null);
 if r->'Buffs' is distinct from '{}'::jsonb then raise exception 'leak'; end if;
 begin
   perform public.stracker_buffs(s,b,'buff_capture','2',1,sample);
   raise exception 'ungranted capture';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 perform public.stracker_v2(s,a,'grant','2',0,target);
 begin
   perform public.stracker_buffs(s,b,'buff_set','2',1,'{"Enabled":false}');
   raise exception 'member set';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 r:=public.stracker_buffs(s,b,'buff_capture','2',1,sample);
 if r#>>'{Buffs,2,Slots,0,Name}' is distinct from 'Test' or r#>>'{Buffs,2,Stale}' is distinct from 'false' then raise exception 'capture'; end if;
 r:=public.stracker_buffs(s,a,'buff_set','2',1,'{"Enabled":false}');
 if r->>'Status' is distinct from 'conflict' then raise exception 'revision'; end if;
 r:=public.stracker_buffs(s,a,'buff_set','2',2,'{"Enabled":false}');
 if r#>'{Buffs,2,Slots}' is not null then raise exception 'disabled data'; end if;
end $$;
rollback;
