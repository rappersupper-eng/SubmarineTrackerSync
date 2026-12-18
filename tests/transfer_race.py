"""Run only on a disposable PostgreSQL cluster after installation and migration 002."""
import hashlib
import subprocess
from concurrent.futures import ThreadPoolExecutor
from threading import Barrier

def run(sql):
    return subprocess.run(['psql','-X','-v','ON_ERROR_STOP=1','-At'],input=sql,text=True,capture_output=True)

secret='F'*64
leader='A'*64
def member(key):
    return hashlib.sha256((secret+key).encode()).hexdigest()

seed=f"select public.stracker_sync('{secret}','create','Legacy',0,null);"
for token in [leader,'B'*64,'C'*64]:
    seed+=f"""select public.stracker_sync('{secret}','member','Member',0,'{{"Token":"{token}"}}');"""
seed+=f"""update stracker_private.teams set leader_member_id='{member(leader)}'
where digest=sha256(convert_to('{secret}','UTF8'));
set role anon;
select public.stracker_v2('{secret}','{leader}','activate','',0,'{{"Confirm":"yes"}}')#>>'{{Access,Secured}}';"""
result=run(seed)
assert result.returncode==0 and result.stdout.strip().endswith("true"),result.stderr
barrier=Barrier(2)
def transfer(token):
    barrier.wait()
    return run(f"""begin;
    set local role anon;
    select public.stracker_v2('{secret}','{leader}','transfer','',0,'{{"Target":"{member(token)}","Confirm":"yes"}}');
    select pg_sleep(0.5);
    commit;""")
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(transfer,['B'*64,'C'*64]))
assert sum(r.returncode==0 for r in results)==1
assert sum('access denied' in r.stderr for r in results)==1
print('Concurrent transfer and legacy upgrade OK')
