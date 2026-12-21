package main

import (
	"encoding/json"
	"os"
	"path/filepath"
	"runtime"
	"syscall"
	"time"
	"unsafe"
)

// All HWND and GDI work runs on the tray message thread.
var miniHWND uintptr
var miniLast miniLines
var miniOptions Options
var miniColor uint32
var miniValid bool
var miniGDI = syscall.NewLazyDLL("gdi32.dll")
var miniPosition = filepath.Join(dir, "mini-position.json")

const miniWidth = 196

func miniHeight(o Options) int {
	if o.BuffShow { return 53 }
	return 29
}

//go:uintptrescapes
func gdiCall(name string, args ...uintptr) uintptr {
	v, _, _ := miniGDI.NewProc(name).Call(args...)
	return v
}

func saveMiniPosition(h uintptr) {
	var rect [4]int32
	if call("GetWindowRect",h,uintptr(unsafe.Pointer(&rect))) != 0 {
		b, _ := json.Marshal(rect[:2])
		_ = os.WriteFile(miniPosition,b,0600)
	}
}

var miniPref miniPreference
var gameWindowClass = str("FFXIVGAME")

func toggleMini() {
	if err := miniPref.set(!miniPref.enabled); err != nil {
		ownPopup("Mini-Overlay: Einstellung für den nächsten Start konnte nicht gespeichert werden.")
	}
	updateMiniVisibility()
}

func updateMiniVisibility() {
	if !miniPref.enabled && miniHWND == 0 { return }
	// Find the game on this desktop even when minimized or out of focus.
	// The launcher has a different window class.
	gameOpen := call("FindWindowW", uintptr(unsafe.Pointer(gameWindowClass)), 0) != 0
	if !miniPref.visible(gameOpen) {
		if miniHWND != 0 {
			saveMiniPosition(miniHWND)
			call("DestroyWindow", miniHWND)
		}
		return
	}
	if miniHWND != 0 { return }
	v := published.Load()
	if v == nil { return }
	height := miniHeight(v.Options)
	var work [4]int32
	call("SystemParametersInfoW",48,0,uintptr(unsafe.Pointer(&work)),0)
	pos := [2]int32{max(work[0],work[2]-miniWidth-32),work[1]+48}
	var saved [2]int32
	if b,err:=os.ReadFile(miniPosition); err==nil && json.Unmarshal(b,&saved)==nil {
		rect := [4]int32{saved[0],saved[1],saved[0]+miniWidth,saved[1]+int32(height)}
		var info [10]int32
		info[0]=40
		monitor:=call("MonitorFromRect",uintptr(unsafe.Pointer(&rect)),0)
		if monitor!=0 && call("GetMonitorInfoW",monitor,uintptr(unsafe.Pointer(&info)))!=0 {
			pos[0]=max(info[5],min(saved[0],info[7]-miniWidth))
			pos[1]=max(info[6],min(saved[1],info[8]-int32(height)))
		}
	}
	instance,_,_:=syscall.NewLazyDLL("kernel32.dll").NewProc("GetModuleHandleW").Call(0)
	// WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, WS_POPUP.
	miniHWND=call("CreateWindowExW",0x08080080,uintptr(unsafe.Pointer(str("Flottenlog.Private.1"))),
		uintptr(unsafe.Pointer(str("Flottenlog Mini"))),0x80000000,
		uintptr(pos[0]),uintptr(pos[1]),miniWidth,uintptr(height),0,0,instance,0)
	if miniHWND==0 { return }
	miniValid=false
	refreshMini()
	call("ShowWindow",miniHWND,4)
	call("SetTimer",miniHWND,71,80,0)
}

func miniProc(h,m,w,l uintptr) uintptr {
	switch m {
	case 0x84: // WM_NCHITTEST
		if miniOptions.Pass { return ^uintptr(0) }
		return 2 // HTCAPTION: native drag on text
	case 0x232:
		saveMiniPosition(h)
		return 0
	case 0x113:
		refreshMini()
		return 0
	case 0xa5,16: // right click on caption or WM_CLOSE
		toggleMini()
		return 0
	case 2:
		call("KillTimer",h,71)
		miniHWND=0
		miniValid=false
		return 0
	}
	return call("DefWindowProcW",h,m,w,l)
}

func refreshMini() {
	v := published.Load()
	if miniHWND==0 || v==nil { return }
	now:=time.Now()
	lines:=summarizeMini(v,now.Unix())
	o:=v.Options
	var red uint32
	if lines.expired { red=miniRed(now.UnixMilli()) }
	if miniValid && miniOptions==o && miniLast==lines && miniColor==red { return }
	if !miniValid || miniOptions!=o {
		style:=uintptr(0x08080080)
		if o.Pass { style|=32 }
		call("SetWindowLongW",miniHWND,^uintptr(19),style)
		z:=^uintptr(1)
		if o.Pin { z=^uintptr(0) }
		call("SetWindowPos",miniHWND,z,0,0,miniWidth,uintptr(miniHeight(o)),0x32)
	}
	miniOptions,miniLast,miniColor=o,lines,red
	miniValid=drawMini(lines,o,red)
}

// Draw a grayscale glyph mask into a top-down DIB, then generate premultiplied
// BGRA pixels. Transparent areas have zero alpha, including between the rows.
func drawMini(s miniLines,o Options,red uint32) bool {
	const width = miniWidth
	height:=miniHeight(o)
	dc:=gdiCall("CreateCompatibleDC",0)
	if dc==0 { return false }
	defer gdiCall("DeleteDC",dc)
	bmi:=[11]int32{40,width,-int32(height),1|32<<16}
	var bits unsafe.Pointer
	bmp:=gdiCall("CreateDIBSection",dc,uintptr(unsafe.Pointer(&bmi)),0,uintptr(unsafe.Pointer(&bits)),0,0)
	if bmp==0 || bits==nil { return false }
	defer gdiCall("DeleteObject",bmp)
	old:=gdiCall("SelectObject",dc,bmp)
	defer gdiCall("SelectObject",dc,old)
	font:=gdiCall("CreateFontW",^uintptr(18),0,0,0,700,0,0,0,1,0,0,4,0,uintptr(unsafe.Pointer(str("Segoe UI"))))
	if font==0 { return false }
	defer gdiCall("DeleteObject",font)
	prev:=gdiCall("SelectObject",dc,font)
	defer gdiCall("SelectObject",dc,prev)
	pixels:=unsafe.Slice((*uint32)(bits),width*height)
	clear(pixels)
	gdiCall("SetBkMode",dc,1)
	gdiCall("SetTextColor",dc,0xffffff)
	draw:=func(label string,y int32,right bool){
		r:=[4]int32{5,y,75,y+24}
		flags:=uintptr(0x824)
		if right { r[0],r[2]=76,width-5; flags|=2 }
		call("DrawTextW",dc,uintptr(unsafe.Pointer(str(label))),^uintptr(0),uintptr(unsafe.Pointer(&r)),flags)
	}
	draw("Boote",2,false)
	draw(s.boats,2,true)
	if s.showBuff {
		draw("Buff",26,false)
		draw(s.buff,26,true)
	}
	gdiCall("GdiFlush")
	mask:=make([]byte,len(pixels))
	for i,p:=range pixels { mask[i]=byte(p) }
	for i:=range pixels {
		x,y:=i%width,i/width
		fg:=uint32(mask[i])
		a:=fg
		for dy:=-2;dy<=2;dy++ {
			if y+dy<0 || y+dy>=height { continue }
			for dx:=-2;dx<=2;dx++ {
				if x+dx>=0 && x+dx<width && dx*dx+dy*dy<=5 {
					a=max(a,uint32(mask[i+dy*width+dx]))
				}
			}
		}
		color:=uint32(0xffffff)
		if y<26 {
			if x>=76 && s.ready { color=0x44f095 }
		} else if s.expired { color=red
		} else if x>=76 {
			color=0x65ef9e
			if s.warn { color=0xffac41 }
			if s.buff=="–" { color=0xffffff }
		}
		pixels[i]=a<<24 | ((color>>16)*fg/255)<<16 | (((color>>8)&255)*fg/255)<<8 | (color&255)*fg/255
	}
	size:=[2]int32{width,int32(height)}
	src:=[2]int32{}
	blend:=[4]byte{0,0,byte(max(40,min(o.Opacity,100))*255/100),1}
	ok:=call("UpdateLayeredWindow",miniHWND,0,0,uintptr(unsafe.Pointer(&size)),dc,uintptr(unsafe.Pointer(&src)),0,uintptr(unsafe.Pointer(&blend)),2)
	runtime.KeepAlive(bits)
	return ok!=0
}
