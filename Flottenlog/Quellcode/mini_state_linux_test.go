package main

import "testing"

func TestMiniRestoreAndPause(t *testing.T) {
	root := t.TempDir()
	p := loadMiniPreference(root)
	if p.visible(false) || p.visible(true) {
		t.Fatal("first start should preserve manual opening")
	}
	if err := p.set(true); err != nil {
		t.Fatal(err)
	}
	for i, gameOpen := range []bool{false, true, true, false, true} {
		if p.visible(gameOpen) == gameOpen {
			t.Fatalf("unexpected visibility at step %d", i)
		}
	}
	// Restart while the game is still running, then close the game.
	p = loadMiniPreference(root)
	if p.visible(true) || !p.visible(false) {
		t.Fatal("game suppression must not overwrite the last user choice")
	}
	if err := p.set(false); err != nil {
		t.Fatal(err)
	}
	p = loadMiniPreference(root)
	if p.visible(true) || p.visible(false) {
		t.Fatal("manual close must persist")
	}
}
