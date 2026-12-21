const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const code=fs.readFileSync(__dirname+'/app.js','utf8').split('document.onclick=')[0]
vm.runInNewContext(code+`
const t=now()
const b={Enabled:true,At:t,Slots:[{Name:'Test<',End:t+3600},{Name:'Zwei',End:t+600}]}
v={Options:{BuffLead:30,BuffShow:true},Buffs:{1:b,2:{Enabled:false}}}
fleet=[{id:'1',name:'True@Shiva',list:[{t:t-1},{t:t-2,picked:true}]},{id:'2',name:'Andere',list:[]}]
const html=buffPanel()
for(const x of ['True@Shiva · 1/4 Boote bereit','🟢 Test&#60;','🟠 Zwei','01:00:00'])assert.ok(html.includes(x),x)
assert.ok(!html.includes('Andere'))
b.Slots.pop()
assert.ok(buffPanel().includes('Kein Buff aktiv'))
b.At-=900
assert.ok(buffPanel().includes('Berechnet')&&buffPanel().includes('01:00:00')&&!buffPanel().includes('Kein Buff aktiv'))
b.At=t-14*3600
b.Stale=true
b.Slots=[{Name:'Kampfroutine-Bonus II',End:t+3661},{Name:'Längere Nahrungseffekte II',End:t+3664}]
for(const x of ['Kampfroutine-Bonus II','01:01:01','01:01:04','Berechnet'])assert.ok(buffPanel().includes(x),x)
b.Slots[0].End=t
assert.ok(buffPanel().includes('Abgelaufen')&&buffPanel().includes('01:01:04'))
b.Slots[1].End=t-901
b.Slots[0].End=t-900
assert.ok(!buffPanel().includes('Kampfroutine')&&buffPanel().includes('Keine aktuelle Messung'))
b.At=t+10
assert.ok(!buffPanel().includes('Abgelaufen'))
b.At=t
b.Stale=false
b.Slots=[{Name:'Neu',End:t+7200}]
assert.ok(buffPanel().includes('02:00:00')&&!buffPanel().includes('Berechnet'))
b.At=0
assert.ok(buffPanel().includes('Noch keine'))
admin=true
v.Session='a'.repeat(64)
b.Revision=8
const calls=[]
request=q=>calls.push(JSON.parse(JSON.stringify(q)))
assert.ok(buffSettings().includes('Aktivieren'))
actions[1]()
actions[0]()
assert.equal(calls[0].Session,v.Session)
assert.equal(calls[1].Session,v.Session)
assert.equal(calls[0].Action,'buff_set')
assert.equal(calls[0].Fc,'2')
assert.equal(calls[0].Rev,0)
assert.equal(calls[0].Data.Enabled,true)
assert.equal(calls[1].Fc,'1')
assert.equal(calls[1].Rev,8)
assert.equal(calls[1].Data.Enabled,false)
v.Options.BuffShow=false
assert.equal(buffPanel(),'')
`,{assert,location:{hash:'',search:'?mini'},Date:class extends Date{static now(){return 1700000000000}}})
