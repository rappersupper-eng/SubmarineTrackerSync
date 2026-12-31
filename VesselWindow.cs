using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Lumina.Excel.Sheets;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private readonly IObjectTable objects;
    private readonly ITargetManager targets;
    private bool withVessels;
    private PanelRun? panelRun;
    private bool AutomationRunning=>trip?.Running==true || panelRun!=null;
    private sealed class PanelRun(long now)
    {
        internal long Deadline=now+45000;
        internal long NextRefresh;
        internal string? Name,SecondName,DoorNote;
        internal readonly long IndoorCheck=now+3000;
        internal bool StreamMoving,IndoorTried,ApproachOnly;
        internal Vector3? Approach;
        internal int SearchCount;
        internal bool SavedTried,GardenPending,GardenUsed,LegActive,LegTried;
        internal EstatePath? SavedPath;
        internal readonly long DoorLoadUntil=now+2500;
        internal nint Panel;
        internal bool Targeted,Entrance,DoorOpened;
        internal Task? Movement,Stopping;
        internal bool Walking=>Movement!=null;
        internal EstateDoor? Exterior,RawPlot;
        internal WalkProgress Progress=new();
        internal LootGuard? Loot;
        internal Task<Vector3[]>? Path;
        internal CancellationTokenSource? Cancel;
        internal PanelHandoff? Handoff;
        internal Transfer? Chest;
        internal bool WaitingForPanel;
        internal string Status="Werkstattpult suchen";
    }

    private VesselSnapshot Snapshot(WorkshopTrip route)
    {
        var s=pi.GetIpcSubscriber<ulong,VesselSnapshot>("AutoRetainer.GetOfflineCharacterData").InvokeFunc(route.Target.CID);
        if(s==null) throw new InvalidOperationException("AutoRetainer • Charakterdaten fehlen.");
        if(route.IdentityError(s.CID,s.FCID,automationPlayer.ContentId,CurrentCompany()) is {} error)
            throw new InvalidOperationException(error);
        if(s.FCID==0 && !route.ReportedLiveFc)
        {
            route.ReportedLiveFc=true;
            safety.Note("Pult • AutoRetainer ohne FC-ID • aktive FC im Spiel bestätigt");
        }
        return s;
    }

    private void CheckPanelOptions(VesselSnapshot s,bool checkSpace=true)
    {
        if (!automationRead.Flag("AutoRetainer.GetConfig.SubsAutoResend2"))
            throw new InvalidOperationException("AutoRetainer • erneutes Entsenden beim Öffnen des Pults aktivieren.");
        if (automationRead.Flag("AutoRetainer.GetConfig.EnableAutomaticSubRegistration"))
            throw new InvalidOperationException("AutoRetainer • automatische Registrierung neuer U-Boote ausschalten.");
        if (automationRead.Flag("AutoRetainer.GetConfig.VendorItemAfterVoyage"))
            throw new InvalidOperationException("AutoRetainer • automatischen Verkauf nach Reisen ausschalten.");
        var defaults=pi.GetIpcSubscriber<CleanupPlan>("AutoRetainer.GetConfig.DefaultIMSettings").InvokeFunc();
        var plan=s.InventoryCleanupPlan==Guid.Empty ? defaults :
            pi.GetIpcSubscriber<List<CleanupPlan>>("AutoRetainer.GetConfig.AdditionalIMSettings").InvokeFunc()
                .SingleOrDefault(x=>x.GUID==s.InventoryCleanupPlan);
        if (plan==null || !plan.Safe(defaults))
            throw new InvalidOperationException("AutoRetainer • Inventarplan prüfen und Wegwerfliste leeren.");
        if (checkSpace && pi.GetIpcSubscriber<int>("AutoRetainer.PluginState.GetInventoryFreeSlotCount").InvokeFunc()<config.MinimumFreeSlots)
            throw new InvalidOperationException($"Mindestens {config.MinimumFreeSlots} freie Inventarplätze erforderlich.");
    }

    private static void ObserveMtr(Task task)
    {
        _=task.ContinueWith(t=>{ _=t.Exception; },CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }

    private void EndPanel(string message,bool manual=false)
    {
        if (panelRun is not {} run) return;
        panelRun=null;
        if(run.Entrance) trip?.Stop(message);
        travelNotice=message;
        if(message!="") safety.Note(message);
        if(message!="")
        {
            if(run.Chest?.Pending!=null)
            {
                if(safety.Running) safety.Fail(SafetyFault.Bestätigung,true);
                else if(!safety.Locked) safety.Lock("Letzte Verschiebung unbestätigt. Beide Bestände prüfen.");
            }
            else if(manual) safety.Finish(false);
            else safety.Fail(message.StartsWith("Zeitlimit",StringComparison.Ordinal) ? SafetyFault.Zeitlimit :
                run.Chest!=null ? SafetyFault.Truhe : SafetyFault.Werkstatt);
            if(safety.Locked!=config.AutomationLocked) SaveSafety();
            if(run.Chest?.Pending!=null) travelNotice+=" Letzte Bewegung unbestätigt, beide Bestände prüfen.";
            if(run.Chest!=null) DepositLog($"{trip?.Target.Name} • {travelNotice}");
        }
        try
        {
            run.Cancel?.Cancel();
            if(run.StreamMoving && IsTravelBusy())
                pi.GetIpcSubscriber<object>("Lifestream.Abort").InvokeAction();
        }
        catch { safety.Note("Abbruch von Wegsuche oder Lifestream unbestätigt"); }
        try
        {
            if(run.Movement is {} walk)
            {
                if(run.Stopping==null && (!walk.IsCompleted || automationRead.Nav.OwnRoute()))
                    run.Stopping=automationRead.Nav.Stop();
                if(run.Stopping is {} stopping)
                {
                    if(stopping.IsFaulted || stopping.IsCanceled) safety.Note("MTR-Stopp nicht bestätigt");
                    else if(!stopping.IsCompleted) safety.Note("MTR-Stopp für eigenen Auftrag angefordert");
                    ObserveMtr(stopping);
                }
                ObserveMtr(walk);
            }
        }
        catch { travelNotice+=" Bewegung in Mapping the Realm prüfen."; safety.Note("Bewegungsstopp unbestätigt"); }
        finally { run.Cancel?.Dispose(); }
        if (run.Handoff!=null)
        {
            changes.Signal(Environment.TickCount64-200);
            if (message!="") travelNotice+=" AutoRetainer separat prüfen und ggf. stoppen.";
        }
    }

    private static unsafe bool AnimationBlocked()
    {
        var actions=FFXIVClientStructs.FFXIV.Client.Game.ActionManager.Instance();
        return actions==null || actions->AnimationLock>0;
    }

    private static unsafe void OpenPanel(IGameObject obj)
    {
        var system=TargetSystem.Instance();
        if (system==null || obj.Address==0) throw new InvalidOperationException("Ziel nicht erreichbar.");
        system->InteractWithObject((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)obj.Address,false);
    }

    private bool CharacterOccupied()=>condition[ConditionFlag.Occupied] ||
        condition[ConditionFlag.OccupiedInEvent] || condition[ConditionFlag.OccupiedInQuestEvent] ||
        condition[ConditionFlag.Casting] || condition[ConditionFlag.WatchingCutscene] ||
        condition[ConditionFlag.OccupiedInCutSceneEvent];

    private bool? ReadHandoffFlag(string channel)
    {
        try { return automationRead.Flag(channel); }
        catch (Dalamud.Plugin.Ipc.Exceptions.IpcNotReadyError) { return null; }
    }

    private void PanelTick(long now,WorkshopTrip route,PanelRun run)
    {
        try
        {
            if (now>=run.Deadline) { EndPanel("Zeitlimit • "+run.Status); return; }
            if (!client.IsLoggedIn || !automationPlayer.IsLoaded || automationPlayer.ContentId!=route.Target.CID ||
                CurrentCompany()!=route.Fc || (run.Exterior is {} outside ? !SamePlot(run.RawPlot??outside) : run.Entrance ? !OwnCompanyHouse() : !WorkshopTrip.IsWorkshop(client.TerritoryType)) ||
                automationPlayer.HomeWorld.RowId!=automationPlayer.CurrentWorld.RowId || InDuty ||
                condition[ConditionFlag.BetweenAreas] || condition[ConditionFlag.BetweenAreas51] ||
                condition[ConditionFlag.InCombat] || condition[ConditionFlag.LoggingOut] ||
                state is not { Pending:false, Incomplete:false, Rights.Secured:true } || health.Failures!=0 ||
                !active || connecting || leaving || !config.AutomationChecksEnabled ||
                config.AutomationCharacters.GetValueOrDefault(route.Fc)!=route.Target.CID ||
                !state.Team.ContainsKey(route.Fc) ||
                (run.Handoff==null && ((!run.StreamMoving && IsTravelBusy()) ||
                    automationRead.Flag("AutoRetainer.PluginState.GetMultiModeStatus"))))
            { EndPanel("Werkstatt, Freigabe oder aktiver Auftrag geändert."); return; }
            if(run.Entrance)
            {
                if(!RouteAllowed(route.Fc,route.Target.CID,route.Visit!=null) || run.Handoff!=null || run.Chest!=null)
                { EndPanel("Freigabe für Werkstatteingang verloren."); return; }
                if(run.StreamMoving)
                {
                    if(IsTravelBusy())
                    {
                        if(objects.LocalPlayer is {} actor && run.Progress.Stalled(now,actor.Position))
                            EndPanel("Lifestream • acht Sekunden ohne Fortschritt.");
                        return;
                    }
                    run.StreamMoving=false;
                    run.Approach=null;
                    run.Progress=new();
                    DoorState(run,run.Exterior!=null?"FC-Hausweg beendet • Haustür prüfen":"Innenweg beendet • Werkstatteingang erneut prüfen");
                }
                if(run.Exterior is {} house)
                {
                    if(run.DoorOpened) { ConfirmFrontDoor(now,run,house); return; }
                    if(YesNoVisible()) { EndPanel("Offenen Dialog vor dem Hauseintritt schließen."); return; }
                }
                else if(run.DoorOpened) { EnterWorkshop(now,run); return; }
            }
            var visit=route.Visit;
            if(visit!=null && !run.Entrance)
            {
                if(run.Handoff!=null || run.Chest!=null || withDeposit || withVessels)
                { EndPanel("Wegtest und Arbeitsauftrag dürfen nicht kombiniert werden."); return; }
                if(!visit.Navigating) { VisitMenu(now,route,run,visit); return; }
                if(ChestShown() || SelectVisible()) { EndPanel("Offenes Menü vor Wegtest schließen."); return; }
            }
            if(run.Handoff is {} handoff)
            {
                var previous=handoff.MissingChannel;
                var probe=handoff.Probe(now,ReadHandoffFlag);
                switch(probe)
                {
                    case HandoffProbe.Waiting:
                        run.Status=$"Pult • {handoff.MissingChannel} nicht bereit • warte bis zu 10 s";
                        if(previous!=handoff.MissingChannel) safety.Note(run.Status);
                        return;
                    case HandoffProbe.Timeout:
                        EndPanel($"Pult • {handoff.MissingChannel} seit 10 s nicht bereit • keine Einlagerung.");
                        return;
                    case HandoffProbe.Blocked:
                        EndPanel("Lifestream aktiv oder AutoRetainer-Mehrfachmodus eingeschaltet.");
                        return;
                    case HandoffProbe.Idle:
                    case HandoffProbe.Busy: break;
                    default: EndPanel("Unbekannter Pultstatus."); return;
                }
                if(previous!=null) safety.Note("Pult • Status wieder verfügbar • Ruhezeit beginnt neu");
                bool wasActive=handoff.ActiveSeen;
                var phase=handoff.Tick(now,probe==HandoffProbe.Busy,SelectVisible(),CharacterOccupied() || InventoryBusy() || YesNoVisible() || ChestShown());
                if(!wasActive && handoff.ActiveSeen) safety.Note("AutoRetainer hat übernommen • warte auf Abschluss");
                switch(phase)
                {
                    case HandoffPhase.Opening: return;
                    case HandoffPhase.Menu:
                        run.Status="Pult offen • warte auf AutoRetainer";
                        return;
                    case HandoffPhase.Working:
                        run.Status="AutoRetainer arbeitet • keine weiteren Klicks";
                        return;
                    case HandoffPhase.Settling:
                        run.Status="Warte auf stabiles Ende der Pultaktionen";
                        return;
                    case HandoffPhase.NoPanel:
                        EndPanel("Pult nicht bestätigt • kein zweiter Klick.");
                        return;
                    case HandoffPhase.NoWorker:
                        EndPanel("Pult geöffnet • keine AutoRetainer-Aktivität erkannt. Keine Einlagerung.");
                        return;
                    case HandoffPhase.Finished: break;
                    default: return;
                }
                roundHandoffs++;
                safety.Note("AutoRetainer wieder frei • einzelne Entsendungen nicht geprüft");
                if(withDeposit)
                {
                    if(LiveRules(route.Fc) is not { Enabled:true } rules)
                    { EndPanel("Keine Einlagerungsfreigabe."); return; }
                    changes.Signal(now-200);
                    run.Cancel?.Cancel();
                    run.Cancel?.Dispose();
                    panelRun=new(now)
                    {
                        Chest=new(rules) { Loot=run.Loot },WaitingForPanel=true,Deadline=now+120000,
                        Status="AutoRetainer fertig • Inventar für Einlagerung prüfen"
                    };
                    return;
                }
                EndPanel("");
                travelNotice="AutoRetainer wieder frei • Bootsergebnisse in AutoRetainer prüfen.";
                return;
            }
            bool busy=automationRead.Flag("AutoRetainer.PluginState.IsBusy");
            var chest=run.Chest;
            if(chest!=null)
            {
                if(!chest.Rules.Enabled || LiveRules(route.Fc)!=chest.Rules)
                { EndPanel("FC-Freigabe geändert."); return; }
                if(run.WaitingForPanel)
                {
                    if(busy || CharacterOccupied() || SelectVisible() || YesNoVisible()) return;
                    if(InventoryBusy() || !ReadBags(chest)) return;
                    if(!chest.Rules.OnlyNew && chest.Rules.Keep.Count!=0) chest.Loot=new LootGuard([]);
                    if((chest.Rules.OnlyNew || chest.Loot!=null) && (chest.Loot==null || !chest.Loot.Capture(chest.Bags,chest.Rules)))
                    { EndPanel("Beute nicht eindeutig bestimmbar. Inventar prüfen."); return; }
                    if(!chest.Guard.Matches(chest.Bags)) { EndPanel("Inventar verändert."); return; }
                    foreach(var id in Catalog.Prices.Keys)
                    {
                        if(chest.Rules.Tab(id) is <-1 or >5) { EndPanel("Ungültige Fachzuordnung."); return; }
                        if(chest.Rules.Tab(id)<0) continue;
                        var item=data.GetExcelSheet<Item>().GetRow(id);
                        if(Price(id)==null || item.StackSize is <1 or >999)
                        { EndPanel("Verkaufsartikel oder Stapelgröße unbekannt."); return; }
                        chest.Limits[id]=(int)item.StackSize;
                    }
                    if(!chest.HasLoot())
                    {
                        safety.Note(chest.Rules.OnlyNew?"Truhe • kein freigegebener Mengenzuwachs nach Reserven":
                            "Truhe • keine passenden Verkaufsartikel nach Behalten und Reserven");
                        StorageComplete(route,0);
                        return;
                    }
                    run.WaitingForPanel=false;
                    run.Deadline=now+45000;
                    run.Status="Gildentruhe in der Werkstatt suchen";
                    safety.Note(run.Status);
                }
                if(chest.Opened)
                {
                    if(busy) { EndPanel("AutoRetainer erneut aktiv."); return; }
                    TransferTick(now,route,run,chest);
                    return;
                }
                if(ChestShown()) { EndPanel("Bitte die bereits geöffnete Truhe prüfen."); return; }
            }
            if(run.GardenUsed && run.Walking)
            {
                if(busy) { EndPanel("Gartenweg • AutoRetainer aktiv."); return; }
                if(CharacterOccupied()) { EndPanel("Gartenweg • Charakter beschäftigt."); return; }
                if(YesNoVisible() || SelectVisible() || ChestShown()) { EndPanel("Gartenweg • Menü geöffnet."); return; }
            }
            else if (busy || CharacterOccupied())
            { EndPanel("Charakter oder AutoRetainer bereits beschäftigt."); return; }

            if (objects.LocalPlayer is not {} player) return;
            bool toChest=chest!=null || visit?.AtChest==true;
            IGameObject? panel;
            Vector3 destination;
            if(run.Entrance)
            {
                panel=FindEntrance(run);
                if(run.Panel!=0 && panel?.Address!=run.Panel)
                { EndPanel("Anvisierter Eingang hat sich geändert."); return; }
                if(run.Exterior!=null && panel==null && now<run.DoorLoadUntil)
                { DoorState(run,"Nach Ankunft • Haustür und Navigationsdaten laden"); return; }
                if(run.ApproachOnly && panel!=null && run.Path==null && !run.Walking)
                {
                    run.Approach=null;
                    run.ApproachOnly=false;
                }
                // FindEntrance checks the real object's proximity to either confirmed reference.
                var goal=panel?.Position ?? DoorGuide.Destination(run.Exterior,null);
                if(!run.Approach.HasValue && goal.HasValue && !PanelReach.Close(Vector3.Distance(player.Position,goal.Value)))
                {
                    run.Approach=goal;
                    run.ApproachOnly=panel==null;
                    DoorState(run,panel==null ? "Haustür noch nicht geladen • zur Grundstücksmarkierung gehen" :
                        $"Eingang erkannt • {panel.ObjectKind} {panel.BaseId} • {Vector3.Distance(player.Position,goal.Value):F1} m");
                }
                destination=run.Approach??goal??player.Position;
            }
            else
            {
                var name=run.Name??=data.GetExcelSheet<EObjName>().GetRow(toChest?2000470u:2005274u).Singular.ExtractText();
                if (string.IsNullOrWhiteSpace(name)) { EndPanel("Zielname fehlt."); return; }
                panel=objects.SingleOrDefault(x=>x.IsTargetable &&
                    x.ObjectKind is ObjectKind.EventObj or ObjectKind.HousingEventObject &&
                    (!toChest || x.BaseId==2000470) && x.Name.TextValue.Equals(name,StringComparison.OrdinalIgnoreCase));
                if (panel==null && run.Panel==0) return;
                if (panel==null || (run.Panel!=0 && panel.Address!=run.Panel))
                { EndPanel("Ziel nicht mehr verfügbar."); return; }
                run.Panel=panel.Address;
                destination=panel.Position;
            }
            if (now>=run.NextRefresh)
            {
                automationRead.Refresh();
                run.NextRefresh=now+2000;
            }
            var mtr=automationRead.Nav;
            bool nav=automationRead.Loaded(MtrNavigation.Name)==true;
            if(nav && !mtr.Compatible()) { EndPanel("Mapping the Realm • Schnittstelle fehlt. MTR aktualisieren."); return; }
            if(!nav && (run.Walking || run.Path!=null)) { EndPanel("Mapping the Realm nicht mehr geladen."); return; }
            if(nav && !run.Walking)
            {
                if(mtr.RouteActive()) { EndPanel("Andere MTR-Navigation aktiv."); return; }
                // IsPathfinding includes our own outstanding query.
                if(run.Path is { IsCompleted:false }) return;
                if(automationRead.Flag("MappingTheRealm.IsPathfinding"))
                { EndPanel("Andere MTR-Wegsuche aktiv."); return; }
            }
            float distance=Vector3.Distance(player.Position,destination);
            if(run.GardenPending)
            {
                if(!PanelReach.Close(distance)) { StartGardenRoute(now,run,player.Position,destination); return; }
                run.GardenPending=false;
            }
            if(run.SavedPath is {} saved)
            {
                if(!PanelReach.Close(distance)) { StartSavedPath(run,saved,player.Position); return; }
                run.SavedPath=null;
            }
            if(run.Entrance && !run.Walking && run.Path==null && run.Approach==null && panel==null)
            {
                DoorState(run,run.Exterior==null?"Werkstatteingang noch nicht sichtbar • suche nach Objekt und lokalisiertem Namen":
                    "Grundstücksmarkierung erreicht • warte auf passende Haustür");
                TryIndoorPath(now,run);
                return;
            }
            if (run.Movement is {} walk)
            {
                var decision=MtrWalk.Evaluate(walk,run.Stopping,mtr.RouteActive(),mtr.OwnRoute(),
                    distance<=(run.LegActive?0.8f:3.0f));
                if(decision==WalkDecision.Foreign) { EndPanel("Andere MTR-Navigation aktiv."); return; }
                if(decision==WalkDecision.Failed)
                {
                    var error=run.Stopping?.Exception??walk.Exception;
                    EndPanel(error==null?"MTR • Bewegung abgebrochen.":$"MTR • Bewegung fehlgeschlagen ({error.GetBaseException().GetType().Name}).");
                    return;
                }
                if(decision==WalkDecision.Stop) { run.Stopping=mtr.Stop(); return; }
                if(decision==WalkDecision.Wait)
                {
                    if(run.Progress.Stalled(now,player.Position)) EndPanel("Acht Sekunden ohne Bewegung. Weg prüfen.");
                    return;
                }
                run.Movement=run.Stopping=null;
                if(run.LegActive)
                {
                    if(run.RawPlot is not {} raw || HouseApproach.Horizontal(player.Position,raw.Position)>HouseApproach.LocalRadius)
                    { EndPanel("Zwischenpunkt nicht erreicht. Hausweg prüfen."); return; }
                    run.Exterior=HouseApproach.ApproachMarker(raw,player.Position,EntranceGround,out var source);
                    run.LegActive=run.GardenUsed=run.ApproachOnly=false;
                    run.Approach=null;
                    run.SearchCount=0;
                    run.Progress=new();
                    DoorState(run,$"Zwischenpunkt erreicht • Zielhöhe aus {source} • Haustür neu prüfen");
                    return;
                }
                if (!PanelReach.Close(distance)) { EndPanel($"Weg endet bei {distance:F1} m • näher ans Ziel gehen."); return; }
                if(run.Entrance)
                {
                    run.Approach=null;
                    if(run.ApproachOnly)
                    {
                        run.ApproachOnly=false;
                        run.Path=null;
                        run.Progress=new();
                        DoorState(run,"Grundstücksmarkierung erreicht • Haustür prüfen");
                    }
                }
                return;
            }
            if (!PanelReach.Close(distance))
            {
                if(run.Entrance && !run.Targeted && run.Path==null && (!nav || !mtr.GroundReady(client.TerritoryType)))
                {
                    DoorState(run,nav?"Eingang erkannt • Mapping the Realm lädt die Navigationsdaten":"Eingang erkannt • Mapping the Realm nicht geladen");
                    if(run.Exterior is {} estate && now>=run.IndoorCheck && !run.SavedTried)
                    {
                        run.SavedTried=true;
                        run.SavedPath=ReadSavedPath(estate);
                        if(run.SavedPath==null) safety.Note("Kein passender FC-Hausweg • warte auf Mapping the Realm");
                    }
                    else TryIndoorPath(now,run);
                    return;
                }
                if (run.Targeted || !nav || run.Path?.IsCompletedSuccessfully==true && run.Cancel==null) { EndPanel("Zum Ziel gehen oder Mapping the Realm aktivieren."); return; }
                run.Status="Weg zum Ziel berechnen";
                if (!run.Entrance && !mtr.GroundReady(client.TerritoryType)) return;
                if (run.Path==null)
                {
                    if(run.Exterior!=null && (run.GardenUsed || run.SearchCount>=HouseApproach.MaxQueries))
                    { EndPanel("Haustür nach begrenzter Wegsuche nicht in Reichweite."); return; }
                    if(!Permit(AutomationAction.Wegsuche)) return;
                    var goal=run.Exterior==null?destination:OutdoorGoal(run,player.Position,destination);
                    run.Cancel=new();
                    run.Path=mtr.Calculate(player.Position,goal,run.Cancel.Token);
                    ObserveMtr(run.Path);
                    return;
                }
                if (!run.Path.IsCompleted) return;
                if(!run.Path.IsCompletedSuccessfully)
                {
                    var error=run.Path.IsCanceled?"Mapping the Realm • Wegsuche abgebrochen":
                        $"Mapping the Realm • Wegsuche fehlgeschlagen ({run.Path.Exception?.GetBaseException().GetType().Name})";
                    RejectPath(run,error,true);
                    return;
                }
                var points=run.Path.Result;
                if(HouseApproach.Check(points,destination) is {} problem)
                { RejectPath(run,problem,true); return; }
                if(!mtr.GroundReady(client.TerritoryType)) return;
                if(!Permit(AutomationAction.Bewegung)) return;
                run.Cancel?.Dispose();
                run.Cancel=null;
                run.Status=run.Exterior!=null?"Zur Haustür gehen":run.Entrance?"Zum Werkstatteingang gehen":toChest?"Zur Gildentruhe gehen":"Zum Werkstattpult gehen";
                run.Movement=mtr.Walk(points);
                return;
            }
            if(run.Entrance && !DoorGuide.CanSelect(panel!=null,panel?.IsTargetable==true,
                panel==null?float.PositiveInfinity:Vector3.Distance(player.Position,panel.Position)))
            {
                DoorState(run,panel==null?"Am Ziel • Tür noch nicht sichtbar":"Am Eingang • noch nicht anklickbar oder außer Reichweite");
                return;
            }
            if(panel==null) return;
            if(run.Entrance) run.Panel=panel.Address;
            if (!run.Targeted)
            {
                if(!Permit(AutomationAction.Zielwahl)) return;
                targets.Target=panel;
                run.Targeted=true;
                run.Deadline=Math.Max(run.Deadline,now+30000);
                run.NextRefresh=0;
                run.Status=run.Exterior!=null?"Haustür anvisiert":run.Entrance?"Werkstatteingang anvisiert":toChest?"Gildentruhe prüfen":$"Pult anvisiert • {distance:F1} m • warte auf Freigabe";
                safety.Note(run.Status);
                return;
            }
            if (targets.Target?.Address!=panel.Address) { EndPanel("Ziel nicht mehr ausgewählt."); return; }
            if (health.State(now,config.PollSeconds)!=SyncState.Connected || arrivals.Pending || preLoginJob)
            { run.Status="Ziel anvisiert • warte auf Teamabgleich"; return; }
            if(AnimationBlocked()) { run.Status="Ziel anvisiert • warte auf Ende der Animationssperre"; return; }
            if(safety.Delay(now)>0) { run.Status="Ziel anvisiert • Sicherheitspause"; return; }
            if(SelectVisible()) { EndPanel("Anderes Auswahlmenü offen. Kein weiterer Klick."); return; }
            if(run.Entrance)
            {
                if(run.Exterior is {} front && !OnOwnPlot(front))
                { EndPanel("Vor der Haustür wurde das Gildengrundstück nicht bestätigt."); return; }
                if(InventoryBusy() || !Permit(AutomationAction.Eingang)) return;
                run.DoorOpened=true;
                run.Status=run.Exterior!=null?"Haustür • auf Zutrittsfrage warten":"Werkstatteingang • auf Menü warten";
                run.Deadline=now+20000;
                OpenPanel(panel);
                return;
            }
            if(visit!=null)
            {
                if(InventoryBusy()) { run.Status="Wegtest • warte auf freies Inventar"; return; }
                VerifyVisit();
                if(!Permit(toChest?AutomationAction.Testtruhe:AutomationAction.Testpult)) return;
                visit.Advance(toChest?VisitStage.Chest:VisitStage.MainMenu,now);
                run.Status=toChest?"Wegtest • Truhe öffnen":"Wegtest • Pult öffnen";
                run.Deadline=now+15000;
                OpenPanel(panel);
                return;
            }
            if(chest!=null)
            {
                if(InventoryBusy()) { run.Status="Vor dem Öffnen auf freies Inventar warten"; return; }
                if(!Permit(AutomationAction.Gildentruhe)) return;
                chest.Opened=true;
                chest.Timeout=now+15000;
                run.Deadline=now+300000;
                run.Status="Gildentruhe öffnen";
                OpenPanel(panel);
                return;
            }
            if(InventoryBusy()) { run.Status="Vor der Übergabe auf freies Inventar warten"; return; }
            run.Status="AutoRetainer • Charakterdaten abrufen";
            var snapshot=Snapshot(route);
            run.Status="AutoRetainer • Pultoptionen, Inventarplan und freie Plätze prüfen";
            CheckPanelOptions(snapshot);
            if(snapshot.EnabledAirships is not { Count:0 })
            { EndPanel("Luftschiffe in AutoRetainer deaktivieren und Auswahl prüfen."); return; }
            if(withDeposit && LiveRules(route.Fc)?.OnlyNew==true)
            {
                var bags=new Cell[140];
                if(!ReadInventory(bags)) return;
                if(bags.Count(c=>c==default)<config.MinimumFreeSlots)
                { EndPanel("Zu wenige freie Plätze im Inventar."); return; }
                run.Loot=new(bags);
            }
            if(!Permit(AutomationAction.Werkstattpult)) return;
            run.Handoff=new PanelHandoff(now);
            run.Status="Pult einmal öffnen • Übergabe an AutoRetainer";
            safety.Note(run.Status);
            run.Deadline=now+300000;
            OpenPanel(panel);
        }
        catch (InvalidOperationException ex) { EndPanel(ex.Message); }
        catch (Exception ex) { EndPanel($"{run.Status} • Schnittstellenfehler ({ex.GetType().Name})."); }
    }
}
