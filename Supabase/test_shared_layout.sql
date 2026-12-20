begin;
set local role anon;
do $$
declare s text:=repeat('1',64); a text:=repeat('2',64); b text:=repeat('3',64);
 target jsonb:=jsonb_build_object('Target',encode(sha256(convert_to(s||b,'UTF8')),'hex'));
 now_sec bigint:=floor(extract(epoch from now()));
 req jsonb:=jsonb_build_object('At',now_sec-5,'Pages','{"1":{"22500":2,"10155":99},"2":{},"3":{},"4":{},"5":{"10373:HQ":1}}'::jsonb);
 r jsonb;
 cfg jsonb:='{"UseRows":true,"FirstBox":4,"SecondBox":5,"Overflow":0,"Tabs":{},"Boundaries":[2,4,7],"LastRow":9,"RowOrder":[22503,22500,22501,22502]}';
begin
 perform public.stracker_v2(s,a,'create','Chest',0,'{"Alias":"A"}');
 perform public.stracker_v2(s,a,'share','2',0,'[{"Id":2,"Rank":4,"Return":100}]');


 req:='{"LootPages":{"2":[4,5],"3":[2]}}';
 perform public.stracker_chest(s,a,'capture_checked','2',0,jsonb_build_object('At',now_sec-6,
    'Pages','{"1":{"22500:HQ":3,"10155":9},"4":{"22500":2},"5":{"22507":1,"10373":7}}'::jsonb,
    'Evidence','{"1":"items","4":"items","5":"items"}'::jsonb));
 r:=public.stracker_chest(s,a,'layout','2',1,cfg);
 if r#>'{Stock,2,TeamPages}' is distinct from '[4,5]'::jsonb then raise exception 'team scope'; end if;
 perform public.stracker_v2(s,b,'join','',0,'{"Alias":"B"}');
 perform public.stracker_v2(s,a,'approve','',0,target);
 perform public.stracker_v2(s,a,'grant','2',0,target);
 r:=public.stracker_chest(s,b,'inventory','',0,null);
 if r#>'{Stock,2,TeamLayout}' is distinct from cfg then raise exception 'join'; end if;
 begin
   perform public.stracker_chest(s,b,'layout','2',2,cfg);
   raise exception 'member write';
 exception when others then if sqlerrm<>'access denied' then raise; end if; end;
 if public.stracker_chest(s,a,'layout','2',1,cfg)->>'Status' is distinct from 'conflict' then raise exception 'conflict'; end if;
 begin
   perform public.stracker_chest(s,a,'layout','2',2,cfg||'{"Enabled":true}');
   raise exception 'unsafe fields';
 exception when others then if sqlerrm<>'invalid layout' then raise; end if; end;
 r:=public.stracker_pay(s,a,'pay_read','',0,'{"LootPages":{"2":[1]}}');
 if r#>>'{Ledger,Books,2,Preview,Gross}' is distinct from '50500' or r#>>'{Stock,2,Pages,1,Items,10155}' is distinct from '9' then raise exception 'scope or material'; end if;
 req:=(r#>'{Ledger,Books,2,Preview}')||'{"Confirm":"yes"}'::jsonb;
 if public.stracker_pay(s,a,'pay_close','2',2,req)->>'Status' is distinct from 'closed' then raise exception 'close'; end if;
 perform public.stracker_chest(s,a,'capacity','2',2,'{"Count":3}');
 r:=public.stracker_pay(s,a,'pay_read','',0,null);
 if r#>'{Stock,2,TeamPages}' is distinct from '[]'::jsonb or r#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'incomplete' then raise exception 'locked tabs'; end if;
 r:=public.stracker_chest(s,a,'layout','2',3,cfg||'{"FirstBox":2,"SecondBox":0,"Overflow":3}');
 if r#>'{Stock,2,TeamPages}' is distinct from '[2,3]'::jsonb then raise exception 'overflow'; end if;
 r:=public.stracker_pay(s,a,'pay_read','',0,null);
 if r#>'{Ledger,Books,2,History,0,LootPages}' is distinct from '[4,5]'::jsonb then raise exception 'history'; end if;
end $$;
rollback;
