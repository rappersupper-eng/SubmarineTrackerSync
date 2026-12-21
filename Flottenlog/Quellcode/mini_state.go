package main

import (
	"os"
	"path/filepath"
)

// Only explicit user actions change this preference. Game visibility and
// shutdown never write it. All access happens on the Windows tray thread.
type miniPreference struct {
	file    string
	enabled bool
}

func loadMiniPreference(root string) miniPreference {
	p := miniPreference{file: filepath.Join(root, "mini-enabled.txt")}
	b, err := os.ReadFile(p.file)
	p.enabled = err == nil && string(b) == "1"
	return p
}

func (p *miniPreference) set(enabled bool) error {
	p.enabled = enabled
	value := "0"
	if enabled {
		value = "1"
	}
	return os.WriteFile(p.file, []byte(value), 0600)
}

func (p miniPreference) visible(gameOpen bool) bool {
	return p.enabled && !gameOpen
}
