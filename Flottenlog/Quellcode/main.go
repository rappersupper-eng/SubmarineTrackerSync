package main

import (
	"bytes"
	"crypto/rand"
	"crypto/sha256"
	"embed"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net"
	"net/http"
	"os"
	"path/filepath"
	"regexp"
	"strings"
	"sync"
	"sync/atomic"
	"time"
)

//go:embed index.html app.js style.css Flottenlog.ico
var files embed.FS

type Config struct {
	Project, Key, Code, MemberToken string
	ChestRules                      json.RawMessage
}
type Options struct {
	BuffLead int
	BuffShow, BuffWarn, BuffExpire, BuffEmpty, BuffSound bool
	Color, Path, Wav                           string
	Lead, Opacity                              int
	Alerts, Materials, Sound, Pin, Pass, Popup bool
}
type Command struct {
	Version             uint64
	Action, Fc, Session string
	Rev                 int
	Data                map[string]any
	Options             Options
}
type View struct {
	Buffs map[string]CompanyState
	BuffError string
	Billing                map[string][]int
	Version                uint64
	alarmsData             *Fleet
	Data                   json.RawMessage
	Options                Options
	Error, Session, Result string
	At                     int64
	Starts                 map[string]int64
}

var mu sync.Mutex
var view = View{Options: Options{BuffLead: 30, BuffShow: true, BuffWarn: true, BuffExpire: true, BuffEmpty: true, Color: "#6bdaca", Lead: 15, Opacity: 95, Alerts: true, Materials: true, Sound: true, Pin: true}, Starts: map[string]int64{}}
var dir = filepath.Join(os.Getenv("LOCALAPPDATA"), "Flottenlog")
var path = filepath.Join(dir, "settings.json")
var host, token, url string
var client = http.Client{Timeout: 14 * time.Second, CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse }}

func match(re, s string) bool { ok, _ := regexp.MatchString(re, s); return ok }
func config() (Config, error) {
	var c Config
	p := view.Options.Path
	if p == "" {
		p = filepath.Join(os.Getenv("APPDATA"), "XIVLauncher", "pluginConfigs", "SubmarineTrackerSync.json")
	}
	if !filepath.IsAbs(p) || strings.HasPrefix(p, "\\") || !strings.HasSuffix(strings.ToLower(p), ".json") {
		return c, errors.New("Lokalen Pfad zur Plugin-JSON prüfen.")
	}
	b, e := os.ReadFile(p)
	if e != nil {
		return c, errors.New("Plugin-Konfiguration nicht gefunden. Unter Einstellungen den Pfad prüfen.")
	}
	if json.Unmarshal(bytes.TrimPrefix(b, []byte{239, 187, 191}), &c) != nil || !match("^[a-z0-9]{10,40}$", c.Project) || !match("^sb_publishable_[A-Za-z0-9_-]{10,480}$", c.Key) || !match("^[A-Fa-f0-9]{64}$", c.Code) || !match("^[A-Fa-f0-9]{64}$", c.MemberToken) {
		return c, errors.New("Plugin-Konfiguration unvollständig. Bitte im Plugin mit dem Team verbinden.")
	}
	return c, nil
}
func rpc(c Config, q Command) (json.RawMessage, string, error) {
	ep := "stracker_v2"
	switch q.Action {
	case "pay_read", "pay_paid", "pay_close", "pay_resolve", "pay_cost":
		ep = "stracker_pay"
		if q.Data == nil {
			q.Data = make(map[string]any)
		}
		delete(q.Data, "LootPages")
		if pages := scopedPages(c.ChestRules, view.alarmsData); len(pages) > 0 {
			q.Data["LootPages"] = pages
		}
	case "buff_read", "buff_set":
		ep = "stracker_buffs"
	case "limits", "capacity":
		ep = "stracker_chest"
	case "note":
		q.Data = map[string]any{"Token": c.MemberToken}
	case "grant", "revoke", "promote", "demote", "approve", "reject", "rename":
	default:
		return nil, "", errors.New("Unbekannte Aktion.")
	}
	body, _ := json.Marshal(map[string]any{"secret": c.Code, "credential": c.MemberToken, "action": q.Action, "fc": q.Fc, "rev": q.Rev, "boats": q.Data})
	req, _ := http.NewRequest("POST", "https://"+c.Project+".supabase.co/rest/v1/rpc/"+ep, bytes.NewReader(body))
	req.Header.Set("apikey", c.Key)
	req.Header.Set("Content-Type", "application/json")
	r, e := client.Do(req)
	if e != nil {
		return nil, "", errors.New("Server nicht erreichbar. Verbindung prüfen.")
	}
	defer r.Body.Close()
	if r.StatusCode != 200 {
		return nil, "", fmt.Errorf("Serverantwort %d. Teamrechte, Plugin-Verbindung und Eingaben prüfen.", r.StatusCode)
	}
	b, e := io.ReadAll(io.LimitReader(r.Body, 32<<20))
	var a struct {
		Status string
		Access struct {
			Me      string
			Secured bool
		}
		Ledger json.RawMessage
	}
	if e != nil || json.Unmarshal(b, &a) != nil || !a.Access.Secured || a.Access.Me == "" || ep == "stracker_pay" && (len(a.Ledger) == 0 || a.Ledger[0] != '{') {
		return nil, "", errors.New("Aktive FC-Rechte und Abrechnungsmodul erforderlich.")
	}
	return b, a.Status, nil
}

// Publish immutable snapshots. Only the initiating request sees its action result.
var published atomic.Pointer[View]

func publish() {
	view.Version++
	snapshot := view
	snapshot.Result = ""
	// Retain the immutable fleet snapshot for the native mini overlay.
	published.Store(&snapshot)
}
func syncData(q Command) {
	defer publish()
	view.Buffs = nil
	view.BuffError = ""
	view.Error = ""
	view.Result = ""
	c, e := config()
	id := fmt.Sprintf("%x", sha256.Sum256([]byte(c.Project+c.Code+c.MemberToken)))
	if id != view.Session || e != nil {
		view.Data = nil
		view.alarmsData = nil
		view.At = 0
		view.Starts = map[string]int64{}
		view.Session = id
		if e == nil {
			publish()
		}
		sent = map[string]bool{}
	}
	if e == nil && q.Action != "sync" {
		if q.Session != id || view.Data == nil {
			e = errors.New("Sitzung geändert. Neu synchronisieren.")
		} else {
			var data json.RawMessage
			data, view.Result, e = rpc(c, q)
			// stracker_pay already returns the complete updated ledger and fleet.
			if e == nil && strings.HasPrefix(q.Action, "pay_") {
				view.Data = data
			}
		}
	}
	if e == nil && (q.Action == "sync" || !strings.HasPrefix(q.Action, "pay_")) {
		view.Data, _, e = rpc(c, Command{Action: "pay_read", Fc: "0"})
	}
	if e != nil {
		view.Error = e.Error()
		view.Data = nil
		view.alarmsData = nil
		view.At = 0
		if q.Action != "sync" {
			view.Error += " Vor Wiederholung synchronisieren und Verlauf prüfen."
		}
		return
	}
	view.alarmsData = nil
	var visible struct { Fleet map[string]json.RawMessage }
	if json.Unmarshal(view.Data, &visible) == nil && len(visible.Fleet) > 0 {
		raw, _, err := rpc(c, Command{Action: "buff_read"})
		var snapshot struct { Buffs map[string]CompanyState }
		if err != nil || json.Unmarshal(raw, &snapshot) != nil || snapshot.Buffs == nil {
			view.BuffError = "Gildenbuffs nicht verfügbar. Verbindung und Migration 013 prüfen."
		} else {
			for id := range snapshot.Buffs {
				if _, ok := visible.Fleet[id]; !ok {
					delete(snapshot.Buffs, id)
				}
			}
			view.Buffs = snapshot.Buffs
		}
	}
	view.At = time.Now().Unix()
	alarms(view.At)
	view.Billing = scopedPages(c.ChestRules, view.alarmsData)
}

var sent = map[string]bool{}

type Fleet struct {
	Fleet map[string]struct {
		Labels map[string]string
		Boats  []struct {
			Id     int64
			Return int64
		}
		Pickups map[string]struct{ At int64 }
	}
	Stock map[string]struct {
		At                  int64
		Complete            bool
		PageCount, Revision int
		LayoutVersion       int
		TeamPages           []int
		Limits              map[string]int
		Pages               map[string]struct {
			At       int64
			Revision int
			Member   string
			Items    map[string]int
		}
	}
}

func alarms(now int64) {
	if view.Data == nil {
		return
	}
	if view.alarmsData == nil {
		var data Fleet
		if json.Unmarshal(view.Data, &data) != nil {
			return
		}
		view.alarmsData = &data
	}
	f := view.alarmsData
	companyAlarms(now, f)
	keep := map[string]bool{}
	starts := map[string]int64{}
	var messages []string
	emit := func(key, s string) {
		keep[key] = true
		if !sent[key] {
			messages = append(messages, s)
		}
	}
	for fc, g := range f.Fleet {
		name := g.Labels["0"]
		if name == "" {
			name = "FC " + fc
		}
		for _, b := range g.Boats {
			id := fmt.Sprint(b.Id)
			k := fmt.Sprintf("%s/%s/%d", fc, id, b.Return)
			if b.Return == 0 || g.Pickups[id].At >= b.Return {
				continue
			}
			start := view.Starts[k]
			if start == 0 {
				start = now
			}
			starts[k] = start
			n := g.Labels[id]
			if n == "" {
				n = "Boot " + id
			}
			d := b.Return - now
			if view.Options.Alerts {
				if d <= 0 {
					emit(k, name+" · "+n+" bereit")
				} else if view.Options.Lead > 0 && d <= int64(view.Options.Lead*60) {
					emit(k+"~", fmt.Sprintf("%s · %s in %d Min.", name, n, (d+59)/60))
				}
			}
		}
		s := f.Stock[fc]
		p := s.Pages["1"]
		n := s.PageCount
		if n == 0 {
			n = 5
		}
		joint := n == 5 && s.Complete && len(s.Pages) == 5 || (n == 1 || n == 3 || n == 4) && p.Revision <= s.Revision
		if view.Options.Materials && joint && p.Member != "" && p.Revision > 0 && s.At > 0 && now-s.At <= 86400 && s.At <= now+5 {
			for id, label := range map[string]string{"10155": "Treibstoff", "10373": "Reparaturmaterial"} {
				total := 0
				valid := true
				for i := 1; i <= n; i++ {
					x := s.Pages[fmt.Sprint(i)]
					valid = valid && x.Items != nil && x.At == s.At && x.Member == p.Member && x.Revision == p.Revision
					total += x.Items[id] + x.Items[id+":HQ"]
				}
				if valid && total < s.Limits[id] {
					emit(fc+"-"+id, name+" · "+label+" knapp")
				}
			}
		}
	}
	view.Starts = starts
	sent = keep
	if len(messages) > 0 {
		notify(strings.Join(messages, "\n"), view.Options, false)
	}
}
func handler(w http.ResponseWriter, r *http.Request) {
	h := w.Header()
	h.Set("Cache-Control", "no-store")
	h.Set("Referrer-Policy", "no-referrer")
	h.Set("Content-Security-Policy", "default-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'; object-src 'none'")
	if r.Host != host {
		http.Error(w, "Host", 403)
		return
	}
	if r.URL.Path != "/api" {
		http.FileServer(http.FS(files)).ServeHTTP(w, r)
		return
	}
	if r.Method != "POST" || r.Header.Get("Origin") != "http://"+host || r.Header.Get("X-Flotte") != token {
		http.Error(w, "Sitzung", 403)
		return
	}
	var q Command
	if json.NewDecoder(io.LimitReader(r.Body, 16384)).Decode(&q) != nil {
		http.Error(w, "JSON", 400)
		return
	}
	if q.Action == "state" {
		snapshot := published.Load()
		if snapshot == nil {
			snapshot = &View{Error: "Verbindung wird aufgebaut …"}
		}
		if q.Version != 0 && q.Version == snapshot.Version {
			w.WriteHeader(http.StatusNoContent)
			return
		}
		h.Set("Content-Type", "application/json")
		json.NewEncoder(w).Encode(snapshot)
		return
	}
	if q.Action == "quit" {
		go func() { time.Sleep(time.Second); quit() }()
		h.Set("Content-Type", "application/json")
		io.WriteString(w, "{}")
		return
	}
	if q.Action == "test" {
		result := notify("Testmeldung · Flottenlog", q.Options, true)
		h.Set("Content-Type", "application/json")
		json.NewEncoder(w).Encode(map[string]string{"Test": result})
		return
	}
	mu.Lock()
	switch q.Action {
	case "overlay":
		toggleOverlay()

	case "settings":
		o := q.Options
		if !match("^#[0-9a-fA-F]{6}$", o.Color) || o.Opacity < 40 || o.Opacity > 100 || o.Lead < 0 || o.Lead > 180 || o.BuffLead < 5 || o.BuffLead > 120 {
			mu.Unlock()
			http.Error(w, "Werte prüfen", 400)
			return
		}
		buf, _ := json.Marshal(o)
		if os.WriteFile(path, buf, 0600) != nil {
			mu.Unlock()
			http.Error(w, "Einstellungen nicht gespeichert", 500)
			return
		}
		view.Options = o
		syncData(Command{Action: "sync"})
	default:
		syncData(q)
	}
	result := view
	view.Result = ""
	mu.Unlock()
	h.Set("Content-Type", "application/json")
	json.NewEncoder(w).Encode(result)
}
func main() {
	os.MkdirAll(dir, 0700)
	if b, e := os.ReadFile(path); e == nil {
		json.Unmarshal(b, &view.Options)
	}
	view.Error = "Verbindung wird aufgebaut …"
	publish()
	l, e := net.Listen("tcp4", "127.0.0.1:0")
	if e != nil {
		return
	}
	host = l.Addr().String()
	b := make([]byte, 32)
	rand.Read(b)
	token = hex.EncodeToString(b)
	url = "http://" + host + "/#" + token
	go (&http.Server{Handler: http.HandlerFunc(handler), ReadHeaderTimeout: 4 * time.Second}).Serve(l)
	go func() {
		for i := 0; ; i++ {
			mu.Lock()
			if i%30 == 0 {
				syncData(Command{Action: "sync"})
			} else {
				alarms(time.Now().Unix())
			}
			mu.Unlock()
			time.Sleep(time.Second)
		}
	}()
	run()
}
