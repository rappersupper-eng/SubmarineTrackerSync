begin;
set local role anon;
do $$
declare
 s text:=repeat('7',64); a text:=repeat('8',64); b text:=repeat('9',64); c text:=repeat('A',64);
 x text:=encode(sha256(convert_to(s||a,'UTF8')),'hex');
 y text:=encode(sha256(convert_to(s||b,'UTF8')),'hex');
 z text:=encode(sha256(convert_to(s||c,'UTF8')),'hex');
 now_sec bigint:=floor(extract(epoch from clock_timestamp()));
 req jsonb:=jsonb_build_object('Evidence','{"1":"manual","2":"manual","3":"manual","4":"manual","5":"manual"}'::jsonb,'At',now_sec-10,'Pages','{"1":{"22500":1,"10155":500},"2":{},"3":{},"4":{},"5":{}}'::jsonb);
 v jsonb:='[{"Id":2,"Rank":4,"Return":100}]';
 r jsonb; p jsonb; actions jsonb; row_id text; t text; expected bigint;
begin
 perform public.stracker_v2(s,a,'create','Pay',0,'{"Alias":"A"}');
 perform public.stracker_v2(s,a,'share','2',0,v);
 perform public.stracker_v2(s,a,'share','3',0,v);
 perform public.stracker_v2(s,b,'join','',0,'{"Alias":"B"}');
 perform public.stracker_v2(s,c,'join','',0,'{"Alias":"C"}');
 perform public.stracker_v2(s,a,'approve','',0,jsonb_build_object('Target',y));
 perform public.stracker_v2(s,a,'approve','',0,jsonb_build_object('Target',z));
 perform public.stracker_v2(s,a,'grant','2',0,jsonb_build_object('Target',y));
 perform public.stracker_v2(s,a,'grant','3',0,jsonb_build_object('Target',y));
 perform public.stracker_v2(s,a,'grant','3',0,jsonb_build_object('Target',z));
 perform public.stracker_v2(s,a,'promote','',0,jsonb_build_object('Target',y));
 perform public.stracker_v2(s,a,'revoke','3',0,jsonb_build_object('Target',x));
 foreach row_id in array array['2','3'] loop
   perform public.stracker_chest(s,b,'capture_checked',row_id,0,req);
   r:=public.stracker_pay(s,b,'pay_cost',row_id,0,jsonb_build_object('Mode','fixed','Value',case when row_id='2' then 7000 else 7400 end));
   p:=r#>array['Ledger','Books',row_id,'Preview'];
   actions:=p||'{"Confirm":"yes"}'::jsonb;
   if row_id='2' then
     perform public.stracker_v2(s,a,'grant','2',0,jsonb_build_object('Target',z));
     if public.stracker_pay(s,b,'pay_close','2',1,actions)->>'Status' is distinct from 'changed' then raise exception 'stale recipients'; end if;
     perform public.stracker_v2(s,a,'revoke','2',0,jsonb_build_object('Target',z));
   end if;
   r:=public.stracker_pay(s,b,'pay_close',row_id,1,actions);
   if r->>'Status' is distinct from 'closed' then raise exception 'close %',r->>'Status'; end if;
   if public.stracker_pay(s,b,'pay_close',row_id,1,actions)->>'Status' is distinct from 'changed' then raise exception 'double close'; end if;
 end loop;
 foreach t in array array[a,b,c] loop
   r:=public.stracker_pay(s,t,'pay_read','',0,null);
   select sum((value->>'Amount')::bigint) into expected from jsonb_array_elements(r#>'{Ledger,Mine}');
   if expected is distinct from (case when t=a then 500 when t=b then 800 else 300 end) then raise exception 'payout %',expected; end if;
 end loop;
 if r#>'{Ledger,Books}' is distinct from '{}'::jsonb then raise exception 'other shares'; end if;
 begin perform public.stracker_pay(s,c,'pay_paid','3',1,jsonb_build_object('Target',z,'Confirm','yes'));
 raise exception 'member paid'; exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 perform public.stracker_v2(s,a,'revoke','3',0,jsonb_build_object('Target',z));
 perform public.stracker_v2(s,c,'member','New',0,null);
 r:=public.stracker_pay(s,c,'pay_read','',0,null);
 if r#>>'{Ledger,Mine,0,Amount}' is distinct from '300' then raise exception 'lost personal claim'; end if;
 r:=public.stracker_pay(s,b,'pay_paid','3',1,jsonb_build_object('Target',z,'Confirm','yes'));
 if r#>>array['Ledger','Books','3','History','0','Shares',z,'Name'] is distinct from 'C'
    or r#>>array['Ledger','Books','3','History','0','Payments',z,'By'] is distinct from y then raise exception 'archive'; end if;
 if public.stracker_pay(s,b,'pay_paid','3',1,jsonb_build_object('Target',z,'Confirm','yes'))->>'Status'<>'changed' then raise exception 'repeat payment'; end if;
 begin perform public.stracker_v2(s,a,'delete','',0,'{"Confirm":"yes"}'); raise exception 'lost debt';
 exception when raise_exception then if sqlerrm<>'unsettled claims' then raise; end if; end;
 perform public.stracker_chest(s,b,'capture_checked','2',1,jsonb_build_object('Evidence','{"1":"manual","2":"manual","3":"manual","4":"manual","5":"manual"}'::jsonb,'At',now_sec+1,'Pages','{"1":{}}'::jsonb));
 r:=public.stracker_pay(s,b,'pay_read','',0,null);
 if r#>>'{Ledger,Books,2,Held}' is distinct from '1' or r#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'incomplete' then raise exception 'partial'; end if;
 perform public.stracker_chest(s,b,'capture_checked','2',2,req||jsonb_build_object('Evidence','{"1":"manual","2":"manual","3":"manual","4":"manual","5":"manual"}'::jsonb,'At',now_sec+2));
 actions:='{"Held":1,"Reason":"Old sale verified","Confirm":"yes"}';
 begin perform public.stracker_pay(s,b,'pay_resolve','2',3,actions); raise exception 'officer override';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 r:=public.stracker_pay(s,a,'pay_resolve','2',3,actions);
 if r->>'Status' is distinct from 'resolved' or r#>>'{Ledger,Books,2,History,0,Reason}' is distinct from 'Old sale verified' then raise exception 'resolve'; end if;
 perform public.stracker_chest(s,b,'capture_checked','3',1,jsonb_build_object('Evidence','{"1":"manual","2":"manual","3":"manual","4":"manual","5":"manual"}'::jsonb,'At',now_sec+2,'Pages','{"1":{"10155":5},"2":{},"3":{},"4":{},"5":{}}'::jsonb));
 r:=public.stracker_pay(s,b,'pay_read','',0,null);
 if r#>>'{Ledger,Books,3,Held}' is not null or r#>>'{Ledger,Books,3,History,0,ClearedBy}' is distinct from y or
    r#>'{Ledger,Mine,0,Payment}' is distinct from 'null'::jsonb then raise exception 'clear'; end if;
 perform public.stracker_v2(s,a,'grant','2',0,jsonb_build_object('Target',z));
 r:=public.stracker_pay(s,a,'pay_cost','2',1,'{"Mode":"percent","Value":3333}');
 p:=r#>'{Ledger,Books,2,Preview}';
 if p->>'Cost' is distinct from '2666' or p->>'Net' is distinct from '5334' then raise exception 'floor'; end if;
 r:=public.stracker_pay(s,a,'pay_cost','2',2,'{"Mode":"off","Value":0}');
 if public.stracker_pay(s,a,'pay_close','2',3,p||'{"Confirm":"yes"}'::jsonb)->>'Status'<>'changed' then raise exception 'old costs'; end if;
 p:=r#>'{Ledger,Books,2,Preview}';
 if p#>>array['Shares',least(x,y,z),'Amount'] is distinct from '2667' or p#>>array['Shares',greatest(x,y,z),'Amount'] is distinct from '2666' then raise exception 'fixed remainder'; end if;
 r:=public.stracker_pay(s,a,'pay_cost','2',3,'{"Mode":"fixed","Value":9000}');
 if r#>>'{Ledger,Books,2,Preview,Error}' is distinct from 'cost' then raise exception 'negative'; end if;
 raise notice 'PAY OK';
end $$;
rollback;
