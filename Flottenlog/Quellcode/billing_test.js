const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const code=fs.readFileSync(__dirname+'/app.js','utf8').split('function duration')[0]
vm.runInNewContext(code+`
const t=now()
v.Billing={'10':[4,5],'20':[2]}
const s={Revision:8,Complete:false,At:t,Pages:{1:{Items:{'22500:HQ':9,10155:500},At:t-90000,Revision:3,Member:'m'},4:{Items:{22500:2},At:t-9,Revision:7,Member:'m'},5:{Items:{22507:1,10373:99},At:t,Revision:8,Member:'m'}},Limits:{10155:999}}
const g={id:'10',s},q={LootPages:[4,5],Revision:8,Captured:t-9,Prices:prices,Counts:Object.fromEntries(entries(prices).map(([k])=>[k,k==='22500'?2:k==='22507'?1:0])),Gross:50500,Net:50000,Cost:500,Fingerprint:'x'.repeat(64),Shares:{x:{Amount:50000}}}
assert.ok(valid(q,g));assert.equal(inventory(s).ok,false);assert.equal(inventory(s).low.length,0)
assert.ok(!valid(q,{id:'20',s}));assert.ok(!valid({...q,LootPages:[5]},g));assert.ok(!valid({...q,Net:50500},g))
s.Pages[4].At=t-86401;assert.ok(!valid({...q,Captured:t-86401},g));assert.equal(stockSnapshot(g,t).value,q.Gross);assert.equal(saleInventory(g,t),null);s.Pages[4].At=t-9
s.Pages[4].Items['22500:HQ']=1;assert.ok(!valid(q,g));delete s.Pages[4].Items['22500:HQ']
delete s.Pages[5];assert.ok(!valid(q,g))
`,{location:{hash:'',search:''},assert})
console.log("Windows billing and material tests OK")
const dashboard=fs.readFileSync(__dirname+'/app.js','utf8').split('function mine()')[0]
vm.runInNewContext(dashboard+`
const t=now()
const tab=(Items,age=0)=>({Items,At:t-age,Member:'m',Revision:2})
v.Billing={10:[4,5],20:[2],30:[1]}
v.Data={Fleet:{10:{Labels:{0:'Alpha'}},20:{Labels:{0:'Beta'}},30:{Labels:{0:'Gamma'}}},Stock:{
10:{At:t,Revision:2,Complete:false,Pages:{1:tab({22500:100,10155:500},90000),4:tab({22500:345,22501:530,22502:338,22503:441},5),5:tab({22504:173,22505:157,22506:521,22507:242})}},
20:{At:t,Revision:2,Pages:{2:tab({22500:2}),5:tab({22500:20})}}}}
prepare()
assert.ok(home().includes('Alpha</button></td><td>0 / 0</td><td>–</td><td><span class="stock-fresh"'))
assert.ok(home().includes('49.783.500 Gil')&&home().includes('Teilsumme (2/3 FCs)'))
assert.ok(storage(fleet[0]).includes('Alpha · <span class="stock-fresh"')&&storage(fleet[0]).includes('49.767.500 Gil'))
assert.equal(fleet[0].inv.ok,false)
v.Data.Stock[30]={At:t,Revision:2,Pages:{1:tab({})}}
prepare()
assert.ok(!home().includes('Teilsumme')&&home().includes('0 Gil'))
v.Data.Stock[10].Pages[4].At=t-86401
prepare()
assert.ok(home().includes('49.767.500 Gil')&&home().includes('49.783.500 Gil'))
assert.equal(home().split('class="stock-old"').length-1,2)
assert.ok(storage(fleet[0]).includes('stock-old')&&storage(fleet[0]).includes('Fach 4 · '+date(t-86401))&&storage(fleet[0]).includes('Fach 5 · '+date(t)))
assert.ok(stockValue([fleet[0]],t-1).includes('stock-fresh'))
assert.ok(stockValue([fleet[0]],t).includes('stock-old'))
assert.equal(fleet[0].sale,null)
v.Data.Stock[10].Pages[4].At=t+60
prepare();assert.ok(!home().includes('49.767.500 Gil'))
const ancient={id:'40',s:{At:t-90000,Revision:2,PageCount:1,Pages:{1:tab({22500:3},90000)}}}
assert.equal(stockSnapshot(ancient,t).value,24000);assert.equal(saleInventory(ancient,t),null)
v.Data.Stock[10].Pages[4]=tab({'22500:HQ':1})
prepare();assert.equal(fleet[0].sale.value,null)
const short={PageCount:3,At:t,Revision:3,Pages:{1:tab({10155:1}),2:tab({}),3:tab({}),4:tab({10155:1000})},Limits:{10155:20}}
assert.ok(inventory(short).ok)
assert.equal(inventory(short).mat(10155),1)
assert.ok(inventory(short).low.includes(10155))
delete short.Pages[2]
assert.ok(!inventory(short).ok)
assert.equal(inventory(short).low.length,0)
`,{location:{hash:'',search:''},assert})
console.log('Overview, subtotal, expiry, HQ and stock display OK')
