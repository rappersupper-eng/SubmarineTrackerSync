"""Use only on a disposable migrated database."""
import subprocess, hashlib, json
from concurrent.futures import ThreadPoolExecutor
from threading import Barrier

def run(sql,ok=True):
    p=subprocess.run(['psql','-XAtq','-v','ON_ERROR_STOP=1'],input=sql,text=True,capture_output=True)
    assert (p.returncode==0)==ok,p.stderr
    return p.stdout.strip() if ok else p.stderr

s,a,b='7'*64,'8'*64,'9'*64
target=json.dumps(dict(Target=hashlib.sha256((s+b).encode()).hexdigest()))
run(f"""set role anon;
select public.stracker_v2('{s}','{a}','create','Test',0,'{{"Alias":"Alice"}}');
select public.stracker_v2('{s}','{a}','share','22',0,'[{{"Id":2,"Rank":4,"Return":100}}]');
select public.stracker_v2('{s}','{b}','join','',0,'{{"Alias":"Bob"}}');
select public.stracker_v2('{s}','{a}','approve','',0,'{target}');""")

def lease(i,act='start',ticket=None,ok=True):
    token=(a,b)[i]
    payload=json.dumps(dict(Ticket=ticket or str(i)*32))
    return run(f"set role anon; select public.stracker_lease('{s}','{token}','lease_{act}','22',0,'{payload}')->>'Status';",ok)
assert 'access denied' in lease(1,ok=False)
run(f"set role anon; select public.stracker_v2('{s}','{a}','grant','22',0,'{target}');")
barrier=Barrier(2)
def start(i):
    barrier.wait()
    return lease(i)
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(start,[0,1]))
assert sorted(results)==['busy','ok'],results
i=results.index('ok')
assert lease(i,'extend')=='ok'
assert lease(i,'start','c'*32)=='busy'
assert lease(1-i,'finish',str(i)*32)=='busy'
assert lease(i,'finish','d'*32)=='busy'
assert lease(1-i)=='busy'
run(f"update stracker_private.automation_lease set expires=clock_timestamp() where team=sha256(convert_to('{s}','UTF8'));")
assert lease(i,'extend')=='busy'
assert lease(1-i)=='ok'
assert lease(i,'finish')=='busy'
assert lease(1-i,'finish')=='ok'
assert lease(i)=='ok'
print('Lease race, same account, rights, expiry and stale release OK')
