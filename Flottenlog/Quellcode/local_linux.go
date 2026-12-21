package main

import (
	"fmt"
	"os"
)

var notices []string

func notify(s string, o Options, test bool) string {
	notices = append(notices, s)
	if o.Popup {
		return "Test-Popup"
	}
	return "Test-Windows"
}
func run()          { fmt.Println(url); select {} }
func quit()         { os.Exit(0) }
func toggleOverlay() {}
