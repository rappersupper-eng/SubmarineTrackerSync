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

 req:='{"LootPages":{"2":[4,5],"3":[2]}}';
 perform public.stracker_chest(s,a,'capture_checked','2',0,jsonb_build_object('At',now_sec-6,
    'Pages','{"1":{"22500:HQ":3,"10155":9},"4":{"22500":2},"5":{"22507":1,"10373":7}}'::jsonb,
    'Evidence','{"1":"items","4":"items","5":"items"}'::jsonb));
 r:=public.stracker_pay(s,a,'pay_read','',0,req);
 if r#>>'{Ledger,Books,2,Preview,Gross}' is distinct from '50500' or r#>>'{Stock,2,Complete}' is distinct from 'false'
    or r#>>'{Stock,2,Pages,1,Items,10155}' is distinct from '9' then raise exception 'scope or material'; end if;
 if public.stracker_pay(s,a,'pay_read','',0,null)#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'incomplete'
    then raise exception 'legacy'; end if;
 if public.stracker_pay(s,a,'pay_read','',0,'{"LootPages":{"2":[4,4]}}')#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'incomplete'
    then raise exception 'duplicate'; end if;
 if public.stracker_pay(s,a,'pay_read','',0,'{"LootPages":{"2":[3,4]}}')#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'incomplete'
    then raise exception 'missing'; end if;
 req:=req||((r#>'{Ledger,Books,2,Preview}')-'LootPages')||'{"Confirm":"yes"}'::jsonb;
 if public.stracker_pay(s,a,'pay_close','2',1,req||'{"LootPages":{"2":[4]}}') ->>'Status' is distinct from 'changed' then raise exception 'changed scope'; end if;
 if public.stracker_pay(s,a,'pay_close','2',1,req)->>'Status' is distinct from 'closed' then raise exception 'scope close'; end if;
 perform public.stracker_chest(s,a,'capture_checked','2',1,jsonb_build_object('At',now_sec+2,
    'Pages','{"4":{}}'::jsonb,'Evidence','{"4":"manual"}'::jsonb));
 if public.stracker_pay(s,a,'pay_read','',0,req)#>>'{Ledger,Books,2,Held}' is distinct from '1' then raise exception 'early clear'; end if;
 perform public.stracker_chest(s,a,'capture_checked','2',2,jsonb_build_object('At',now_sec+3,
    'Pages','{"4":{},"5":{"10373":1}}'::jsonb,'Evidence','{"4":"manual","5":"items"}'::jsonb));
 if public.stracker_pay(s,a,'pay_read','',0,req)#>>'{Ledger,Books,2,Held}' is not null then raise exception 'scoped clear'; end if;
 raise notice 'Scoped billing OK';
end $$;
rollback;
