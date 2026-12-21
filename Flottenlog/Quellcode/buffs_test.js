const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const code=fs.readFileSync(__dirname+'/app.js','utf8').split('document.onclick=')[0]
vm.runInNewContext(code+`
const t=now()
const b={Enabled:true,At:t,Slots:[{Name:'Test<',End:t+3600},{Name:'Zwei',End:t+600}]}
v={Options:{BuffLead:30,BuffShow:true},Buffs:{1:b,2:{Enabled:false}}}
fleet=[{id:'1',name:'True@Shiva',list:[{t:t-1},{t:t-2,picked:true}]},{id:'2',name:'Andere',list:[]}]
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

`,{assert,location:{hash:'',search:''},Date:class extends Date{static now(){return 1700000000000}}})
