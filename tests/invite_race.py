"""Disposable PostgreSQL 17 test only. Race two devices for one membership."""
import subprocess
from concurrent.futures import ThreadPoolExecutor
from threading import Barrier

def run(sql):
    return subprocess.run(['psql','-X','-qAt','-v','ON_ERROR_STOP=1'],input='set role anon;'+sql,text=True,capture_output=True)

s='9'*64
a='8'*64
seed=run(f"""select public.stracker_v2('{s}','{a}','create','Race',0,'{{"Alias":"Lead"}}');
select public.stracker_invite('{s}','{a}','issue','{{"Alias":"Crew","Companies":[],"Officer":false,"Hours":1}}')->>'Ticket';""")
assert seed.returncode==0,seed.stderr
ticket=seed.stdout.strip().splitlines()[-1]
barrier=Barrier(2)
def redeem(token):
    barrier.wait()
    return run(f"""begin;
select public.stracker_invite('','{token}','redeem','{{"Ticket":"{ticket}"}}')->>'Alias';
select pg_sleep(0.25);
commit;""")
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(redeem,['6'*64,'7'*64]))
assert sum(r.returncode==0 and r.stdout.strip()=='Crew' for r in results)==1
assert sum('invalid invitation' in r.stderr for r in results)==1
assert run(f"select count(*) from jsonb_object_keys(public.stracker_v2('{s}','{a}','read','',0,null)->'Members');").stdout.strip()=='2'
print("One invitation: exactly one concurrent admission")
