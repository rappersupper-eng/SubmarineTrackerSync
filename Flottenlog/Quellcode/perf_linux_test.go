package main

import (
	"encoding/json"
	"io"
	"net/http"
	"net/http/httptest"
	"os"
	"strings"
	"testing"
	"time"
)

func BenchmarkAlarms(b *testing.B) {
	old, prev, all := view, sent, notices
	defer func() { view, sent, notices = old, prev, all }()
	data := json.RawMessage(`{"Fleet":{"2":{"Boats":[{"Id":2,"Return":2222}]}},"Ledger":{"History":[` + strings.Repeat(`{"Revision":2,"Amount":100000},`, 10000) + `{}]}}`)
	view = View{Data: data}
	alarms(1)
	b.ReportAllocs()
	b.ResetTimer()
	for i := 0; i < b.N; i++ {
		alarms(2)
	}
}
func setupSync(t *testing.T) {
	old, prev, all, tr := view, sent, notices, client.Transport
	oldPublished := published.Load()
	t.Cleanup(func() { published.Store(oldPublished) })
	t.Cleanup(func() { view, sent, notices, client.Transport = old, prev, all, tr })
	view = View{}
	c := Config{strings.Repeat("x", 20), "sb_publishable_abcdefghijk", strings.Repeat("A", 64), strings.Repeat("B", 64), nil}
	view.Options.Path = t.TempDir() + "/test.json"
	b, _ := json.Marshal(c)
	if err := os.WriteFile(view.Options.Path, b, 0600); err != nil {
		t.Fatal(err)
	}
}
func response() *http.Response {
	return &http.Response{StatusCode: 200, Body: io.NopCloser(strings.NewReader(`{"Access":{"Me":"me","Secured":true},"Ledger":{},"Fleet":{}}`))}
}
func localRequest(body string) *httptest.ResponseRecorder {
	r := httptest.NewRequest("POST", "http://"+host+"/api", strings.NewReader(body))
	r.Header.Set("Origin", "http://"+host)
	r.Header.Set("X-Flotte", token)
	w := httptest.NewRecorder()
	handler(w, r)
	return w
}
func TestSlow(t *testing.T) {
	setupSync(t)
	host = "127.0.0.1:8000"
	token = "local"
	started := make(chan struct{})
	done := make(chan struct{})
	client.Transport = mock(func(*http.Request) (*http.Response, error) {
		close(started)
		time.Sleep(400 * time.Millisecond)
		return response(), nil
	})
	go func() { localRequest(`{"Action":"sync"}`); close(done) }()
	<-started
	start := time.Now()
	w := localRequest(`{"Action":"state"}`)
	elapsed := time.Since(start)
	<-done
	t.Log(elapsed)
	if w.Code != 200 || elapsed > 200*time.Millisecond {
		t.Fatal("state blocked")
	}
}
func TestSnapshot(t *testing.T) {
	setupSync(t)
	host = "127.0.0.1:8000"
	token = "local"
	n := 0
	client.Transport = mock(func(*http.Request) (*http.Response, error) {
		n++
		r := response()
		if n == 2 {
			r.Body = io.NopCloser(strings.NewReader(`{"Status":"paid","Access":{"Me":"me","Secured":true},"Ledger":{"Mine":[]},"Fleet":{}}`))
		}
		return r, nil
	})
	syncData(Command{Action: "sync"})
	previous := view.Version
	syncData(Command{Action: "pay_paid", Session: view.Session})
	if n != 2 || view.Result != "paid" || view.Version == previous || published.Load().Result != "" || !strings.Contains(string(view.Data), "Mine") {
		t.Fatal(n, view.Error)
	}
	body, _ := json.Marshal(Command{Action: "state", Version: view.Version})
	if w := localRequest(string(body)); w.Code != 204 || w.Body.Len() != 0 {
		t.Fatal(w.Code)
	}
	syncData(Command{Action: "sync"})
	if w := localRequest(string(body)); w.Code != 200 || !json.Valid(w.Body.Bytes()) {
		t.Fatal(w.Code)
	}
}
func TestAlarmRefresh(t *testing.T) {
	setupSync(t)
	notices = nil
	sent = map[string]bool{}
	view.Options.Alerts = true
	client.Transport = mock(func(*http.Request) (*http.Response, error) {
		r := response()
		r.Body = io.NopCloser(strings.NewReader(`{"Access":{"Me":"me","Secured":true},"Ledger":{},"Fleet":{"2":{"Boats":[{"Id":2,"Return":22}]}}}`))
		return r, nil
	})
	syncData(Command{Action: "sync"})
	syncData(Command{Action: "sync"})
	if len(notices) != 1 {
		t.Fatal(notices)
	}
	client.Transport = mock(func(*http.Request) (*http.Response, error) { return response(), nil })
	syncData(Command{Action: "sync"})
	if len(view.Starts) != 0 || len(sent) != 0 {
		t.Fatal("old boat retained")
	}
}
func TestChangedCredentialsDuringPoll(t *testing.T) {
	setupSync(t)
	client.Transport = mock(func(*http.Request) (*http.Response, error) { return response(), nil })
	syncData(Command{Action: "sync"})
	before := published.Load()
	if before.Data == nil {
		t.Fatal(view.Error)
	}
	c := Config{strings.Repeat("x", 20), "sb_publishable_abcdefghijk", strings.Repeat("C", 64), strings.Repeat("B", 64), nil}
	b, _ := json.Marshal(c)
	if err := os.WriteFile(view.Options.Path, b, 0600); err != nil {
		t.Fatal(err)
	}
	client.Transport = mock(func(*http.Request) (*http.Response, error) {
		current := published.Load()
		if current.Session == before.Session || current.Data != nil || current.At != 0 {
			t.Fatal("old data across sessions")
		}
		return response(), nil
	})
	syncData(Command{Action: "sync"})
	if view.Data == nil {
		t.Fatal(view.Error)
	}
}
func TestIncompleteStock(t *testing.T) {
	setupSync(t)
	notices = nil
	sent = map[string]bool{}
	view.Options.Materials = true
	stock := map[string]any{"At": 100, "Complete": true, "Limits": map[string]int{"10155": 100}}
	pages := map[int]any{}
	stock["Pages"] = pages
	for i := 1; i <= 5; i++ {
		pages[i] = map[string]any{"At": 100, "Revision": 1, "Member": "A", "Items": map[string]int{}}
	}
	update := func() {
		view.Data, _ = json.Marshal(map[string]any{"Fleet": map[string]any{"2": map[string]any{}}, "Stock": map[string]any{"2": stock}})
		view.alarmsData = nil
		alarms(101)
	}
	pages[4].(map[string]any)["Member"] = "B"
	update()
	if len(notices) != 0 {
		t.Fatal("mixed warning")
	}
	stock["PageCount"] = 3
	stock["Complete"] = false
	stock["Revision"] = 1
	update()
	if len(notices) != 1 {
		t.Fatal("three-page alert")
	}
	notices = nil
	sent = map[string]bool{}
	stock["PageCount"] = 5
	stock["Complete"] = true
	pages[4].(map[string]any)["Member"] = "A"
	update()
	alarms(102)
	if len(notices) != 1 {
		t.Fatal(notices)
	}
}
