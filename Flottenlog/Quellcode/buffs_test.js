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
assert.ok(buffPanel().includes('Veraltet')&&!buffPanel().includes('Kein Buff aktiv'))
b.At=0
assert.ok(buffPanel().includes('Noch keine'))
v.Options.BuffShow=false
assert.equal(buffPanel(),'')
`,{assert,location:{hash:'',search:'?mini'},Date:class extends Date{static now(){return 1700000000000}}})
