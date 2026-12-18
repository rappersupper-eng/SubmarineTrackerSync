begin;
set local role anon;
do $$
declare s text:=repeat('A',64); a text:=repeat('B',64); b text:=repeat('C',64); c text:=repeat('D',64);
 x text:=encode(sha256(convert_to(s||a,'UTF8')),'hex'); y text:=encode(sha256(convert_to(s||b,'UTF8')),'hex'); z text:=encode(sha256(convert_to(s||c,'UTF8')),'hex');
 v jsonb:='[{"Id":2,"Rank":4,"Return":100}]'; r jsonb; target jsonb:=jsonb_build_object('Target',y,'Confirm','yes'); cmd text;
begin
 perform public.stracker_v2(s,a,'create','Team',0,'{"Alias":"A"}');
 perform public.stracker_v2(s,a,'share','2',0,v);
 perform public.stracker_v2(s,a,'share','3',0,v);
 perform public.stracker_v2(s,b,'join','',0,'{"Alias":"AB"}');
 perform public.stracker_v2(s,c,'join','',0,'{"Alias":"B"}');
 perform public.stracker_v2(s,a,'approve','',0,target);
 perform public.stracker_v2(s,a,'approve','',0,jsonb_build_object('Target',z));
 if public.stracker_v2(s,b,'read','',0,null)->'Fleet'<>'{}'::jsonb then raise exception 'default'; end if;
 perform public.stracker_v2(s,a,'grant','2',0,target);
 perform public.stracker_v2(s,a,'grant','3',0,target);
 perform public.stracker_v2(s,a,'promote','',0,target);
 perform public.stracker_v2(s,b,'grant','3',0,jsonb_build_object('Target',z));
 perform public.stracker_v2(s,a,'revoke','3',0,jsonb_build_object('Target',x));
 if public.stracker_v2(s,a,'read','',0,null)->'Fleet' ? '3' or
 not (public.stracker_v2(s,b,'read','',0,null)->'Fleet' ?& array['2','3']) or
 public.stracker_v2(s,c,'read','',0,null)->'Fleet' ? '2' then raise exception 'visibility'; end if;
 r:=public.stracker_condition(s,a,'condition','2',1,'{"2":12000}');
 if r#>>'{Fleet,2,Condition,2}' is distinct from '12000' or r->'Fleet' ? '3' then raise exception 'wear'; end if;
 r:=public.stracker_condition(s,a,'condition','2',2,'{"2":30000}');
 if r#>>'{Fleet,2,Condition,2}' is distinct from '30000' then raise exception 'repair'; end if;
 r:=public.stracker_condition(s,b,'condition','2',2,'{"2":0}');
 if r->>'Status'<>'conflict' then raise exception 'stale'; end if;
 begin perform public.stracker_condition(s,c,'condition','2',3,'{"2":1}'); raise exception 'access leak';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 begin perform public.stracker_condition(s,a,'condition','2',3,'{"2":30001}'); raise exception 'range';
 exception when raise_exception then if sqlerrm<>'invalid condition' then raise; end if; end;
 foreach cmd in array array['write','labels','pickup','rename','delete','transfer','approve','grant','legacy','self','leave'] loop
 begin
   if cmd='legacy' then perform public.stracker_sync(s,'read','',0,null);
   elsif cmd='self' then perform public.stracker_v2(s,b,'revoke','3',0,target);
   elsif cmd='leave' then perform public.stracker_v2(s,a,'leave','',0,null);
   else perform public.stracker_v2(s,c,cmd,'2',1,case when cmd='write' then v else target end); end if;
   raise exception 'unexpected success %',cmd;
 exception when raise_exception then
   if sqlerrm not in ('access denied','Update auf SubmarineTrackerSync 0.2.0 erforderlich') then raise; end if;
 end;
 end loop;
 perform public.stracker_v2(s,a,'revoke','3',0,target);
 begin perform public.stracker_v2(s,b,'grant','3',0,jsonb_build_object('Target',x)); raise exception 'outside scope';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 begin perform public.stracker_v2(s,b,'write','3',1,v); raise exception 'late write';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 perform public.stracker_v2(s,a,'transfer','',0,target);
 begin
 perform public.stracker_v2(s,a,'transfer','',0,jsonb_build_object('Target',z,'Confirm','yes'));
 raise exception 'stale transfer';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 r:=public.stracker_v2(s,b,'read','',0,null);
 if r#>>'{Access,Leader}'<>y or not (r#>'{Access,Officers}' ? x) then raise exception 'transfer'; end if;
 perform public.stracker_v2(s,c,'leave','',0,null);
 perform public.stracker_v2(s,c,'join','',0,'{"Alias":"Replacement"}');
 perform public.stracker_v2(s,b,'move','',0,jsonb_build_object('Target',z,'Confirm','yes'));
 if public.stracker_v2(s,c,'read','',0,null)#>>'{Access,Me}'<>y then raise exception 'move'; end if;
 begin perform public.stracker_v2(s,b,'read','',0,null); raise exception 'old device';
 exception when raise_exception then if sqlerrm<>'access denied' then raise; end if; end;
 perform public.stracker_v2(s,c,'delete','',0,target);
 raise notice 'ROLES OK';
end $$;
rollback;
