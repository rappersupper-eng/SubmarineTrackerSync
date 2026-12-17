-- Disposable PostgreSQL instance only. Run after the current installation script.
begin;
insert into stracker_private.teams(digest,members,member_notes,fleet,leader_member_id)
values (sha256('fixture'::bytea),'{"one":"Test"}','{"one":"note"}',
'{"2":{"Boats":[{"Id":4,"Rank":90,"Return":123}],"Pickups":{"4":{"At":123,"By":"Test"}}}}','one');
create temporary table before_upgrade as select digest,members,member_notes,fleet,leader_member_id from stracker_private.teams;
\ir migrations/001_leader_membership.sql
do $$
begin
 if exists (select * from before_upgrade except select digest,members,member_notes,fleet,leader_member_id from stracker_private.teams)
 then raise exception 'upgrade changed team data'; end if;
 begin
   update stracker_private.teams set leader_member_id='missing' where digest=sha256('fixture'::bytea);
   raise exception 'unknown leader accepted';
 exception when check_violation then null; end;
end $$;
rollback;
