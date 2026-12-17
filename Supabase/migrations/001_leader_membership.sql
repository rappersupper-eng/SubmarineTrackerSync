-- Existing teams keep their leader. Never infer leadership from display names.
alter table stracker_private.teams add column if not exists leader_member_id text;
do $migration$
begin
  if not exists (select 1 from pg_constraint where conrelid='stracker_private.teams'::regclass
                 and conname='leader_is_member') then
    alter table stracker_private.teams add constraint leader_is_member
      check (leader_member_id is null or members ? leader_member_id);
  end if;
end $migration$;
