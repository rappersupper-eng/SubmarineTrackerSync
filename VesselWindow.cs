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
        internal long NextRefresh,OpenBy,EvidenceBy;
        internal string? Name,SecondName,DoorNote;
        internal readonly long IndoorCheck=now+3000;
        internal bool StreamMoving,IndoorTried,ApproachOnly;
        internal Vector3? Approach;
        internal int SearchCount;
        internal bool SavedTried,GardenPending,GardenUsed;
        internal EstatePath? SavedPath;
        internal readonly long DoorLoadUntil=now+2500;
        internal nint Panel;
        internal bool Walking,Targeted,Entrance,DoorOpened;
        internal EstateDoor? Exterior,RawPlot;
        internal WalkProgress Progress=new();
        internal LootGuard? Loot;
        internal Task<List<Vector3>>? Path;
        internal CancellationTokenSource? Cancel;
        internal VesselBatch? Batch;
        internal bool FleetRefresh;
        internal Transfer? Chest;
        internal bool WaitingForPanel;
        internal string[]? LastPending;
        internal string Status="Werkstattpult suchen";
    }

    private VesselSnapshot Snapshot(WorkshopTrip route)
    {
        var s=pi.GetIpcSubscriber<ulong,VesselSnapshot>("AutoRetainer.GetOfflineCharacterData").InvokeFunc(route.Target.CID);
        if (s==null || s.CID!=route.Target.CID || s.FCID!=route.Fc)
            throw new InvalidOperationException("AutoRetainer • Charakter oder FC nicht bestätigt.");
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
            if (run.Walking && automationRead.Flag("vnavmesh.Path.IsRunning"))
                pi.GetIpcSubscriber<object>("vnavmesh.Path.Stop").InvokeAction();
        }
        catch { travelNotice+=" Bewegung in vnavmesh prüfen."; safety.Note("Bewegungsstopp unbestätigt"); }
        finally { run.Cancel?.Dispose(); }
        if (run.Batch!=null)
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
                !state.Team.TryGetValue(route.Fc,out var group) || (!run.StreamMoving && IsTravelBusy()) ||
                automationRead.Flag("AutoRetainer.PluginState.GetMultiModeStatus"))
            { EndPanel("Werkstatt, Freigabe oder aktiver Auftrag geändert."); return; }
            if(run.Entrance)
            {
                if(!RouteAllowed(route.Fc,route.Target.CID,route.Visit!=null) || run.Batch!=null || run.Chest!=null)
                { EndPanel("Freigabe für Werkstatteingang verloren."); return; }
                if(run.StreamMoving)
                {
                    if(IsTravelBusy())
                    {
                        if(run.GardenUsed && (YesNoVisible() || automationRead.Flag("AutoRetainer.PluginState.IsBusy") ||
                            automationRead.Flag("vnavmesh.Path.IsRunning") || CharacterOccupied()))
                        { EndPanel("Gartenweg durch andere Aktion unterbrochen."); return; }
                        if(objects.LocalPlayer is {} actor && run.Progress.Stalled(now,actor.Position))
                            EndPanel("Lifestream • acht Sekunden ohne Fortschritt.");
                        return;
                    }
                    run.StreamMoving=false;
                    if(run.GardenUsed && !travelOwnsRequest) reservation?.Window.Settled(true);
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
                if(run.Batch!=null || run.Chest!=null || withDeposit || withVessels)
                { EndPanel("Wegtest und Arbeitsauftrag dürfen nicht kombiniert werden."); return; }
                if(!visit.Navigating) { VisitMenu(now,route,run,visit); return; }
                if(ChestShown() || SelectVisible()) { EndPanel("Offenes Menü vor Wegtest schließen."); return; }
            }
            long utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (run.Batch is {} batch)
            {
                if(run.OpenBy!=0)
                {
                    bool acknowledged=SelectVisible() || automationRead.Flag("AutoRetainer.PluginState.IsBusy");
                    if(acknowledged)
                    {
                        safety.Note("Pultmenü oder AutoRetainer-Aktivität erkannt");
                        run.OpenBy=0;
                    }
                    else if(now<run.OpenBy) return;
                }
                if(run.OpenBy!=0)
                { EndPanel("Pult nur anvisiert • kein Menü und keine AutoRetainer-Aktivität bestätigt. Abstand und freie Sicht prüfen. Kein zweiter Klick."); return; }
                var observed=Snapshot(route);
                if(batch.NeedsEvidence)
                {
                    if(run.EvidenceBy==0) run.EvidenceBy=now+20000;
                    batch.ObservePanel(observed,ReadWorkshopFleet());
                    if(batch.NeedsEvidence)
                    {
                        if(now>=run.EvidenceBy)
                            EndPanel($"Pult • fällige Fahrt nicht bestätigt für {batch.Unverified}. AutoRetainer prüfen • keine Einlagerung.");
                        return;
                    }
                    safety.Note("Pult • fällige Teamzeiten bestätigt • warte auf neue Rückkehrzeiten");
                }
                nextTravelCheck=now+1500;
                var pending=batch.Pending(observed,utc);
                if (pending.Length==0)
                {
                    roundBoats+=batch.Count;
                    safety.Note("Rückkehrzeiten bestätigt");
                    if(withDeposit)
                    {
                        if(config.ChestRules.GetValueOrDefault(route.Fc) is not { Enabled:true } rules)
                        { EndPanel("Keine Einlagerungsfreigabe."); return; }
                        safety.Note("Einlagerung • warte auf Abschluss der Pultaktionen");
                        changes.Signal(now-200);
                        run.Cancel?.Cancel();
                        run.Cancel?.Dispose();
                        panelRun=new(now)
                        {
                            Chest=new(rules) { Loot=run.Loot },WaitingForPanel=true,Deadline=now+120000,
                            Status="Entsendung bestätigt • auf Ende der Pultaktionen warten"
                        };
                        return;
                    }
                    EndPanel("");
                    travelNotice=$"Neue Rückkehrzeiten bestätigt • {batch.Count}/{batch.Count} wieder unterwegs.";
                }
                else if (pending!=run.LastPending)
                {
                    run.LastPending=pending;
                    run.Status=$"{batch.Count-pending.Length}/{batch.Count} entsandt • offen: "+string.Join(", ",pending);
                }
                return;
            }
            bool busy=automationRead.Flag("AutoRetainer.PluginState.IsBusy");
            var chest=run.Chest;
            if(chest!=null)
            {
                if(!chest.Rules.Enabled || config.ChestRules.GetValueOrDefault(route.Fc)!=chest.Rules)
                { EndPanel("FC-Freigabe geändert."); return; }
                if(run.WaitingForPanel)
                {
                    if(busy || CharacterOccupied()) return;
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
            if (busy || CharacterOccupied())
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
            bool nav=automationRead.Loaded("vnavmesh")==true;
            bool moving=nav && automationRead.Flag("vnavmesh.Path.IsRunning");
            if ((moving && !run.Walking) || (nav && automationRead.Flag("vnavmesh.SimpleMove.PathfindInProgress")))
            { EndPanel("Andere Navigation aktiv."); return; }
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
            if (run.Walking)
            {
                if (moving && distance>3.0f)
                {
                    if(run.Progress.Stalled(now,player.Position)) EndPanel("Acht Sekunden ohne Bewegung. Weg prüfen.");
                    return;
                }
                if (moving) pi.GetIpcSubscriber<object>("vnavmesh.Path.Stop").InvokeAction();
                run.Walking=false;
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
                if(run.Entrance && !run.Targeted && run.Path==null && (!nav || !automationRead.Flag("vnavmesh.Nav.IsReady")))
                {
                    DoorState(run,nav?"Eingang erkannt • vnavmesh lädt die Navigationsdaten":"Eingang erkannt • vnavmesh nicht geladen");
                    if(run.Exterior is {} estate && now>=run.IndoorCheck && !run.SavedTried)
                    {
                        run.SavedTried=true;
                        run.SavedPath=ReadSavedPath(estate);
                        if(run.SavedPath==null) safety.Note("Kein passender FC-Hausweg • warte auf vnavmesh");
                    }
                    else TryIndoorPath(now,run);
                    return;
                }
                if (run.Targeted || !nav || run.Path?.IsCompletedSuccessfully==true && run.Cancel==null) { EndPanel("Zum Ziel gehen oder vnavmesh aktivieren."); return; }
                run.Status="Weg zum Ziel berechnen";
                if (!run.Entrance && !automationRead.Flag("vnavmesh.Nav.IsReady")) return;
                if (run.Path==null)
                {
                    if(run.Exterior!=null && (run.GardenUsed || run.SearchCount>=HouseApproach.MaxQueries))
                    { EndPanel("Haustür nach begrenzter Wegsuche nicht in Reichweite."); return; }
                    if(!Permit(AutomationAction.Wegsuche)) return;
                    var goal=run.Exterior==null?destination:OutdoorGoal(run,player.Position,destination);
                    run.Cancel=new();
                    run.Path=pi.GetIpcSubscriber<Vector3,Vector3,bool,CancellationToken,Task<List<Vector3>>>(
                        "vnavmesh.Nav.PathfindCancelable").InvokeFunc(player.Position,goal,false,run.Cancel.Token);
                    return;
                }
                if (!run.Path.IsCompleted) return;
                if(!run.Path.IsCompletedSuccessfully)
                {
                    var error=run.Path.IsCanceled?"vnavmesh • Wegsuche abgebrochen":
                        $"vnavmesh • Wegsuche fehlgeschlagen ({run.Path.Exception?.GetBaseException().GetType().Name})";
                    RejectPath(run,error,true);
                    return;
                }
                var points=run.Path.Result;
                if(HouseApproach.Check(points,destination) is {} problem)
                { RejectPath(run,problem,true); return; }
                if(!pi.GetIpcSubscriber<object>("vnavmesh.Path.Stop").HasAction)
                { RejectPath(run,"vnavmesh • Stoppfunktion fehlt. Keine Bewegung gestartet.",false); return; }
                if(!Permit(AutomationAction.Bewegung)) return;
                run.Cancel?.Dispose();
                run.Cancel=null;
                run.Walking=true;
                run.Status=run.Exterior!=null?"Zur Haustür gehen":run.Entrance?"Zum Werkstatteingang gehen":toChest?"Zur Gildentruhe gehen":"Zum Werkstattpult gehen";
                pi.GetIpcSubscriber<List<Vector3>,bool,object>("vnavmesh.Path.MoveTo").InvokeAction(points,false);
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
            if(run.FleetRefresh && !travelRead.Ready) return;
            reservation?.Window.Settled(!run.Walking && !run.StreamMoving && run.Cancel==null &&
                !travelOwnsRequest && !ChestShown() && !YesNoVisible() && !busy && !moving);
            run.Status="AutoRetainer • Charakterdaten abrufen";
            var snapshot=Snapshot(route);
            run.Status="AutoRetainer • Pultoptionen, Inventarplan und freie Plätze prüfen";
            CheckPanelOptions(snapshot);
            run.Status="AutoRetainer • U-Boot-Pläne und Rückkehrzeiten abgleichen";
            VesselBatch prepared;
            try
            {
                prepared=VesselBatch.Prepare(snapshot,group,utc,state.Local.GetValueOrDefault(route.Fc),ReadWorkshopFleet(),run.FleetRefresh);
            }
            catch(VesselConflict ex) when(!run.FleetRefresh)
            {
                run.FleetRefresh=true;
                run.Status="Pult • einmaliger Abgleich mit dem Team";
                safety.Note(ex.Message);
                safety.Note(run.Status);
                RequestTravelRead();
                run.Deadline=Math.Max(run.Deadline,now+30000);
                return;
            }
            if(withDeposit && config.ChestRules.GetValueOrDefault(route.Fc)?.OnlyNew==true)
            {
                var bags=new Cell[140];
                if(!ReadInventory(bags)) return;
                if(bags.Count(c=>c==default)<config.MinimumFreeSlots)
                { EndPanel("Zu wenige freie Plätze im Inventar."); return; }
                run.Loot=new(bags);
            }
            if(!Permit(AutomationAction.Werkstattpult)) return;
            foreach(var notice in prepared.Sailing) safety.Note(notice);
            if(prepared.NeedsEvidence)
                safety.Note($"Pult • laut Team fällig • bestätige nach Öffnen: {prepared.Unverified}");
            run.Batch=prepared;
            run.OpenBy=now+15000;
            run.Status="Öffnen angefordert • warte auf Pultmenü oder AutoRetainer";
            safety.Note(run.Status);
            run.Deadline=now+300000;
            OpenPanel(panel);
        }
        catch (InvalidOperationException ex) { EndPanel(ex.Message); }
        catch (Exception ex) { EndPanel($"{run.Status} • Schnittstellenfehler ({ex.GetType().Name})."); }
    }
}
