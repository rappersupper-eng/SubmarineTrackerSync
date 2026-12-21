'use strict'
const $=q=>document.querySelector(q),esc=x=>String(x??'').replace(/[<>&"']/g,c=>'&#'+c.charCodeAt(0)+';'),entries=x=>Object.entries(x||{}),values=x=>Object.values(x||{}),now=()=>Math.floor(Date.now()/1000),fmt=x=>x.toLocaleString('de-DE'),gil=x=>x==null?'–':fmt(x)+' Gil',date=x=>x?new Date(x*1000).toLocaleString('de-DE',{dateStyle:'short',timeStyle:'short'}):'–',sum=(a,f)=>a.reduce((s,x)=>s+f(x),0)
const token=location.hash.slice(1),mini=location.search==='?mini',pages=['Übersicht','U-Boote','Lager','Abrechnung','Statistik','Team','Einstellungen'],icons=['M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z','M2 12h5l3-4h5l2 4h5q-9 13-20 0M12 8V4h3M3 20h18','M3 7l9-5 9 5v10l-9 5-9-5zM3 7l9 5 9-5M12 12v10','M3 5h18v14H3zM3 9h18M7 15h4','M4 20V9M12 20V4M20 20v-7','M4 21q0-12 12-6l2 6M6 7a4 4 0 1 0 8 0 4 4 0 1 0-8 0M18 5q5 3 0 6M19 14l3 5','M4 6h16M4 12h16M4 18h16M8 4v4M16 10v4M10 16v4']
let v={},d={},a={},fleet=[],boats=[],admin,boss,page=0,fc='',sort='time',period=30,actions=[],busy=false,timer,dirty=false,miniWin
const prices={22500:8000,22501:9000,22502:10000,22503:13000,22504:27000,22505:28500,22506:30000,22507:34500}
function inventory(s={},at=now()){
const n=s.PageCount??5,open=[1,2,3,4,5].slice(0,n)
const p=s.Pages||{},ok=(n===5?!!s.Complete&&Object.keys(p).length===5:[1,3,4].includes(n)&&p[1]?.Revision<=s.Revision)&&s.At>0&&at-s.At>=-5&&at-s.At<=86400&&p[1]?.Revision>0&&!!p[1].Member&&open.every(i=>p[i]?.At===s.At&&!!p[i].Items&&p[i].Member===p[1].Member&&p[i].Revision===p[1].Revision)
const count=id=>sum(open,i=>p[i]?.Items?.[id]||0),mat=id=>count(id)+count(id+':HQ')
return {ok,count,mat,value:ok&&!entries(prices).some(([i])=>count(i+':HQ'))?sum(entries(prices),([i,n])=>n*count(i)):null,low:[10155,10373].filter(i=>ok&&mat(i)<s.Limits?.[i])}
}
function saleInventory(g,at=now()){
const scope=v.Billing?.[g.id],s=g.s
if(scope==null)return {...inventory(s,at),captured:s.At}
if(!Array.isArray(scope)||!scope.length||!scope.every((n,i)=>Number.isInteger(n)&&n>=1&&n<=5&&(!i||n>scope[i-1])))return null
const selected=scope.map(n=>s.Pages?.[n])
if(!selected.every(p=>p?.Items&&p.Member&&p.Revision>0&&p.Revision<=s.Revision&&p.At>0&&at-p.At>=-5&&at-p.At<=86400))return null
const count=id=>sum(selected,x=>x.Items[id]||0)
return {captured:Math.min(...selected.map(p=>p.At)),count,value:entries(prices).some(([i])=>count(i+':HQ'))?null:sum(entries(prices),([i,n])=>n*count(i))}
}
function valid(q,g){
const sale=saleInventory(g)
return !!(q&&!q.Error&&sale&&JSON.stringify(q.LootPages)===JSON.stringify(v.Billing?.[g.id])&&q.Revision===g.s.Revision&&q.Captured===sale.captured&&q.Gross>0&&q.Gross===sale.value&&q.Net===q.Gross-q.Cost&&q.Net>=0&&q.Cost>=0&&q.Fingerprint?.length===64&&entries(prices).every(([i,n])=>q.Prices?.[i]===n&&q.Counts?.[i]===sale.count(i))&&values(q.Shares).length&&values(q.Shares).every(x=>x.Amount>=0)&&sum(values(q.Shares),x=>x.Amount)===q.Net)
}
function duration(x){return [Math.floor(x/3600),Math.floor(x%3600/60),x%60].map(n=>String(n).padStart(2,'0')).join(':')}
function countdown(b){return b.picked?'Abgeholt':!b.t?'Im Hafen':`<span data-t="${b.t}"></span>`}
function tick(refresh=true){
if(mini&&$('#buffs'))$('#buffs').innerHTML=buffPanel()
if(refresh&&!dirty&&v.Data&&((!mini&&page===0&&boats.some(b=>!b.picked&&b.t&&!b.ready&&b.t<=now()))||
 fleet.some(g=>g.inv.ok&&now()-g.s.At>86400||g.sale?.value!=null&&now()-g.sale.captured>86400))){render();return}
document.querySelectorAll('[data-t]').forEach(x=>{let t=x.dataset.t-now();x.textContent=t>0?duration(t):'Abholbereit';x.className=t>0?'':'good'})
document.querySelectorAll('[data-start]').forEach(x=>{let s=+x.dataset.start,t=+x.dataset.end;x.style.width=Math.max(0,Math.min(100,(now()-s)*100/Math.max(1,t-s)))+'%'})
}
function btn(label,fn,cls=''){return `<button class="${cls}" data-n="${actions.push(fn)-1}">${esc(label)}</button>`}
function panel(title,body,cls=''){return `<section class="${cls}"><h2>${esc(title)}</h2>${body}</section>`}
function tile(k,x){return `<div class="tile"><small>${esc(k)}</small><b>${esc(x)}</b></div>`}
function grid(...x){return '<div class="grid">'+x.join('')+'</div>'}
function table(cols,rows){return rows.length?'<table><thead><tr>'+cols.map(c=>'<th>'+c+'</th>').join('')+'</tr></thead><tbody>'+rows.map(r=>'<tr>'+r.map(c=>'<td>'+c+'</td>').join('')+'</tr>').join('')+'</tbody></table>':'<p>Keine Einträge vorhanden.</p>'}
function row(x,y){return `<div class="row"><b>${x}</b>${y}</div>`}
function info(msg){$('output').hidden=false;$('output').textContent=msg;clearTimeout(timer);timer=setTimeout(()=>$('output').hidden=true,5500)}
function prepare(){
d=v.Data||{};a=d.Access||{};boss=!!a.Me&&a.Leader===a.Me;admin=boss||!!a.Officers?.[a.Me]
fleet=entries(d.Fleet).map(([id,g])=>{
let s=d.Stock?.[id]||{},name=g.Labels?.[0]||'FC '+id
const inv=inventory(s),sale=v.Billing?.[id]==null?{...inv,captured:s.At}:saleInventory({id,s})
return {id,name,s,sale,inv,book:d.Ledger?.Books?.[id],list:(g.Boats||[]).map((b,j)=>{
let t=b.Return,p=g.Pickups?.[b.Id],raw=g.Condition?.[b.Id],picked=!!t&&p?.At>=t
return {id,name,label:g.Labels?.[b.Id]||'Boot '+(j+1),t,p,picked,level:b.Rank,ready:!!t&&!picked&&t<=now(),wear:raw!=null&&raw>=0&&raw<=30000?fmt(Math.round(raw/3)/100)+' %':'–',start:v.Starts?.[id+'/'+b.Id+'/'+t]}
})}
}).sort((x,y)=>x.name.localeCompare(y.name))
if(!fleet.some(g=>g.id===fc))fc=''
boats=fleet.flatMap(g=>g.list).sort((x,y)=>(!x.t||x.picked?Infinity:x.t)-(!y.t||y.picked?Infinity:y.t))
}
function warnings(){return fleet.map(g=>g.inv.low.map(i=>`<p class="warn">${esc(g.name)} · ${i===10155?'Treibstoff':'Reparaturmaterial'}　${g.inv.mat(i)} / ${g.s.Limits[i]}</p>`).join('')).join('')}
function home(){
const known=fleet.filter(g=>g.sale?.value!=null)
const caption=known.length&&known.length<fleet.length?'Lagerwert · Teilsumme ('+known.length+'/'+fleet.length+' FCs)':'Lagerwert'
let next=boats.find(b=>!b.picked&&b.t>now()),mine=d.Ledger?.Mine||[]
return grid(tile('U-Boote',boats.length),tile('Abholbereit',boats.filter(b=>b.ready).length),tile(caption,known.length?gil(sum(known,g=>g.sale.value)):'Unvollständig'),tile('Für mich offen',gil(sum(mine.filter(x=>!x.Payment),x=>x.Amount))))+
(next?panel('Nächste Rückkehr',`<div class="spread"><b>${esc(next.label)} <small> / ${esc(next.name)}</small></b><b><em>${countdown(next)}</em></b></div><p>${date(next.t)} · ${boats.filter(b=>!b.picked&&b.t>now()&&b.t<=now()+86400).length} innerhalb von 24 Stunden</p>`,'hero'):'')+
(warnings()?panel('Material nachfüllen',warnings()):'')+
panel('Freie Gesellschaften',table(['Gesellschaft','Bereit','Nächste Rückkehr','Lagerwert'],fleet.map(g=>{let n=boats.find(b=>b.id===g.id&&!b.picked&&b.t>now());return [btn(g.name,()=>{fc=g.id;go(1)}),g.list.filter(b=>b.ready).length+' / '+g.list.length,n?countdown(n):'–',gil(g.sale?.value)]})))
}
function selector(){return `<div class="line" style="margin-bottom:16px"><select id="fc"><option value="">Alle FCs</option>${fleet.map(g=>`<option value="${esc(g.id)}" ${fc===g.id?'selected':''}>${esc(g.name)}</option>`).join('')}</select>`}
function ships(){
let list=boats.filter(b=>!fc||fc===b.id)
if(sort==='name')list.sort((x,y)=>x.label.localeCompare(y.label))
return selector()+btn(sort==='time'?'Nach Name sortieren':'Nach Rückkehr sortieren',()=>{sort=sort==='time'?'name':'time';render()})+'</div>'+panel('Fahrten',table(['U-Boot','FC','Lv.','Zustand','Fortschritt','Rückkehr','Melder'],list.map(b=>[esc(b.label),esc(b.name),b.level,b.wear,b.start&&!b.picked?`<div class="bar" title="Seit erster Sichtung in der App"><i data-start="${b.start}" data-end="${b.t}"></i></div>`:'–',countdown(b)+`<br><small>${date(b.t)}</small>`,esc(b.p?.By||'–')]))+'<p>Fortschritt seit erster Sichtung im laufenden Programm. Zustand des schwächsten Bauteils.</p>')
}
function change(action,Fc,Rev,Data,msg){if(confirm(msg))request({Action:action,Fc,Rev,Data,Session:v.Session})}
function askNum(msg,x,max){let s=prompt(msg,x);if(s===null)return null;if(!/^\d+$/.test(s)||+s>max){info('Ungültiger Wert');return null}return +s}
function storage(g){
let {s,id,name}=g
const cap=s.PageCount??5,manual=s.ManualPages||0
const mode=manual?'Manuell':s.DetectedPages?'Automatisch':'Automatisch · Rang ausstehend'
const controls=row('Freigeschaltete Fächer · '+esc(cap)+' · '+mode,admin?btn('Fachverwaltung',()=>{
const Count=askNum('Freigeschaltete Fächer für '+name+' · 1, 3, 4 oder 5. Für automatische Erkennung 0 eingeben.',manual,5)
if(Count===null||Count===manual)return
if(Count===2)return info('Zulässig sind 0, 1, 3, 4 und 5.')
change('capacity',id,s.Revision||0,{Count},name+' · '+(Count?Count+' Fächer':'Automatische Erkennung')+' für das Team übernehmen?')
}):'')+(manual&&s.DetectedPages&&manual!==s.DetectedPages?'<p class="warn">FC-Rang ergibt '+esc(s.DetectedPages)+' Fächer. Auswahl prüfen.</p>':'')
let inv=g.inv,old=cap<5?s:s.Complete?s:s.LastFull
let prior=old&&old.At<=now()+5?inventory(old,old.At):null
let display=inv.ok?inv:prior?.ok?prior:null
let state=inv.ok?'Aktuell · '+cap+'/'+cap+' Fächer bestätigt':!display?'Unbekannt · keine vollständige Erfassung':(now()-old.At>86400?'Veraltet':'Gespeichert')+' · letzter vollständiger Stand vom '+date(old.At)
let pages='<details><summary>Fachdetails</summary>'+table(['Fach','Zuletzt erfasst','Treibstoff','Kits'],[1,2,3,4,5].map(i=>{if(i>cap)return [i,'Gesperrt','–','–'];let p=s.Pages?.[i],n=id=>p?(p.Items?.[id]||0)+(p.Items?.[id+':HQ']||0):'–';return [i,date(p?.At),n(10155),n(10373)]}))+'</details>'
const tabs=v.Billing?.[id]?.join(', ')??'1–5'
return panel(name+' · '+gil(g.sale?.value),controls+`<p>Abrechnungsfächer · ${s.LayoutVersion?'Teamregel':'lokal'} · ${esc(tabs||'Zuordnung prüfen')}</p><p>Material · ${state}</p>${pages}`+table(['Material','Bestand','Minimum'],[10155,10373].map(i=>[i===10155?'Treibstoff':'Reparaturmaterial',display?display.mat(i)+(inv.ok?'':' (alter Stand)'):'–',s.Limits?.[i]||0]))+(admin?btn('Mindestbestand ändern',()=>{
let f=askNum('Treibstoff',s.Limits?.[10155]||0,999999);if(f==null)return
let r=askNum('Reparaturmaterial',s.Limits?.[10373]||0,999999);if(r!=null)change('limits',id,s.Revision||0,{10155:f,10373:r},name+' · Mindestbestände speichern?')
}):'')+(g.sale?.captured&&now()-g.sale.captured<=86400&&g.sale.captured<=now()+5&&(v.Billing?.[id]!=null||inv.ok)?'<details><summary>Beute nach Gegenstands-ID</summary>'+table(['ID','Anzahl','HQ','Stückpreis'],entries(prices).map(([i,n])=>[i,g.sale.count(i),g.sale.count(i+':HQ'),gil(n)]))+'</details>':''))
}
function pay(g){
if(!g.book)return ''
let {id,name,s,book:{Policy:p,Preview:q,Held,History:h}}=g
const scope=v.Billing?.[id],tabs=scope==null?'1–5 (keine Loot-Regeln)':scope.length?scope.join(', '):'keine gültige Zuordnung'
let policy=p.Mode==='off'?'Aus':p.Mode==='fixed'?gil(p.Value):fmt(p.Value/100)+' %'
let html='<p>Abrechnungsfächer · '+(s.LayoutVersion?'Teamregel':'lokal')+' · '+esc(tabs)+'</p>'+row('Betriebskosten · '+policy,btn('Ändern',()=>{
let m=prompt('Betriebskosten als Gil oder Prozent, z. B. 2500 oder 7,5 %. 0 zum Abschalten.')
if(!m)return
m=m.trim().replace(/\s+%$/,'%')
if(!/^\d+([.,]\d{1,2})?%$|^\d+$/.test(m))return info('Ungültiger Wert')
let pct=m.endsWith('%'),Value=Math.round(parseFloat(m.replace(',','.'))*(pct?100:1))
if(Value>(pct?10000:99999999999))return info('Wert zu hoch')
change('pay_cost',id,p.Revision,{Mode:!Value?'off':pct?'percent':'fixed',Value},name+' · Kosten auf '+m+' setzen?')
}))
if(Held!=null){
html+='<p class="warn">Leerstand gemeinsam bestätigen für Fach '+esc((h||[]).find(x=>x.Revision===Held)?.LootPages?.join(', ')||'1–5')+'.</p>'
if(boss&&g.inv.ok&&(s.PageCount??5)===5)html+=btn('Manuelle Klärung',()=>{
let Reason=prompt('Begründung bei erneuter Einlagerung ohne bestätigten Leerstand (8–180 Zeichen)')
if(Reason?.trim().length>=8&&Reason.length<=180)change('pay_resolve',id,s.Revision,{Held,Reason,Confirm:'yes'},name+' · Sperre aufheben? Doppelabrechnung ausschließen.')
})
}else if(scope?.length===0){html+='<p>Loot-Ziele im Plugin prüfen.</p>'
}else if(JSON.stringify(scope)!==JSON.stringify(q?.LootPages)){html+='<p>Fächer geändert. Sync und Datenbankmigration 010 prüfen.</p>'
}else if(valid(q,g)){
html+='<p>Ältester Fachstand · '+date(q.Captured)+'</p>'
html+=row('Brutto '+gil(q.Gross)+' − '+gil(q.Cost),'<em>Netto '+gil(q.Net)+'</em>')+table(['Anteil','Gil'],values(q.Shares).map(x=>[esc(x.Name),gil(x.Amount)]))+btn('Abrechnung abschließen',()=>{if(!valid(q,g))return info('Bitte neu synchronisieren');change('pay_close',id,q.Revision,{Fingerprint:q.Fingerprint,Prices:q.Prices,Confirm:'yes'},name+' · Fächer '+tabs+' · '+gil(q.Net)+' verbindlich abrechnen? Beute erst nach Bestätigung entnehmen.')},'primary')
}else html+='<p>'+({empty:'Keine Beute.',cost:'Kosten übersteigen den Lagerwert.',quality:'HQ-Beute prüfen.',members:'Keine Beteiligten.',incomplete:'Die angezeigten Abrechnungsfächer aktuell erfassen.'}[q?.Error]||'Vorschau nicht bestätigt.')+'</p>'
for(let x of h||[])html+=`<details><summary>${date(x.ClosedAt)} · ${gil(x.Net)} · ${esc(x.ByName)} · Fächer ${esc(x.LootPages?.join(", ")||"1–5")}</summary>`+table(['Mitglied','Betrag','Zahlung'],entries(x.Shares).map(([Target,y])=>[esc(y.Name),gil(y.Amount),y.Amount===0?'Kein Betrag':x.Payments?.[Target]?date(x.Payments[Target].At):btn('Gezahlt',()=>change('pay_paid',id,x.Revision,{Target,Confirm:'yes'},name+' · Zahlung von '+gil(y.Amount)+' an '+y.Name+' bereits im Spiel ausgeführt?'))]))+'<p>'+esc(x.Reason)+'</p></details>'
return panel(name,html)
}
function mine(){return panel('Meine Auszahlungen',table(['FC','Abschluss','Betrag','Gezahlt'],(d.Ledger?.Mine||[]).filter(x=>!fc||String(x.Fc)===fc).map(x=>[esc(fleet.find(g=>g.id===String(x.Fc))?.name||x.Fc),date(x.ClosedAt),gil(x.Amount),date(x.Payment?.At)])))}
function stats(){
let since=now()-period*86400
let sales=fleet.filter(g=>!fc||fc===g.id).flatMap(g=>(g.book?.History||[]).filter(x=>x.ClosedAt>=since).map(x=>({...x,name:fleet.some(other=>other.id!==g.id&&other.name===g.name)?g.name+" ("+g.id+")":g.name})))
let personal=(d.Ledger?.Mine||[]).filter(x=>x.ClosedAt>=since&&(!fc||String(x.Fc)===fc))
let net=sum(sales,x=>x.Net),groups=Object.create(null)
for(let x of sales)groups[x.name]=(groups[x.name]||0)+x.Net
return selector()+[1,7,30,365].map(n=>btn(n+' T',()=>{period=n;render()},n===period?'active':'')).join('')+'</div>'+
grid(tile('Eigene Anteile',gil(sum(personal,x=>x.Amount))),tile('Davon gezahlt',gil(sum(personal.filter(x=>x.Payment),x=>x.Amount))))+
(admin?grid(tile('Brutto',gil(sum(sales,x=>x.Gross))),tile('Kosten',gil(sum(sales,x=>x.Cost))),tile('Netto',gil(net)))+
panel('Netto nach FC',entries(groups).map(([n,x])=>row(esc(n),`<div class="bar" style="width:40%"><i style="width:${100*x/(net||1)}%"></i></div>${gil(x)}`)).join('')+`<p>Hochrechnung für 30 Tage bei gleichem Durchschnitt · ${sales.length?gil(Math.floor(net*30/period)):'–'}</p>`):'')+
panel('Export',btn('CSV für Excel speichern',()=>{
let rows=admin?[['FC','Datum','Brutto','Kosten','Netto'],...sales.map(x=>[x.name,date(x.ClosedAt),x.Gross,x.Cost,x.Net])]:[['FC','Datum','Anteil','Bezahlt'],...personal.map(x=>[x.Fc,date(x.ClosedAt),x.Amount,date(x.Payment?.At)])]
let csv=rows.map(r=>r.map(z=>'"'+String(z).replace(/^\s*[=+@-]/,"'$&").replaceAll('"','""')+'"').join(';')).join('\r\n')
let l=document.createElement('a');l.href=URL.createObjectURL(new Blob(['\ufeff'+csv],{type:'text/csv'}));l.download='Flottenlog-'+period+'T.csv';l.click();setTimeout(()=>URL.revokeObjectURL(l.href),5000)
}))
}
function team(){
let controls=(id,n,k,action,company='0')=>btn(k,()=>change(action,company,0,{Target:id,Confirm:''},n+' · '+k+'?'+(['grant','revoke'].includes(action)?' Ändert auch die Gewinnbeteiligung.':'')))
return panel('Meine Teamnotiz',`<input class="wide" maxlength="100" id="note" value="${esc(d.Notes?.[a.Me])}"><br><br>`+btn('Notiz speichern',()=>change('note',$('#note').value,0,null,'Eigene Teamnotiz aktualisieren?'),'primary'))+
(admin&&entries(a.Requests).length?panel('Beitrittsanfragen',entries(a.Requests).map(([id,n])=>row(esc(n)+' · '+esc(id.slice(0,8)),controls(id,n,'Aufnehmen','approve')+controls(id,n,'Ablehnen','reject'))).join('')):'')+
panel('Mitglieder',entries(d.Members).map(([id,n])=>{
let off=a.Officers?.[id],role=id===a.Leader?'Leitung':off?'Offizier':'Mitglied'
return row(esc(n)+(id===a.Me?' (du)':'')+' · '+role+' <small>'+esc(id.slice(0,8))+'</small>',boss&&id!==a.Me?controls(id,n,off?'Zum Mitglied machen':'Zum Offizier machen',off?'demote':'promote'):'')+'<p>'+esc(d.Notes?.[id])+'</p>'+
(admin&&(boss||id!==a.Me)?'<details><summary>FC-Zuweisung und Gewinnbeteiligung</summary><div class="line">'+entries(a.Catalog).map(([i,label])=>a.Assignments?.[id]?.[i]?controls(id,n,label+' entziehen','revoke',i):controls(id,n,label+' zuweisen','grant',i)).join('')+'</div></details>':'')
}).join(''))+(boss?btn('Team umbenennen',()=>{let n=prompt('Teamname',d.TeamName);if(n)change('rename',n,0,null,'Team in '+n+' umbenennen?')}):'')
}
function buffPanel(){
if(!v.Options.BuffShow)return ''
if(v.BuffError)return '<p>'+esc(v.BuffError)+'</p>'
const t=now()
return fleet.map(g=>{
 const b=v.Buffs?.[g.id]
 if(!b?.Enabled)return ''
 const ready=g.list.filter(x=>x.t&&!x.picked&&x.t<=t).length
 const title=g.name+' · '+ready+'/4 Boote bereit'
 if(!b.At||b.At>t+5)return panel(title,'<small>Noch keine Buff-Daten</small>')
 const estimated=b.Stale||t-b.At>=900
 const note=estimated?'<small>Berechnet · Stand '+esc(date(b.At))+'</small>':''
 if(estimated&&!b.Slots?.some(x=>x.End>t-900))return panel(title,'<small>Keine aktuelle Messung · Stand '+esc(date(b.At))+'</small>')
 const rows=[0,1].map(i=>{
  const x=b.Slots?.[i]
  if(estimated&&(!x||x.End<=t-900))return ['Keine aktuelle Messung','–']
  if(!x)return ['🔴 Kein Buff aktiv','–']
  const left=x.End-t
  return [(left<=0?'🔴 ':left<=v.Options.BuffLead*60?'🟠 ':'🟢 ')+esc(x.Name),left<=0?'Abgelaufen':duration(left)]
 })
 return panel(title,table(['Gildenbuff','Restlaufzeit'],rows)+note,'buffs')
}).join('')
}
function buffSettings(){
if(v.BuffError)return esc(v.BuffError)
return '<p>Teamweit · Leitung und Offiziere können die Überwachung ändern.</p>'+fleet.map(g=>{
 const b=v.Buffs?.[g.id],enabled=!!b?.Enabled
 const change=()=>{
  if(dirty){info('Bitte zuerst die lokalen Einstellungen speichern.');return}
  request({Action:'buff_set',Session:v.Session,Fc:g.id,Rev:b?.Revision||0,Data:{Enabled:!enabled}})
 }
 return row(esc(g.name),admin?btn(enabled?'Ausschalten':'Aktivieren',change,enabled?'primary':''):(enabled?'Aktiv':'Aus'))
}).join('')
}
function settings(){
let o=v.Options,check=(k,n)=>`<label><input id="${k}" type="checkbox" ${o[k]?'checked':''}>${n}</label>`
return panel('Lokale Verbindung',`<p>Standard · %APPDATA%\\XIVLauncher\\pluginConfigs\\SubmarineTrackerSync.json</p><label>Abweichender vollständiger Dateipfad<input class="wide" id="path" value="${esc(o.Path)}" placeholder="Leer lassen für Standardpfad"></label><p>Die App liest die Datei und synchronisiert etwa alle 30 Sekunden. Schließen lässt die App im Infobereich aktiv.</p>`)+
panel('Gildenbuffs pro FC',buffSettings())+
panel('Gildenbuffs auf diesem PC',`${check('BuffShow','Im Mini-Overlay anzeigen')}${check('BuffWarn','Vor Ablauf warnen')}<label>Vorwarnung in Minuten (5–120) <input type="number" min="5" max="120" id="buffLead" value="${o.BuffLead}"></label>${check('BuffExpire','Ablauf melden')}${check('BuffEmpty','Freie Buff-Plätze melden')}${check('BuffSound','Ton für Gildenbuffs')}<p>Speichern übernimmt alle lokalen Einstellungen.</p>`)+
panel('Anzeige und Meldungen',`<label>Akzentfarbe <input type="color" id="color" value="${esc(o.Color)}"></label>${check('Pin','Mini-Overlay immer oben')}${check('Pass','Klicks durch das Mini-Overlay durchlassen')}<label>Deckkraft in % <input type="number" id="opacity" min="40" max="100" value="${o.Opacity}"></label>${check('Alerts','Rückkehr melden')}<label>Vorwarnung in Minuten (0–180) <input type="number" id="lead" value="${o.Lead}"></label>${check('Materials','Materialmangel melden')}${check('Popup','Immer eigenes Desktop-Popup statt Windows-Meldung')}${check('Sound','Ton für Boote und Material')}<label>Eigene WAV-Datei<input class="wide" id="wav" placeholder="Optionaler lokaler Dateipfad" value="${esc(o.Wav)}"></label><div class="line">`+
btn('Speichern',()=>request({Action:'settings',Options:{BuffLead:+$('#buffLead').value,Color:$('#color').value,Wav:$('#wav').value.trim().replace(/^"|"$/g,''),Path:$('#path').value.trim().replace(/^"|"$/g,''),Lead:+$('#lead').value,Opacity:+$('#opacity').value,...Object.fromEntries(['BuffShow','BuffWarn','BuffExpire','BuffEmpty','BuffSound','Alerts','Pin','Materials','Sound','Pass','Popup'].map(k=>[k,$('#'+k).checked]))}}),'primary')+btn('Testmeldung',()=>request({Action:'test',Options:{Popup:$('#Popup').checked,Sound:$('#Sound').checked,Wav:$('#wav').value.trim().replace(/^"|"$/g,'')}}))+'</div><p id="testStatus" role="status"></p>')
}
function render(){
if(!v.Options)return
let y=window.scrollY,details=[...document.querySelectorAll('details[open]')].map(e=>e.querySelector('summary').textContent)
prepare();actions=[];dirty=false
let c=v.Options.Color,r=parseInt(c.slice(1,3),16),g=parseInt(c.slice(3,5),16),b=parseInt(c.slice(5),16)
document.body.style.setProperty('--a',c);document.body.style.setProperty('--ink',.3*r+.59*g+.11*b>145?'#091521':'#fff')
$('#team').textContent=d.TeamName||'FLOTTENLOG';$('#status').textContent=v.At?'Stand '+date(v.At):'Offline';$('#error').textContent=v.Error||''
$('h1').textContent=pages[page];$('nav').innerHTML=pages.map((n,i)=>`<button data-page="${i}" class="${page===i?'active':''}"><svg viewBox="0 0 24 24"><path d="${icons[i]}"/></svg>${n}</button>`).join('')
let groups=fleet.filter(x=>!fc||x.id===fc)
$('article').innerHTML=mini?'<div id="buffs"></div>'+panel(d.TeamName||'Flottenlog',warnings()+boats.map(x=>row(esc(x.label)+' <small>'+esc(x.name)+'</small>',countdown(x))).join('')+'<small>'+esc($('#status').textContent)+'</small>'):page===6?settings():!v.Data?panel('Verbindung einrichten','<p>Plugin auf diesem PC einrichten und das Team mit aktiven FC-Rechten verbinden.</p><br>'+btn('Einstellungen',()=>go(6))):[home,ships,()=>selector()+'</div>'+warnings()+groups.map(storage).join(''),()=>selector()+'</div>'+mine()+groups.map(pay).join(''),stats,team][page]()
document.querySelectorAll('details').forEach(e=>e.open=details.includes(e.querySelector('summary').textContent))
tick(false);window.scrollTo(0,y)
}
function go(i){if(dirty&&!confirm('Änderungen verwerfen?'))return;page=i;window.scrollTo(0,0);render()}
async function request(q){
if(q.Action==='test'){
let el=$('#testStatus')
el.textContent='Test läuft …'
try{
let r=await fetch('/api',{method:'POST',headers:{'X-Flotte':token,'Content-Type':'application/json'},body:JSON.stringify(q),signal:AbortSignal.timeout(6000)})
if(!r.ok)throw Error()
let x=await r.json();el.textContent=x.Test;info(x.Test)
}catch{el.textContent='Test fehlgeschlagen. Flottenlog vollständig beenden und neu öffnen.'}
return
}
if(busy)return
busy=true;if(q.Action!=='state')document.body.classList.add('busy')
try{
if(q.Action==='state')q.Version=v.Version
let r=await fetch('/api',{method:'POST',headers:{'X-Flotte':token,'Content-Type':'application/json'},body:JSON.stringify(q)})
if(r.status===204)return
if(!r.ok)throw Error(r.status===403?'Sitzung beendet. Über Infobereich neu öffnen.':'Eingaben prüfen.')
let x=await r.json()
if(q.Action==='quit'){clearInterval(poll);document.body.textContent='Flottenlog beendet.';window.close();return}
if(q.Action==='overlay')return
if(q.Action==='state'&&x.Session===v.Session&&x.Error===v.Error&&dirty){
 if(page===6){v=x;$('#status').textContent=v.At?'Stand '+date(v.At):'Offline';return}
 if(page===5&&$('#note')){
  const draft=$('#note').value,focused=document.activeElement===$('#note'),cursor=$('#note').selectionStart
  v=x;render()
  if($('#note')){$('#note').value=draft;dirty=true;if(focused){$('#note').focus();$('#note').setSelectionRange(cursor,cursor)}}
  return
 }
}
v=x;render()
if(v.Result&&!v.Error)info(({changed:'Stand geändert. Verlauf prüfen.',conflict:'Konflikt. Eingaben erneut prüfen.',closed:'Abgerechnet. Beute jetzt entnehmen.',paid:'Zahlung dokumentiert.',resolved:'Klärung dokumentiert.'})[v.Result]||'Gespeichert.')
if(q.Action==='settings')info('Einstellungen gespeichert.')
}catch(e){$('#error').textContent=e.message+' Vor erneutem Buchen Verlauf prüfen.';if(q.Action==='state'){v={};$('article').replaceChildren();if(mini)window.close()}}
finally{busy=false;document.body.classList.remove('busy')}
}
document.onclick=e=>{
let x=e.target.closest('button');if(!x||(busy&&x.textContent!=='Testmeldung'))return
if(x.dataset.page!=null)return go(+x.dataset.page)
if(x.dataset.n!=null)return actions[x.dataset.n]()
if(x.id==='sync'&&(!dirty||confirm('Änderungen verwerfen?')))request({Action:'sync'})
if(x.id==='quit'&&confirm('App und Benachrichtigungen beenden?')){miniWin?.close();request({Action:'quit'})}
if(x.id==='mini'){miniWin=window.open('/?mini#'+token,'mini','popup,width=430,height=610');if(!miniWin)info('Pop-up für das Overlay zulassen.')}
}
document.oninput=e=>{if(e.target.id!=='fc')dirty=true}
document.onchange=e=>{if(e.target.id==='fc'){fc=e.target.value;render()}}
if(mini){document.body.className='mini';document.title='Flottenlog Mini '+token.slice(0,8)}
request({Action:'state'}).then(()=>{if(mini)request({Action:'overlay'})})
setInterval(tick,1000);const poll=setInterval(()=>request({Action:'state'}),5000)
