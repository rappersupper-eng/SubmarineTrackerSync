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
 req:=req||'{"Evidence":{"1":"items","2":"manual","3":"manual","4":"manual","5":"items"}}'::jsonb;
 r:=public.stracker_chest(s,a,'capture_checked','2',0,req);
 if r#>>'{Stock,2,Complete}' is distinct from 'true' then raise exception 'baseline';end if;
 r:=public.stracker_chest(s,a,'capture','2',1,jsonb_build_object('At',now_sec-4,'Pages','{"1":{},"2":{},"3":{},"4":{},"5":{}}'::jsonb));
 if r->>'Status' is distinct from 'upgrade' or r#>>'{Stock,2,Revision}' is distinct from '1' then raise exception 'old writer';end if;
 begin
  perform public.stracker_chest(s,a,'capture_checked','2',1,jsonb_build_object('At',now_sec-4,'Pages','{"5":{}}'::jsonb,'Evidence','{"5":"items"}'::jsonb));
  raise exception 'empty accepted';
 exception when raise_exception then if sqlerrm<>'unconfirmed page' then raise; end if; end;
 perform public.stracker_v2(s,a,'grant','2',0,target);
 req:=jsonb_build_object('At',now_sec-3,'Pages','{"2":{"22500":5}}'::jsonb,'Evidence','{"2":"items"}'::jsonb);
 r:=public.stracker_chest(s,b,'capture_checked','2',1,req);
 if r#>>'{Stock,2,Complete}' is distinct from 'false' or r#>>'{Stock,2,Pages,5,Items,10373:HQ}' is distinct from '1'
   or r#>>'{Stock,2,LastFull,Pages,1,Items,10155}' is distinct from '99' or r#>>'{Stock,2,Pages,1,Revision}' is distinct from '1'
   or r#>'{Stock,2,LastFull,Pages,2,Items}' is distinct from '{}'::jsonb then raise exception 'lost material'; end if;
 if public.stracker_chest(s,a,'capture_checked','2',1,req)->>'Status' is distinct from 'conflict' then raise exception 'collision';end if;
 r:=public.stracker_chest(s,b,'capture_checked','2',2,req||jsonb_build_object('At',now_sec-2));
 if r#>>'{Stock,2,LastFull,Pages,1,Items,10155}' is distinct from '99' or r#>'{Stock,2,LastFull,LastFull}' is not null then raise exception 'snapshot chain';end if;
 r:=public.stracker_pay(s,a,'pay_read','',0,null);
 if r#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'incomplete' then raise exception 'mixed values'; end if;
 r:=public.stracker_chest(s,a,'capture_checked','2',3,jsonb_build_object('At',now_sec,'Pages','{"1":{},"2":{"22500":5},"3":{},"4":{},"5":{}}'::jsonb,'Evidence','{"1":"manual","2":"items","3":"manual","4":"manual","5":"manual"}'::jsonb));
 if r#>>'{Stock,2,Complete}' is distinct from 'true' or r#>'{Stock,2,LastFull}' is not null or r#>'{Stock,2,Pages,5,Items}' is distinct from '{}'::jsonb then raise exception 'genuine empty';end if;
 raise notice 'CHECKED OK';
end $$;
rollback;
