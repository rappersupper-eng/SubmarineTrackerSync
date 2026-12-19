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

# Use a separate synthetic team. Two clients start from the same revision.
import json
s='4'*64
a='5'*64
b='6'*64
other=hashlib.sha256((s+b).encode()).hexdigest()
setup=run(f"""set role anon;
select public.stracker_v2('{s}','{a}','create','Test',0,'{{"Alias":"First"}}');
select public.stracker_v2('{s}','{a}','share','2',0,'[{{"Id":2,"Rank":4,"Return":100}}]');
select public.stracker_v2('{s}','{b}','join','',0,'{{"Alias":"Second"}}');
select public.stracker_v2('{s}','{a}','approve','',0,'{{"Target":"{other}"}}');
select public.stracker_v2('{s}','{a}','grant','2',0,'{{"Target":"{other}"}}');""")
assert setup.returncode==0,setup.stderr
def capture(token):
    pages={str(i):{} for i in range(1,6)}
    pages['1' if token==a else '2']={'22500':2}
    barrier.wait()
    return run(f"""begin;
    set local role anon;
    select public.stracker_chest('{s}','{token}','capture_checked','2',0,
       jsonb_build_object('At',floor(extract(epoch from now())),'Evidence','{json.dumps(dict.fromkeys(pages, "manual"))}'::jsonb,'Pages','{json.dumps(pages)}'::jsonb))->>'Status';
    select pg_sleep(0.3);
    commit;""")
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(capture,[a,b]))
assert all(r.returncode==0 for r in results),[r.stderr for r in results]
assert sum('conflict' in r.stdout for r in results)==1
result=run(f"""set role anon;
select public.stracker_chest('{s}','{a}','inventory','',0,null)#>'{{Stock,2}}';""")
inventory=json.loads(result.stdout.strip().splitlines()[-1])
assert inventory['Revision']==1 and inventory['Complete']
assert sum(p['Items'].get('22500',0) for p in inventory['Pages'].values())==2
print('Concurrent chest capture OK')

# Reuse the separate chest test team. A losing request must re-read the archive.
promote=run(f"""set role anon;
select public.stracker_v2('{s}','{a}','promote','',0,'{{"Target":"{other}"}}');
select public.stracker_pay('{s}','{a}','pay_read','',0,null)#>'{{Ledger,Books,2,Preview}}';""")
assert promote.returncode==0,promote.stderr
quote=json.loads(promote.stdout.strip().splitlines()[-1])
assert quote["Net"]==16000
payload=json.dumps(dict(Fingerprint=quote['Fingerprint'],Prices=quote['Prices'],Confirm="yes"))
# End the connection with an uncommitted transaction, then verify rollback.
lost=run(f"""begin;
set local role anon;
select public.stracker_pay('{s}','{a}','pay_close','2',1,'{payload}') ->> 'Status';""")
assert lost.returncode==0 and 'closed' in lost.stdout
check=run(f"""set role anon;
select public.stracker_pay('{s}','{b}','pay_read','',0,null)#>'{{Ledger,Books,2,History}}';""")
assert check.returncode==0 and check.stdout.strip().endswith("[]")
print('Disconnected settlement rollback OK')
def close_sale(token):
    barrier.wait()
    return run(f"""begin;
    set local role anon;
    select public.stracker_pay('{s}','{token}','pay_close','2',1,'{payload}') ->> 'Status';
    select pg_sleep(0.3);
    commit;""")
with ThreadPoolExecutor(2) as pool:
    results=list(pool.map(close_sale,[a,b]))
assert all(r.returncode==0 for r in results),[r.stderr for r in results]
assert sum('closed' in r.stdout for r in results)==1
assert sum('changed' in r.stdout for r in results)==1
again=run(f"""set role anon;
select public.stracker_pay('{s}','{a}','pay_close','2',1,'{payload}');""")
document=json.loads(again.stdout.strip().splitlines()[-1])
assert document["Status"]=="changed" and len(document["Ledger"]["Books"]["2"]["History"])==1
assert document["Ledger"]["Mine"][0]["Amount"]==8000
print("Concurrent settlement and retry OK")
