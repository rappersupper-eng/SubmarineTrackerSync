package main

import (
	"encoding/json"
	"reflect"
	"testing"
)

func TestBilling(t *testing.T) {
	pages := lootPages(json.RawMessage(`{"$type":"meta","10":{"UseRows":true,"FirstBox":4,"SecondBox":5,"Tabs":{"$type":"meta"}},"20":{"UseRows":true,"FirstBox":2},"30":{"UseRows":true,"FirstBox":1,"Overflow":3},"40":{"Tabs":{"22500":2,"22501":5,"22502":-1,"22503":2,"22504":5,"22505":-1,"22506":-1,"22507":-1}},"50":{},"60":{"UseRows":true,"FirstBox":8},"70":{"UseRows":true,"FirstBox":3,"SecondBox":5,"Tabs":{"22504":-1,"22505":-1,"22506":-1,"22507":-1}}}`))
	want := map[string][]int{"10": {4, 5}, "20": {2}, "30": {1, 3}, "40": {2, 5}, "50": {1, 2, 3, 4, 5}, "60": {}, "70": {3}}
	if !reflect.DeepEqual(pages, want) {
		t.Fatal(pages)
	}
}

func TestCapacity(t *testing.T) {
	var data Fleet
	if err := json.Unmarshal([]byte(`{"Stock":{"10":{"PageCount":3},"20":{"PageCount":4},"30":{"PageCount":1},"40":{"PageCount":3}}}`), &data); err != nil {
		t.Fatal(err)
	}
	got := scopedPages(json.RawMessage(`{"10":{},"20":{"UseRows":true,"FirstBox":4},"40":{"Tabs":{"22500":4}}}`), &data)
	if !reflect.DeepEqual(got, map[string][]int{"10": {1, 2, 3}, "20": {4}, "30": {1}, "40": {}}) {
		t.Fatal(got)
	}
}
func TestNewMemberSharedPages(t *testing.T) {
	var data Fleet
	if err := json.Unmarshal([]byte(`{"Stock":{"10":{"LayoutVersion":1,"TeamPages":[4,5]},"20":{"LayoutVersion":2,"PageCount":3,"TeamPages":[2]},"30":{"LayoutVersion":1,"PageCount":1,"TeamPages":[4]}}}`), &data); err != nil {
		t.Fatal(err)
	}
	for _, cfg := range []string{"", `{"10":{"UseRows":true,"FirstBox":1}}`, "bad"} {
		got := scopedPages(json.RawMessage(cfg), &data)
		if !reflect.DeepEqual(got, map[string][]int{"10": {4, 5}, "20": {2}, "30": {}}) {
			t.Fatal(got)
		}
	}
}

func BenchmarkCapacity(b *testing.B) {
	var data Fleet
	json.Unmarshal([]byte(`{"Stock":{"10":{"PageCount":3},"20":{"PageCount":4}}}`), &data)
	raw := json.RawMessage(`{"10":{},"20":{"UseRows":true,"FirstBox":4}}`)
	b.ReportAllocs()
	for i := 0; i < b.N; i++ {
		scopedPages(raw, &data)
	}
}
