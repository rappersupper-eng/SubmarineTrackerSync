package main

import (
	"strings"
	"testing"
)

func TestCompanyAlarms(t *testing.T) {
	old, prev, saved, root, session, cache := view, sent, notices, dir, historySession, history
	defer func() { view, sent, notices, dir, historySession, history = old, prev, saved, root, session, cache }()
	dir, notices, history = t.TempDir(), nil, nil
	view = View{Session: strings.Repeat("a",64), Options: Options{BuffLead: 5, BuffWarn: true, BuffExpire: true, BuffEmpty: true},
		Data: []byte(`{"Fleet":{"2":{"Labels":{"0":"Test"}}}}`), Buffs: map[string]CompanyState{}}
	b := CompanyState{Enabled:true, At:100, EmptySince:100, Slots:[]CompanyAction{{1,"Buff",401}}}
	view.Buffs["3"] = b
	alarms(100)
	if len(notices)!=0 { t.Fatal("no access") }
	view.Buffs["2"] = b
	alarms(100)
	alarms(101)
	history = nil
	alarms(102)
	alarms(401)
	alarms(402)
	if len(notices)!=3 || !strings.Contains(notices[0],"frei") || !strings.Contains(notices[1],"5 Min.") || !strings.Contains(notices[2],"abgelaufen") {
		t.Fatal(notices)
	}
	b.Slots[0].End = 1200
	view.Buffs["2"] = b
	alarms(1000)
	if len(notices)!=4 || !strings.Contains(notices[3],"berechnet") { t.Fatal(notices) }
	b.At = 1000
	view.Buffs["2"] = b
	alarms(1000)
	if len(notices)!=4 { t.Fatal("duplicate after confirmation") }
	b.Stale=true
	b.EmptySince=1001
	b.Slots=[]CompanyAction{{31,"Kampfroutine-Bonus II",51700}}
	view.Buffs["2"]=b
	alarms(51399)
	if len(notices)!=4 { t.Fatal("unexpected empty or early warning",notices) }
	alarms(51400)
	history=nil
	alarms(51401)
	if len(notices)!=5 || !strings.Contains(notices[4],"5 Min.") { t.Fatal(notices) }
	alarms(51700)
	history=nil
	alarms(51701)
	if len(notices)!=6 || !strings.Contains(notices[5],"abgelaufen") { t.Fatal(notices) }
	b.Slots=[]CompanyAction{{43,"Alt",2000}}
	view.Buffs["2"]=b
	alarms(51702)
	if len(notices)!=6 { t.Fatal("old expiration",notices) }
}
