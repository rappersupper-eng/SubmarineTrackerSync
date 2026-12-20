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
	if len(notices)!=3 { t.Fatal("stale") }
	b.At = 1000
	view.Buffs["2"] = b
	alarms(1000)
	if len(notices)!=4 { t.Fatal("renewal") }
}
