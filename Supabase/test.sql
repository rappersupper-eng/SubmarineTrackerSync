-- Only in a disposable local database with roles anon, authenticated.
set role anon;
do $$
declare
 a text:=repeat('A',64); b text:=repeat('B',64);
 boats jsonb; r jsonb;
begin
 begin
 perform * from stracker_private.teams;
 raise exception 'table access';
 exception when insufficient_privilege then null; end;
 perform public.stracker_sync(a,'create','',0,null);
 perform public.stracker_sync(b,'create','',0,null);
 select jsonb_agg(jsonb_build_object('Id',i,'Rank',100,'Return',1900000000)) into boats from generate_series(1,4) i;
 for i in 2..11 loop
 r:=public.stracker_sync(a,'write',i::text,0,boats);
 assert r->>'Status'='ok';
 end loop;
 assert public.stracker_sync(a,'write','12',0,boats)->>'Status'='full';
 assert public.stracker_sync(b,'read','',0,null)->'Fleet'='{}';
 begin
 perform public.stracker_sync(a,'write','2',1,boats||boats);
 assert false;
 exception when raise_exception then null; end;
 boats:=jsonb_set(jsonb_set(boats,'{0,Rank}','101'),'{0,Return}','0');
 assert public.stracker_sync(a,'write','2',1,boats)->>'Status'='ok';
 assert public.stracker_sync(a,'write','2',1,boats-'0'::int)->>'Status'='conflict';
 boats:=jsonb_set(boats,'{0,Return}','1900000000');
 r:=public.stracker_sync(a,'write','2',2,'[{"Id":1,"Rank":90,"Return":0}]');
 assert r#>>'{Fleet,2,Rev}'='2';
 assert r#>>'{Fleet,2,Boats,0,Rank}'='101';
 assert r#>>'{Fleet,2,Boats,0,Return}'='1900000000';
 assert public.stracker_sync(a,'read','',0,null)->'Fleet'->'2'=jsonb_build_object('Rev',2,'Boats',boats);
 perform public.stracker_sync(a,'rename','Crew',0,null);
 r:=public.stracker_sync(a,'labels','2',2,'{"0":"True@Shiva","1":"Orca"}');
 assert r->>'TeamName'='Crew';
 assert r#>>'{Fleet,2,Labels,1}'='Orca';
 assert r#>>'{Fleet,2,Rev}'='2';
 assert public.stracker_sync(b,'read','',0,null)->>'TeamName'='';
 boats:=jsonb_set(boats,'{0,Rank}','102');
 r:=public.stracker_sync(a,'write','2',2,boats);
 assert r#>>'{Fleet,2,Labels,0}'='True@Shiva';
 assert r#>>'{Fleet,2,Boats,0,Rank}'='102';
 r:=public.stracker_sync(a,'member','Alex',0,jsonb_build_object('Token',repeat('C',64)));
 assert (select count(*) from jsonb_object_keys(r->'Members'))=1;
 r:=public.stracker_sync(a,'pickup','2',0,jsonb_build_object('Token',repeat('C',64),'Boat',1,'At',floor(extract(epoch from now()))));
 assert r#>>'{Fleet,2,Pickups,1,By}'='Alex';
 assert r#>>'{Fleet,2,Rev}'='3';
 assert r#>>'{Fleet,2,Boats,0,Return}'='1900000000';
 r:=public.stracker_sync(a,'write','2',3,'[{"Id":1,"Rank":99,"Return":2000000000}]');
 assert r#>>'{Fleet,2,Boats,0,Rank}'='102';
 assert r#>>'{Fleet,2,Boats,0,Return}'='2000000000';
 assert r#>>'{Fleet,2,Pickups,1,By}'='Alex';
 r:=public.stracker_sync(a,'pickup','2',0,jsonb_build_object('Token',repeat('C',64),'Boat',1,'At',floor(extract(epoch from now()))-100));
 assert (r#>>'{Fleet,2,Pickups,1,At}')::bigint=floor(extract(epoch from now()));
 assert public.stracker_sync(b,'read','',0,null)->'Members'='{}';
 r:=public.stracker_sync(a,'note',repeat('ä',100),0,jsonb_build_object('Token',repeat('C',64)));
 assert (select char_length(value) from jsonb_each_text(r->'Notes'))=100;
 begin
 perform public.stracker_sync(a,'note',repeat('a',101),0,jsonb_build_object('Token',repeat('C',64)));
 assert false;
 exception when raise_exception then null; end;
 begin
 perform public.stracker_sync(a,'note','forbidden',0,jsonb_build_object('Token',repeat('D',64)));
 assert false;
 exception when raise_exception then null; end;
 r:=public.stracker_sync(a,'note','Neu',0,jsonb_build_object('Token',repeat('C',64)));
 assert (select value from jsonb_each_text(r->'Notes'))='Neu';
 assert public.stracker_sync(b,'read','',0,null)->'Notes'='{}';
 r:=public.stracker_sync(a,'note','',0,jsonb_build_object('Token',repeat('C',64)));
 assert r->'Notes'='{}';
 perform public.stracker_sync(a,'note','Test',0,jsonb_build_object('Token',repeat('C',64)));
 r:=public.stracker_sync(a,'leave','',0,jsonb_build_object('Token',repeat('C',64)));
 assert r->'Members'='{}' and r->'Notes'='{}';
 raise notice 'TESTS OK';
end $$;
