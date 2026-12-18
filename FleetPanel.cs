using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private string OverlayTitle(long utc)
    {
        if (!active || state==null) return "U-Boote";
        var first=state.Team.Select(kv=>(Fc:kv.Key,G:kv.Value,B:Voyages.Next(kv.Value,utc)))
            .Where(x=>x.B!=null).OrderBy(x=>x.B!.Return).FirstOrDefault();
        if (first.B==null) return "U-Boote";
        var name=config.ShowName?"  ·  "+BoatName(first.Fc,first.G,first.B):"";
        var time=config.ShowTime?"  ·  "+Time(first.B.Return,utc):"";
        // Keep user-provided names from terminating the visible ImGui title.
        return $"Nächste Rückkehr  ·  {Label(first.Fc,first.G)}{name}{time}".Replace('#','＃');
    }

    private void DrawOverlay()
    {
        var flags=config.OverlayPinned?ImGuiWindowFlags.NoMove|ImGuiWindowFlags.NoResize:ImGuiWindowFlags.None;
        var unit=Unit;
        ImGui.SetNextWindowBgAlpha(config.BackgroundAlpha);
        if (resetBounds) ImGui.SetNextWindowPos(new Vector2(80,80),ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(43*unit,40*unit),resetBounds?ImGuiCond.Always:ImGuiCond.FirstUseEver);
        resetBounds=false;
        ImGui.SetNextWindowSizeConstraints(new Vector2(20*unit*config.TextScale,9*unit),new Vector2(float.MaxValue));
        var utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (ImGui.Begin($"{OverlayTitle(utc)}###sts-overlay",ref overlay,flags))
        {
            ImGui.SetWindowFontScale(config.TextScale);
            ImGui.PushTextWrapPos(0);
            PinControl();
            if (state!=null && active)
            {
                if (ImGui.GetContentRegionAvail().X>25*Unit) ImGui.SameLine();
                DrawHealth();
                var groups=state.Team.Values;
                Hint($"{groups.Count} FCs  ·  {groups.Sum(g=>g.Boats.Length)} Boote  ·  {groups.Sum(g=>Voyages.Ready(g,utc))} bereit");
                StockWarnings();
                FleetView(true);
                if (config.ShowNotes) OverlayNotes();
            }
            else Hint(active?"Verbindung unter /sm prüfen":"SubmarineTracker inaktiv");
            ImGui.PopTextWrapPos();
        }
        ImGui.End();
    }

    private string BoatName(ulong id,Group g,Boat b)=>g.Labels?.GetValueOrDefault(b.Id)??
        state?.Local.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(b.Id)??$"Boot {Array.IndexOf(g.Boats,b)+1}";

    private void FleetView(bool compact)
    {
        if (state==null) { if (!compact) ConnectHint(); return; }
        if (state.Team.Count==0) { Hint("Keine FC zugewiesen."); return; }
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var (id,g) in state.Team.OrderBy(kv=>Voyages.Next(kv.Value,now)?.Return??uint.MaxValue))
        {
            var next=Voyages.Next(g,now);
            var ready=Voyages.Ready(g,now);
            var summary=next!=null && (!compact || config.ShowTime)?$"   ·   {Time(next.Return,now)}":"";
            bool focus=!compact && focusCompany==id;
            if (focus) ImGui.SetNextItemOpen(true,ImGuiCond.Always);
            bool expanded=ImGui.CollapsingHeader($"{Label(id,g)}    ·    {ready}/{g.Boats.Length} bereit{summary}###fleet{id}",ImGuiTreeNodeFlags.DefaultOpen);
            if (focus) { ImGui.SetScrollHereY(.1f); focusCompany=0; }
            if (expanded) BoatTable(id,g,now,compact);
        }
    }

    private void BoatTable(ulong fc,Group g,long now,bool compact)
    {
        bool name=!compact || config.ShowName,rank=!compact || config.ShowRank,
             wear=!compact || config.ShowCondition,bar=!compact || config.ShowProgress,
             time=!compact || config.ShowTime,who=!compact || config.ShowPickup;
        int n=(name?1:0)+(rank?1:0)+(wear?1:0)+(bar?1:0)+(time?1:0)+(who?1:0);
        if (n==0) { Hint("Alle Spalten ausgeblendet • /sm → Overlay"); return; }
        var flags=ImGuiTableFlags.RowBg|ImGuiTableFlags.BordersInnerH|ImGuiTableFlags.Resizable|ImGuiTableFlags.ScrollX;
        var w=Unit;
        var width=(name?9:0)+(rank?3:0)+(wear?6:0)+(bar?8:0)+(time?6:0)+(who?8:0);
        if (!ImGui.BeginTable($"fleetgrid{fc}-{n}-{name}-{rank}-{wear}-{bar}-{time}-{who}",n,flags,
            new Vector2(0,(g.Boats.Length+1)*(w+11)+ImGui.GetStyle().ScrollbarSize+6),
            Math.Max(ImGui.GetContentRegionAvail().X,width*w))) return;
        void Column(string title,float weight)=>ImGui.TableSetupColumn(title,ImGuiTableColumnFlags.WidthStretch,weight);
        if (name) Column("U-Boot",9);
        if (rank) Column("Lv.",3);
        if (wear) Column("Zustand",6);
        if (bar) Column("Fortschritt",8);
        if (time) Column("Rückkehr",6);
        if (who) Column("Melder",8);
        ImGui.TableHeadersRow();
        foreach (var boat in g.Boats)
        {
            var report=g.Pickups?.GetValueOrDefault(boat.Id);
            var collected=Voyages.Collected(g,boat);
            ImGui.TableNextRow();
            if (name)
            {
                ImGui.TableNextColumn();
                var label=BoatName(fc,g,boat);
                Glyph(Page.Boats,ImGui.GetCursorScreenPos(),w);
                ImGui.Dummy(new Vector2(w,w)); ImGui.SameLine();
                Line(label); Tip(label);
            }
            if (rank) { ImGui.TableNextColumn(); Line(boat.Rank.ToString()); }
            if (wear)
            {
                ImGui.TableNextColumn();
                int? value=g.Condition!=null && g.Condition.TryGetValue(boat.Id,out var raw)?raw:null;
                Tint(value is <=6000?new Vector4(1,.72f,.24f,1):Vector4.One,Durability.Display(value));
                Tip("Aktuelle Haltbarkeit des schwächsten Bauteils");
            }
            if (bar)
            {
                ImGui.TableNextColumn();
                if (collected) Hint("–"); else ProgressBar(fc,boat,now);
            }
            if (time)
            {
                ImGui.TableNextColumn();
                Tint(collected || boat.Return==0?Muted:boat.Return<=now?config.ReadyColor:config.SailingColor,
                    collected?"Abgeholt":Time(boat.Return,now));
                if (boat.Return>0) Tip($"Rückkehr am {DateTimeOffset.FromUnixTimeSeconds(boat.Return).ToLocalTime():dd.MM. HH:mm:ss}");
            }
            if (who)
            {
                ImGui.TableNextColumn();
                Line(report==null?"–":state?.Members.GetValueOrDefault(report.Member)??report.By);
                if (report!=null) Tip(ReportText(report));
            }
        }
        ImGui.EndTable();
    }
}
