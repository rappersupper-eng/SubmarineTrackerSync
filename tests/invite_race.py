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
# Model an invitation created by the previous version before calling copy.
prepare=subprocess.run(['psql','-X','-qAt','-v','ON_ERROR_STOP=1'],input=f"""
update stracker_private.invites set copy_cipher=null where team=sha256(convert_to('{s}','UTF8'));
set role anon;
select public.stracker_invite('{s}','{a}','copy',public.stracker_invite('{s}','{a}','list',null)->'Invites'->0)->>'Ticket';
""",text=True,capture_output=True)
assert prepare.returncode==0,prepare.stderr
copy=prepare.stdout.strip()
assert len(copy)==64 and copy!=ticket
barrier=Barrier(2)
def redeem(pair):
    token,ticket=pair
    barrier.wait()
    return run(f"""begin;
select public.stracker_invite('','{token}','redeem','{{"Ticket":"{ticket}"}}')->>'Alias';
select pg_sleep(0.25);
commit;""")
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(redeem,[('6'*64,ticket),('7'*64,copy)]))
assert sum(r.returncode==0 and r.stdout.strip()=='Crew' for r in results)==1
assert sum('invalid invitation' in r.stderr for r in results)==1
assert run(f"select count(*) from jsonb_object_keys(public.stracker_v2('{s}','{a}','read','',0,null)->'Members');").stdout.strip()=='2'
print("Legacy and copied codes: exactly one concurrent admission")
