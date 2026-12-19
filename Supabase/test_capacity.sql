begin;
set local role anon;
do $$
declare s text:=repeat('1',64); a text:=repeat('2',64); b text:=repeat('3',64);
 target jsonb:=jsonb_build_object('Target',encode(sha256(convert_to(s||b,'UTF8')),'hex'));
 now_sec bigint:=floor(extract(epoch from now()));
 req jsonb:=jsonb_build_object('At',now_sec-5,'Pages','{"1":{"22500":2,"10155":99},"2":{},"3":{},"4":{},"5":{"10373:HQ":1}}'::jsonb);
 r jsonb;
begin
 perform public.stracker_v2(s,a,'create','Chest',0,'{"Alias":"A"}');
 perform public.stracker_v2(s,a,'share','2',0,'[{"Id":2,"Rank":4,"Return":100}]');
 perform public.stracker_v2(s,b,'join','',0,'{"Alias":"B"}');
 perform public.stracker_v2(s,a,'approve','',0,target);

 perform public.stracker_v2(s,a,'grant','2',0,target);
 begin
   perform public.stracker_chest(s,b,'capacity','2',0,'{"Count":3}');
   raise exception 'non-manager accepted';
 exception when others then if sqlerrm<>'access denied' then raise; end if;
 end;
 r:=public.stracker_chest(s,a,'capture_checked','2',0,jsonb_build_object('At',now_sec-5,'Rank',7,
    'Pages','{"1":{"22500":2},"2":{},"3":{}}'::jsonb,
    'Evidence','{"1":"items","2":"manual","3":"manual"}'::jsonb));
 if r#>>'{Stock,2,PageCount}' is distinct from '3' then raise exception 'rank'; end if;
 r:=public.stracker_pay(s,a,'pay_read','',0,null);
 if r#>>'{Ledger,Books,2,Preview,Gross}' is distinct from '16000' then raise exception 'auto scope'; end if;
 r:=public.stracker_chest(s,a,'capacity','2',1,'{"Count":4}');
 if r#>>'{Stock,2,PageCount}' is distinct from '4' then raise exception 'manual'; end if;
 if public.stracker_chest(s,a,'capacity','2',1,'{"Count":5}')->>'Status' is distinct from 'conflict' then raise exception 'stale'; end if;
 r:=public.stracker_chest(s,a,'capacity','2',2,'{"Count":0}');
 if r#>>'{Stock,2,PageCount}' is distinct from '3' then raise exception 'reset'; end if;
 raise notice 'Capacity OK';
end $$;
rollback;
