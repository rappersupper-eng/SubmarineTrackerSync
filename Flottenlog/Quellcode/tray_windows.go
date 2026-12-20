package main

import (
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"strings"
	"sync/atomic"
	"syscall"
	"time"
	"unsafe"
)

var u = syscall.NewLazyDLL("user32.dll")

//go:uintptrescapes
func call(n string, a ...uintptr) uintptr { r, _, _ := u.NewProc(n).Call(a...); return r }
func str(s string) *uint16                { p, _ := syscall.UTF16PtrFromString(s); return p }

type iconData struct {
	Size               uint32
	Wnd                uintptr
	ID, Flags, Message uint32
	Icon               uintptr
	Tip                [128]uint16
	State, Mask        uint32
	Info               [256]uint16
	Timeout            uint32
	Title              [64]uint16
	Kind               uint32
	Guid               [16]byte
	Balloon            uintptr
}

var wnd atomic.Uintptr
var appIcon atomic.Uintptr

func icon(op uintptr, s string, sound bool) bool {
	d := iconData{Wnd: wnd.Load(), ID: 1, Flags: 7, Message: 0x8100, Icon: appIcon.Load()}
	d.Size = uint32(unsafe.Sizeof(d))
	copy(d.Tip[:], syscall.StringToUTF16("Flottenlog • Öffnen / Rechtsklick zum Beenden"))
	if op == 1 {
		d.Flags = 16
		d.Kind = 1
		if !sound {
			d.Kind |= 16
		}
		copy(d.Info[:255], syscall.StringToUTF16(strings.ReplaceAll(s, "\x00", "")))
		copy(d.Title[:], syscall.StringToUTF16("Flottenlog"))
	}
	r, _, _ := syscall.NewLazyDLL("shell32.dll").NewProc("Shell_NotifyIconW").Call(op, uintptr(unsafe.Pointer(&d)))
	runtime.KeepAlive(&d)
	return r != 0
}

var trayReady = make(chan struct{})
var shown atomic.Uint64
var tell = make(chan string, 16)
var popup uintptr

func popupWindow(h uintptr, s string) {
	var rect [4]int32
	if call("SystemParametersInfoW", 48, 0, uintptr(unsafe.Pointer(&rect[0])), 0) == 0 {
		rect[2] = int32(call("GetSystemMetrics", 0))
		rect[3] = int32(call("GetSystemMetrics", 1))
	}
	if popup != 0 {
		call("DestroyWindow", popup)
	}
	lines := strings.Split(s, "\n")
	if len(lines) > 5 {
		lines = append(lines[:5], "… weitere Meldungen in Flottenlog")
	}
	height := 88 + 30*len(lines)
	message := "\r\nFlottenlog\r\n\r\n" + strings.Join(lines, "\r\n")
	// Topmost tool window without taking focus from the game.
	popup = call("CreateWindowExW", 0x08000088, uintptr(unsafe.Pointer(str("STATIC"))), uintptr(unsafe.Pointer(str(message))), 0x80800081, uintptr(rect[2]-410), uintptr(rect[3]-int32(height)-18), 392, uintptr(height), h, 0, 0, 0)
	if popup == 0 {
		return
	}
	font, _, _ := syscall.NewLazyDLL("gdi32.dll").NewProc("GetStockObject").Call(17)
	call("SendMessageW", popup, 0x30, font, 1)
	call("ShowWindow", popup, 4)
	call("SetTimer", h, 42, 9000, 0)
}
func ownPopup(s string) bool {
	select {
	case tell <- s:
		return call("PostMessageW", wnd.Load(), 0x8101, 0, 0) != 0
	default:
		return false
	}
}
func notify(s string, o Options, test bool) string {
	select {
	case <-trayReady:
	case <-time.After(3 * time.Second):
		return "Infobereich nicht bereit. Flottenlog neu starten."
	}
	s = strings.ReplaceAll(s, "\x00", "")
	audio := "Ton aus."
	if o.Sound {
		w := o.Wav
		var played uintptr
		play := syscall.NewLazyDLL("winmm.dll").NewProc("PlaySoundW")
		if len(w) > 3 && w[1] == 58 && filepath.IsAbs(w) && strings.HasSuffix(strings.ToLower(w), ".wav") && !strings.ContainsRune(w, 0) {
			played, _, _ = play.Call(uintptr(unsafe.Pointer(str(w))), 0, 0x20003)
		}
		audio = "WAV gestartet."
		if played == 0 {
			played, _, _ = play.Call(uintptr(unsafe.Pointer(str("SystemAsterisk"))), 0, 0x10001)
			audio = "Systemton angefordert."
			if w != "" {
				audio = "WAV nicht verfügbar. Systemton angefordert."
			}
			if played == 0 {
				audio = "Ton konnte nicht gestartet werden."
			}
		}
	}
	if o.Popup {
		if ownPopup(s) {
			return "Flottenlog-Popup angefordert. " + audio
		}
		return "Popup fehlgeschlagen. " + audio
	}
	seq := shown.Load()
	ok := icon(1, s, false)
	if !ok {
		icon(0, "", false)
		ok = icon(1, s, false)
	}
	if !ok {
		if ownPopup(s) {
			return "Windows hat die Meldung abgelehnt. Flottenlog-Popup angefordert. " + audio
		}
		return "Windows-Meldung und Popup fehlgeschlagen. " + audio
	}
	if test {
		for i := 0; i < 22; i++ {
			time.Sleep(100 * time.Millisecond)
			if shown.Load() != seq {
				return "Windows hat eine Anzeige bestätigt. " + audio
			}
		}
		if ownPopup(s) {
			return "Keine Anzeigebestätigung von Windows. Flottenlog-Popup angefordert. " + audio
		}
		return "Keine Anzeigebestätigung von Windows. Popup fehlgeschlagen. " + audio
	}
	time.AfterFunc(2200*time.Millisecond, func() {
		if shown.Load() == seq {
			ownPopup(s)
		}
	})
	return "An Windows übergeben. Ohne Anzeigebestätigung folgt das Flottenlog-Popup. " + audio
}
func quit() { call("PostMessageW", wnd.Load(), 16, 0, 0) }
func open() {
	for _, p := range []string{"ProgramFiles(x86)", "ProgramFiles", "LOCALAPPDATA"} {
		exe := filepath.Join(os.Getenv(p), "Microsoft", "Edge", "Application", "msedge.exe")
		if _, e := os.Stat(exe); e == nil {
			if exec.Command(exe, "--app="+url, "--window-size=1220,820").Start() == nil {
				return
			}
		}
	}
	syscall.NewLazyDLL("shell32.dll").NewProc("ShellExecuteW").Call(0, 0, uintptr(unsafe.Pointer(str(url))), 0, 0, 1)
}
func pin(o Options) {
	for i := 0; i < 20; i++ {
		found := false
		for h := call("GetTopWindow", 0); h != 0; h = call("GetWindow", h, 2) {
			var b [512]uint16
			call("GetWindowTextW", h, uintptr(unsafe.Pointer(&b[0])), 512)
			if !strings.Contains(syscall.UTF16ToString(b[:]), "Flottenlog Mini "+token[:8]) {
				continue
			}
			z := ^uintptr(1)
			if o.Pin {
				z = ^uintptr(0)
			}
			call("SetWindowPos", h, z, 0, 0, 0, 0, 19)
			style := call("GetWindowLongW", h, ^uintptr(19))
			if o.Pass {
				style |= 32
			} else {
				style &^= 32
			}
			call("SetWindowLongW", h, ^uintptr(19), style|0x80000)
			call("SetLayeredWindowAttributes", h, 0, uintptr(o.Opacity*255/100), 2)
			found = true
			break
		}
		if found || o.Color == "" {
			return
		}
		time.Sleep(150 * time.Millisecond)
	}
}
func run() {
	runtime.LockOSThread()
	title := str("Flottenlog.Private.1")
	if w := call("FindWindowW", 0, uintptr(unsafe.Pointer(title))); w != 0 {
		call("PostMessageW", w, 0x8100, 0, 514)
		return
	}
	var wc struct {
		Style                               uint32
		Proc                                uintptr
		C, W                                int32
		Instance, Icon, Cursor, Brush, Menu uintptr
		Name                                *uint16
	}
	wc.Name = title
	wc.Instance, _, _ = syscall.NewLazyDLL("kernel32.dll").NewProc("GetModuleHandleW").Call(0)
	wc.Icon = call("LoadIconW", wc.Instance, 1)
	if wc.Icon == 0 {
		wc.Icon = call("LoadIconW", 0, 32516)
	}
	appIcon.Store(wc.Icon)
	restart := call("RegisterWindowMessageW", uintptr(unsafe.Pointer(str("TaskbarCreated"))))
	wc.Proc = syscall.NewCallback(func(h, m, w, l uintptr) uintptr {
		if restart != 0 && m == restart {
			icon(0, "", false)
			return 0
		}
		if m == 0x8101 {
			select {
			case s := <-tell:
				popupWindow(h, s)
			default:
			}
			return 0
		}
		if m == 0x113 && w == 42 {
			call("KillTimer", h, 42)
			if popup != 0 {
				call("DestroyWindow", popup)
				popup = 0
			}
			return 0
		}
		if m == 0x8100 {
			switch l {
			case 0x402:
				shown.Add(1)
			case 514, 1029:
				go open()
			case 517:
				menu := call("CreatePopupMenu")
				call("AppendMenuW", menu, 0, 1, uintptr(unsafe.Pointer(str("Öffnen"))))
				call("AppendMenuW", menu, 0, 2, uintptr(unsafe.Pointer(str("Beenden"))))
				var pos [2]int32
				call("GetCursorPos", uintptr(unsafe.Pointer(&pos)))
				call("SetForegroundWindow", h)
				switch call("TrackPopupMenu", menu, 258, uintptr(pos[0]), uintptr(pos[1]), 0, h, 0) {
				case 1:
					go open()
				case 2:
					quit()
				}
				call("DestroyMenu", menu)
			}
			return 0
		}
		if m == 16 {
			pin(Options{Opacity: 100})
			icon(2, "", false)
			call("PostQuitMessage", 0)
			return 0
		}
		return call("DefWindowProcW", h, m, w, l)
	})
	call("RegisterClassW", uintptr(unsafe.Pointer(&wc)))
	h := call("CreateWindowExW", 0, uintptr(unsafe.Pointer(title)), uintptr(unsafe.Pointer(title)), 0, 0, 0, 0, 0, 0, 0, wc.Instance, 0)
	if h == 0 {
		return
	}
	wnd.Store(h)
	icon(0, "", false)
	close(trayReady)
	go open()
	var msg [8]uintptr
	for int32(call("GetMessageW", uintptr(unsafe.Pointer(&msg)), 0, 0, 0)) > 0 {
		call("TranslateMessage", uintptr(unsafe.Pointer(&msg)))
		call("DispatchMessageW", uintptr(unsafe.Pointer(&msg)))
	}
}
