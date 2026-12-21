package main

import (
	"fmt"
	"math"
	"strconv"
)

// An unknown reading is distinct from a confirmed empty or expired slot.
type miniLines struct {
	boats, buff string
	ready, warn, expired, showBuff bool
}

func miniTime(left int64) string {
	if left <= 0 {
		return "00:00:00"
	}
	return fmt.Sprintf("%02d:%02d:%02d", left/3600, left/60%60, left%60)
}

func summarizeMini(v *View, now int64) miniLines {
	out := miniLines{boats: "–", buff: "–", showBuff: v.Options.BuffShow}
	f := v.alarmsData
	if f == nil || v.Data == nil || v.Error != "" {
		return out
	}
	var next, end int64
	ready, measured := 0, false
	for id, g := range f.Fleet {
		for _, b := range g.Boats {
			if b.Return <= 0 || g.Pickups[strconv.FormatInt(b.Id, 10)].At >= b.Return {
				continue
			}
			if b.Return <= now {
				ready++
			} else if next == 0 || b.Return < next {
				next = b.Return
			}
		}
		b := v.Buffs[id]
		if !out.showBuff || v.BuffError != "" || !b.Enabled || b.At <= 0 || b.At > now+5 {
			continue
		}
		// A stored deadline remains useful after the 15 minute freshness window.
		if len(b.Slots) == 0 {
			end, measured = 0, true
		}
		for _, slot := range b.Slots {
			if !measured || slot.End < end {
				end, measured = slot.End, true
			}
		}
	}
	if ready > 0 {
		out.boats = fmt.Sprintf("%d/%d bereit", ready, 4*len(f.Fleet))
		out.ready = true
	} else if next > 0 {
		out.boats = miniTime(next-now)
	}
	if measured {
		out.buff = miniTime(end-now)
		out.expired = end <= now
		out.warn = !out.expired && end-now <= int64(v.Options.BuffLead)*60
	}
	return out
}

// Two-second cycle. Keep the text readable even at minimum brightness.
func miniRed(ms int64) uint32 {
	level := (1-math.Cos(math.Pi*float64(ms%2000)/1000))/2
	return 0xff0000 | uint32(65+80*level)*0x101
}
