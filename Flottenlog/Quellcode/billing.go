package main

import (
	"encoding/json"
	"strconv"
)

// Config files can contain Newtonsoft metadata alongside the numeric keys.
type chestSettings struct {
	UseRows                       bool
	FirstBox, SecondBox, Overflow int
	Tabs                          map[string]json.RawMessage
}

func lootPages(data json.RawMessage) map[string][]int { return scopedPages(data, nil) }

func scopedPages(data json.RawMessage, fleet *Fleet) map[string][]int {
	var rules map[string]json.RawMessage
	if len(data) == 0 {
		data = json.RawMessage("{}")
	}
	if json.Unmarshal(data, &rules) != nil {
		rules = nil
	}
	result := map[string][]int{}
	for fc, raw := range rules {
		id, err := strconv.ParseUint(fc, 10, 64)
		if err != nil || id == 0 {
			continue
		}
		r := chestSettings{FirstBox: 1}
		result[fc] = []int{}
		if json.Unmarshal(raw, &r) != nil || string(raw) == "null" {
			continue
		}
		n := 5
		if fleet != nil && fleet.Stock[fc].PageCount > 0 {
			n = fleet.Stock[fc].PageCount
		}
		result[fc] = r.pages(n)
	}
	if fleet != nil {
		for fc, s := range fleet.Stock {
			if s.LayoutVersion > 0 {
				n := s.PageCount
				if n == 0 {
					n = 5
				}
				pages := []int{}
				prev := 0
				for _, tab := range s.TeamPages {
					if tab <= prev || tab > n || n > 5 || n == 2 {
						pages = []int{}
						break
					}
					pages = append(pages, tab)
					prev = tab
				}
				result[fc] = pages
				continue
			}
			if _, has := result[fc]; !has && s.PageCount > 0 && s.PageCount < 5 {
				result[fc] = chestSettings{}.pages(s.PageCount)
			}
		}
	}
	return result
}
func (r chestSettings) pages(n int) []int {
	none := []int{}
	if n != 1 && n != 3 && n != 4 && n != 5 {
		return none
	}
	if r.UseRows && (r.FirstBox < 1 || r.FirstBox > n || r.SecondBox < 0 || r.SecondBox > n || r.FirstBox == r.SecondBox ||
		r.Overflow < 0 || r.Overflow > n || r.Overflow > 0 && (r.Overflow == r.FirstBox || r.Overflow == r.SecondBox)) {
		return none
	}
	var used [6]bool
	for id := 22500; id <= 22507; id++ {
		tab := 0
		if raw, ok := r.Tabs[strconv.Itoa(id)]; ok && (string(raw) == "null" || json.Unmarshal(raw, &tab) != nil) {
			return none
		}
		if tab < -1 || tab > n {
			return none
		}
		if tab == -1 {
			continue
		}
		if tab > 0 && r.UseRows && tab != r.FirstBox && tab != r.SecondBox {
			return none
		}
		if tab == 0 && r.UseRows {
			tab = r.FirstBox
			if id >= 22504 && r.SecondBox != 0 {
				tab = r.SecondBox
			}
			if r.Overflow > 0 {
				used[r.Overflow] = true
			}
		}
		if tab == 0 {
			for i := 1; i <= n; i++ {
				used[i] = true
			}
		} else {
			used[tab] = true
		}
	}
	out := []int{}
	for i := 1; i <= n; i++ {
		if used[i] {
			out = append(out, i)
		}
	}
	return out
}
