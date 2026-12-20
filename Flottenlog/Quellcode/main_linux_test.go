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

func TestLocal(t *testing.T) {
	host = "127.0.0.1:8000"
	token = "local"
	for _, pair := range []struct {
		origin, key string
		status      int
	}{{"https://other.invalid", "local", 403}, {"http://" + host, "bad", 403}, {"http://" + host, "local", 200}} {
		r := httptest.NewRequest("POST", "http://"+host+"/api", strings.NewReader("{\"Action\":\"state\"}"))
		r.Header.Set("Origin", pair.origin)
		r.Header.Set("X-Flotte", pair.key)
		w := httptest.NewRecorder()
		handler(w, r)
		if w.Code != pair.status {
			t.Fatal(w.Code)
		}
	}
}

type mock func(*http.Request) (*http.Response, error)

func (m mock) RoundTrip(r *http.Request) (*http.Response, error) { return m(r) }
func TestRead(t *testing.T) {
	c := Config{strings.Repeat("x", 20), "sb_publishable_abcdefghijk", strings.Repeat("A", 64), strings.Repeat("B", 64), nil}
	view.Options.Path = t.TempDir() + "/test.json"
	b, _ := json.Marshal(c)
	os.WriteFile(view.Options.Path, b, 0600)
	n := 0
	client.Transport = mock(func(r *http.Request) (*http.Response, error) {
		var q map[string]any
		json.NewDecoder(r.Body).Decode(&q)
		if strings.HasSuffix(r.URL.Path, "/stracker_buffs") && q["action"] == "buff_read" {
			return &http.Response{StatusCode: 200, Body: io.NopCloser(strings.NewReader(`{"Access":{"Me":"me","Secured":true},"Buffs":{}}`))}, nil
		}
		if q["secret"] != c.Code || q["credential"] != c.MemberToken || r.Header.Get("apikey") != c.Key || !strings.HasSuffix(r.URL.Path, "/stracker_pay") || q["action"] != "pay_read" {
			t.Fatal("rpc")
		}
		n++
		return &http.Response{StatusCode: 200, Body: io.NopCloser(strings.NewReader(`{"Access":{"Me":"me","Secured":true},"Ledger":{},"Fleet":{"2":{"Boats":[{"Id":2,"Return":22}]}}}`))}, nil
	})
	syncData(Command{Action: "sync"})
	if n != 1 || view.Error != "" {
		t.Fatal(view.Error)
	}
	raw, _ := json.Marshal(view)
	if strings.Contains(string(raw), c.Code) || strings.Contains(string(raw), c.MemberToken) || strings.Contains(string(raw), c.Key) {
		t.Fatal("secret")
	}
	alarms(time.Now().Unix())
	if len(notices) != 1 {
		t.Fatal(notices)
	}
	syncData(Command{Action: "pay_paid", Session: "other"})
	if n != 1 || view.Data != nil {
		t.Fatal("session")
	}
}

func TestZeroLead(t *testing.T) {
	old, prev, all := view, sent, notices
	defer func() { view, sent, notices = old, prev, all }()
	notices = nil
	sent = map[string]bool{}
	view = View{Data: json.RawMessage(`{"Fleet":{"2":{"Boats":[{"Id":2,"Return":22}]}}}`), Options: Options{Alerts: true, Lead: 0}}
	alarms(21)
	if len(notices) != 0 {
		t.Fatal("unexpected warning")
	}
	alarms(22)
	alarms(23)
	if len(notices) != 1 || !strings.Contains(notices[0], "bereit") {
		t.Fatal(notices)
	}
}

func TestScopedPaymentRequest(t *testing.T) {
	setupSync(t)
	file := view.Options.Path
	b, err := os.ReadFile(file)
	if err != nil {
		t.Fatal(err)
	}
	var configFile map[string]any
	if err = json.Unmarshal(b, &configFile); err != nil {
		t.Fatal(err)
	}
	configFile["ChestRules"] = map[string]any{"42": map[string]any{"FirstBox": 3, "SecondBox": 1, "UseRows": true}, "44": map[string]any{"FirstBox": 2, "UseRows": true}}
	b, _ = json.Marshal(configFile)
	if err = os.WriteFile(file, b, 0600); err != nil {
		t.Fatal(err)
	}
	calls := 0
	client.Transport = mock(func(r *http.Request) (*http.Response, error) {
		if strings.HasSuffix(r.URL.Path, "/stracker_buffs") { return response(), nil }
		var input struct {
			Boats struct {
				LootPages   map[string][]int
				Fingerprint string
			}
		}
		if err := json.NewDecoder(r.Body).Decode(&input); err != nil {
			t.Fatal(err)
		}
		check, _ := json.Marshal(input.Boats.LootPages)
		if string(check) != `{"42":[1,3],"44":[2]}` || (calls == 1 && input.Boats.Fingerprint != "example") {
			t.Fatal(string(check))
		}
		calls++
		return response(), nil
	})
	syncData(Command{Action: "sync"})
	syncData(Command{Action: "pay_close", Session: view.Session, Fc: "42", Data: map[string]any{"Fingerprint": "example", "LootPages": []int{5}}})
	if calls != 2 || len(view.Billing["42"]) != 2 {
		t.Fatal(calls, view.Error)
	}
}
