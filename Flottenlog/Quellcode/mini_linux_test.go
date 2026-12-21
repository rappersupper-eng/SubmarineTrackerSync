package main

import (
	"encoding/json"
	"testing"
)

func TestMiniAcrossCompanies(t *testing.T) {
	const now = 100000
	var f Fleet
	raw := []byte(`{"Fleet":{"a":{"Boats":[{"Id":1,"Return":99995},{"Id":2,"Return":101421}],"Pickups":{"1":{"At":99995}}},"b":{"Boats":[{"Id":1,"Return":105000}]},"c":{"Boats":[{"Id":1,"Return":0}]}}}`)
	if err := json.Unmarshal(raw,&f); err != nil { t.Fatal(err) }
	v := View{alarmsData:&f,Data:raw,Options:Options{BuffShow:true,BuffLead:15},Buffs:map[string]CompanyState{
		"a":{Enabled:true,Stale:true,At:now-50400,Slots:[]CompanyAction{{1,"A",now+6800},{2,"B",now+754}}},
		"b":{Enabled:true,At:now,Slots:[]CompanyAction{{3,"C",now+9999}}},
		"c":{Enabled:false,At:now,Slots:[]CompanyAction{{1,"D",now-1}}},
		"hidden":{Enabled:true,At:now},
	}}
	s := summarizeMini(&v,now)
	if s.boats!="00:23:41" || s.buff!="00:12:34" || !s.warn || s.ready || s.expired { t.Fatal(s) }
	s = summarizeMini(&v,now+754)
	if s.buff!="00:00:00" || !s.expired || s.warn { t.Fatal(s) }
	s = summarizeMini(&v,now+5000)
	if s.boats!="2/12 bereit" || !s.ready || !s.expired { t.Fatal(s) }
	delete(f.Fleet["a"].Pickups,"1")
	if s=summarizeMini(&v,now+5000); s.boats!="3/12 bereit" { t.Fatal(s) }
	v.Buffs["a"]=CompanyState{Enabled:true,At:now+5000,Slots:[]CompanyAction{{1,"Neu",now+8600}}}
	if s=summarizeMini(&v,now+5000); s.buff!="01:00:00" || s.warn || s.expired { t.Fatal(s) }
	v.Buffs["a"]=CompanyState{Enabled:true,At:now}
	if !summarizeMini(&v,now).expired { t.Fatal("confirmed empty") }
	v.Buffs=nil
	if s=summarizeMini(&v,now); s.buff!="–" || s.expired { t.Fatal(s) }
	v.Options.BuffShow=false
	if summarizeMini(&v,now).showBuff { t.Fatal("hidden") }
	if miniRed(0)!=miniRed(2000) || miniRed(1000)==miniRed(0) { t.Fatal("pulse") }
}
