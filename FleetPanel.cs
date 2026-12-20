using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private string OverlayTitle(long utc,out int readyCount)
    {
        readyCount=0;
        if (!active || state==null) return "U-Boote";
        var team=state.Team;
        var summary=Voyages.OverlayStatus(team,utc);
        readyCount=summary.Ready;
        var readyLabel=summary.Companies==1?Label(summary.First,team[summary.First]):"";
        var next=summary.Next;
        var id=summary.NextFc;
        var nextLabel=next!=null?Label(id,team[id]):"";
        var name=next!=null && config.ShowName?BoatName(id,team[id],next):"";
        var time=next!=null && config.ShowTime?Time(next.Return,utc):"";
        return summary.Title(readyLabel,nextLabel,name,time);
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
        var title=OverlayTitle(utc,out int readyCount);
        if (ImGui.Begin($"{title}###sts-overlay",ref overlay,flags))
        {
            ImGui.SetWindowFontScale(config.TextScale);
            ImGui.PushTextWrapPos(0);
            PinControl();
            if (state!=null && active)
            {
                if (ImGui.GetContentRegionAvail().X>33*Unit) ImGui.SameLine();
                DrawHealth();
                if(config.AutomationEnabled && !AutomationRunning && travelNotice!="") Hint(travelNotice);
                if(config.AutomationEnabled && safety.Locked) Hint($"Gesperrt • {safety.Reason} • unter /sauto prüfen");
                if(AutomationRunning && trip is {} live && live.Visit==null)
                    Line(TravelProgress(live));
                var groups=state.Team.Values;
                Tint(readyCount>0?config.ReadyColor:Muted,$"{readyCount} bereit  /  {groups.Sum(g=>g.Boats.Length)} Boote  /  {groups.Count} Gilden");
                if(simulate) Tint(Accent,"Testmodus • alle Gilden");
                else ImGui.Checkbox("Nur bereit",ref readyOnly);
                if(config.AutomationEnabled && ImGui.GetContentRegionAvail().X>24*Unit) ImGui.SameLine();
                if(config.AutomationEnabled && ImGui.Button("Aufträge einrichten")) AutomationLink(config.AutomationChecksEnabled?AutomationSection.Guilds:AutomationSection.Setup);
                if(!simulate && readyOnly && readyCount==0) Hint("Keine Boote bereit. Deaktiviere den Filter, um alle Gilden zu sehen.");
                if(simulate)
                {
                    Hint("Wegtest • echte Reise mit möglichen Teleportkosten. Öffnet Bootsliste und Truhe. Keine Abholung oder Einlagerung.");
                    if(AutomationRunning && trip?.Visit!=null)
                    {
                        Line(TravelProgress(trip));
                        if(ImGui.Button("Wegtest stoppen##overlay")) CancelTrip("Wegtest gestoppt.",manual:true);
                    }
                }
                StockWarnings();
                FleetView(true,utc);
                if (config.ShowNotes) OverlayNotes();
            }
            else Hint(active?"Verbindung unter /sm prüfen":"SubmarineTracker inaktiv");
            ImGui.PopTextWrapPos();
        }
        ImGui.End();
    }

    private string BoatName(ulong id,Group g,Boat b)=>g.Labels?.GetValueOrDefault(b.Id)??
        state?.Local.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(b.Id)??$"Boot {Array.IndexOf(g.Boats,b)+1}";

    private void FleetView(bool compact,long? snapshot=null)
    {
        if (state==null) { if (!compact) ConnectHint(); return; }
        if (state.Team.Count==0) { Hint("Keine FC zugewiesen."); return; }
        var now=snapshot??DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var (id,g) in state.Team.OrderBy(kv=>Voyages.Next(kv.Value,now)?.Return??uint.MaxValue))
        {
            var next=Voyages.Next(g,now);
            var ready=Voyages.Ready(g,now);
            if(compact && !simulate && readyOnly && ready==0) continue;
            if(compact) ImGui.Spacing();
            var summary=next!=null && (!compact || config.ShowTime)?$"   ·   {Time(next.Return,now)}":"";
            bool focus=!compact && focusCompany==id;
            if (focus) ImGui.SetNextItemOpen(true,ImGuiCond.Always);
            bool expanded=ImGui.CollapsingHeader($"{Label(id,g)}    ·    {ready}/{g.Boats.Length} bereit{summary}###fleet{id}",ImGuiTreeNodeFlags.DefaultOpen);
            if (focus) { ImGui.SetScrollHereY(.1f); focusCompany=0; }
            if(config.AutomationEnabled && compact && simulate) DrawVisit(id);
            else if (config.AutomationEnabled && compact && ready>0) DrawGuildStart(id,ready);
            if(config.AutomationEnabled && compact && !simulate && !AutomationRunning && !safety.Running && !safety.Locked &&
                config.AutomationChecksEnabled && client.IsLoggedIn && automationPlayer.IsLoaded &&
                WorkshopTrip.IsWorkshop(client.TerritoryType) && automationPlayer.ContentId!=0 &&
                config.AutomationCharacters.GetValueOrDefault(id)==automationPlayer.ContentId && CurrentCompany()==id)
                DrawInventoryStart(id,automationPlayer.ContentId);
            if (expanded) BoatTable(id,g,now,compact);
        }
    }

    private void DrawInventoryStart(ulong fc,ulong cid)
    {
        var rules=LiveRules(fc);
        if(rules is not {Enabled:true,OnlyNew:false} || !rules.ValidLayout())
        {
            if(ImGui.Button($"Einlagerung einrichten##storage-{fc}")) AutomationLink(AutomationSection.Guilds,fc);
            Tip("Für vorhandene Beute Einlagerung freigeben, Nur neue Beute ausschalten und Boxen prüfen.");
            return;
        }
        if(!ImGui.Button($"Vorhandene Beute einlagern##inventory-{fc}-{cid}")) return;
        var order=OverlayOrder.InventoryClick(true,fc,cid,rules,LocalWorkshop(fc,cid),
            AutomationRunning || safety.Running,safety.Locked,simulate);
        if(order is {} inventory) BeginTrip(inventory);
    }

    private static string ModeText(int mode,bool storage)=>mode switch
    {
        0=>storage?"Abholen und einlagern":"Abholen • Truhe nicht freigegeben",
        1=>"Abholen ohne Einlagerung",
        2=>"Nur zur Werkstatt",
        _=>"Einstellung prüfen"
    };

    private void DrawGuildStart(ulong fc,int ready)
    {
        if(AutomationRunning || safety.Running)
        {
            if(trip?.Fc==fc) Tint(Accent,"Auftrag läuft");
            return;
        }
        if(!config.AutomationChecksEnabled) return;
        if(safety.Locked || simulate)
        {
            Hint(simulate?"Simulation aktiv • /sauto":"Gesperrt • /sauto");
            return;
        }
        var cid=config.AutomationCharacters.GetValueOrDefault(fc);
        if(cid==0)
        {
            if(ImGui.Button($"Charakter zuordnen##setup{fc}")) AutomationLink(AutomationSection.Setup,fc);
            return;
        }
        int mode=config.OverlayModes.GetValueOrDefault(fc);
        var rules=LiveRules(fc);
        bool storage=rules?.Enabled==true;
        if(mode is <0 or >2 || mode==0 && storage && !rules!.ValidLayout())
        { Hint("FC-Einstellungen unter /sauto prüfen"); return; }
        bool title=!client.IsLoggedIn;
        if(title && !TitleReady())
        { Hint("Zum Titelmenü zurückkehren und auf Lifestream warten."); return; }
        if(!title && (!automationPlayer.IsLoaded || automationPlayer.ContentId==0 || preLoginJob) ||
           InDuty || arrivals.Pending || !RouteAllowed(fc,cid) ||
           health.State(Environment.TickCount64,config.PollSeconds)!=SyncState.Connected)
        { Hint("Start gesperrt • Anmeldung und Teamabgleich prüfen"); return; }
        string action=mode==2?"Zur Werkstatt":mode==0 && storage?"Abholen + einlagern":"Abholen + entsenden";
        bool change=!title && cid!=automationPlayer.ContentId;
        string label=title?$"Anmelden • {action}":$"Start • {action}";
        bool wide=ImGui.GetContentRegionAvail().X>ImGui.CalcTextSize(label).X+17*Unit;
        float width=ImGui.GetContentRegionAvail().X-(wide?14*Unit:0);
        bool clicked=PrimaryButton($"{label}##start-{fc}-{cid}-{mode}-{storage}",width);
        Tip(mode==2?"Nur Reise zur Werkstatt dieser FC.":"Nur diese FC. AutoRetainer übernimmt Abholung, Reparatur und Entsendung.");
        if(wide) ImGui.SameLine();
        if(ImGui.Button($"Auftrag ändern##edit{fc}") && !clicked) AutomationLink(AutomationSection.Guilds,fc);
        if(mode!=2 && !(mode==0 && storage))
            Hint(storage?"Truhe aus • Auftrag ohne Einlagerung":"Truhe aus • FC-Freigabe fehlt");
        if(title) Hint("Meldet den zugewiesenen Charakter dieser Gilde an.");
        if(change) Hint("Wechselt den Charakter vor der Reise.");
        if(!clicked) return;
        var order=OverlayOrder.FromClick(clicked,fc,cid,mode,storage,rules?.ValidLayout()??false,
            ready>0 && RouteAllowed(fc,cid),AutomationRunning || safety.Running,safety.Locked,simulate);
        if(order is {} selected) BeginTrip(selected,title:title);
        else travelNotice="Start nicht übernommen. Rückkehr und Gildenfreigabe erneut prüfen.";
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
