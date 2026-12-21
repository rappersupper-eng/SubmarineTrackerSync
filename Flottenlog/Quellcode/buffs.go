package main

import (
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"strings"
)

type CompanyAction struct {
	Id  int
	Name string
	End int64
}

type CompanyState struct {
	Enabled, Stale bool
	Revision int
	At, EmptySince int64
	Slots, Ended []CompanyAction
}

var historySession string
var history map[string]int64

func companyAlarms(now int64, fleet *Fleet) {
	if len(view.Buffs) == 0 || !match("^[a-f0-9]{64}$", view.Session) {
		return
	}
	file := filepath.Join(dir, "buffs-"+view.Session+".json")
	if historySession != view.Session || history == nil {
		historySession = view.Session
		b, _ := os.ReadFile(file)
		history = nil
		if json.Unmarshal(b, &history) != nil || history == nil {
			history = make(map[string]int64)
		}
	}
	o := view.Options
	o.Sound = o.BuffSound
	var messages []string
	emit := func(key, message string, until int64) {
		if _, seen := history[key]; !seen {
			messages = append(messages, message)
		}
		history[key] = until
	}
	for id, state := range view.Buffs {
		g, ok := fleet.Fleet[id]
		if !ok || !state.Enabled || state.At <= 0 || state.At > now+5 {
			continue
		}
		estimated := state.Stale || now-state.At >= 900
		name := g.Labels["0"]
		if name == "" {
			name = "FC " + id
		}
		if estimated {
			name += " (berechnet)"
		}
		for _, list := range [][]CompanyAction{state.Slots, state.Ended} {
			for _, b := range list {
				key := fmt.Sprintf("%s/%d/%d", id, b.Id, b.End)
				left := b.End-now
				// Ignore old expirations after a long absence or a history cleanup.
				if left <= -900 || b.End > state.At+86405 {
					continue
				}
				if left <= 0 && o.BuffExpire {
					emit(key, name+" · "+b.Name+" abgelaufen", b.End+86400)
				} else if left > 0 && o.BuffWarn && left <= int64(o.BuffLead)*60 {
					emit(key+"/warn", fmt.Sprintf("%s · %s in %d Min.", name, b.Name, (left+59)/60), b.End+86400)
				}
			}
		}
		if !estimated && o.BuffEmpty && state.EmptySince > 0 && len(state.Slots) < 2 {
			emit(fmt.Sprintf("%s/empty/%d", id, state.EmptySince), fmt.Sprintf("%s · %d von 2 Buff-Plätzen frei", name, 2-len(state.Slots)), now+86400)
		}
	}
	if len(messages) == 0 {
		return
	}
	for k, expiry := range history {
		if expiry < now { delete(history, k) }
	}
	notify(strings.Join(messages, "\n"), o, false)
	if b, err := json.Marshal(history); err == nil {
		if os.WriteFile(file+".tmp", b, 0600) == nil {
			os.Rename(file+".tmp", file)
		}
	}
}
