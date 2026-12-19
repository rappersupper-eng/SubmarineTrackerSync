using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private WorkshopTrip? trip;
    private long nextTravelCheck;
    private bool travelOwnsRequest;
    private readonly TravelReadGate travelRead=new();
    private string travelNotice="";
    private bool IsTravelBusy()=>automationRead.Flag("Lifestream.IsBusy");

    private bool RouteAllowed(ulong fc,ulong cid) =>
        config.AutomationChecksEnabled && active && !connecting && !leaving &&
        state is { Pending:false, Incomplete:false, Rights.Secured:true } && health.Failures==0 &&
        config.AutomationCharacters.GetValueOrDefault(fc)==cid && cid!=0 &&
        state.Team.TryGetValue(fc,out var g) && Voyages.Ready(g,DateTimeOffset.UtcNow.ToUnixTimeSeconds())>0;

    private TravelCharacter ReadDestination(ulong fc,ulong cid)
    {
        if (!automationRead.RegisteredCharacters().Contains(cid))
            throw new InvalidOperationException();
        var data=pi.GetIpcSubscriber<ulong,TravelCharacter>("AutoRetainer.GetOfflineCharacterData").InvokeFunc(cid);
        if (data==null || !data.ValidFor(cid,fc)) throw new InvalidOperationException();
        return data;
    }

    private void RequestTravelRead()
    {
        // Ignore an already running job. Require a full poll started after this request.
        travelRead.Request();
        changes.Signal(Environment.TickCount64-200);
    }

    private void BeginTrip(ulong fc,ulong cid,bool vessels=false,bool deposit=false,bool continuation=false)
    {
        if (AutomationRunning) return;
        if(simulate) { Preview(fc,cid,vessels,deposit); return; }
        if(continuation ? !safety.Running || safety.Locked :
            !safety.Begin(Environment.TickCount64,config.ActionSeconds,config.RoundLimit,config.GentleMode,config.GentleDelayMs))
        {
            chestQueue.Clear();
            travelNotice="Keine Startfreigabe. Sicherheitssteuerung prüfen.";
            return;
        }
        if(!continuation)
        {
            roundStart=Environment.TickCount64;
            roundCompanies=roundItems=roundBoats=0;
            config.UnfinishedRound=true;
            SaveSafety();
            if(safetySaveFailed)
            {
                safety.Lock("Start abgebrochen. Absturzschutz konnte nicht gespeichert werden.");
                chestQueue.Clear();
                return;
            }
        }
        else EndReservation(true);
        measuredFc=fc;
        measuredCharacter=cid;
        reservation=new(fc);
        if(continuation) safety.Note("Nächste FC prüfen");
        withVessels=vessels;
        withDeposit=deposit;
        if(!deposit) chestQueue.Clear();
        trip=null;
        travelNotice="";
        if (!RouteAllowed(fc,cid) || !client.IsLoggedIn || !automationPlayer.IsLoaded ||
            automationPlayer.ContentId==0 || InDuty)
        {
            CancelTrip("Anmeldung, Teamrechte und Rückkehr prüfen.",fault:SafetyFault.Start);
            return;
        }
        try
        {
            var target=ReadDestination(fc,cid);
            roundCompanies++;
            trip=new(fc,target,automationPlayer.ContentId,Environment.TickCount64);
            travelOwnsRequest=false;
            nextTravelCheck=0;
            RequestTravelRead();
        }
        catch (Exception) { CancelTrip("AutoRetainer-Daten fehlen oder widersprechen der FC. Zuordnung prüfen.",fault:SafetyFault.Start); }
    }

    private void CancelTrip(string reason,bool manual=false,SafetyFault fault=SafetyFault.Reise)
    {
        chestQueue.Clear();
        travelNotice=reason;
        if(panelRun!=null) EndPanel(reason,manual);
        else if(manual) safety.Finish(false);
        else safety.Fail(fault);
        if(safety.Locked!=config.AutomationLocked) SaveSafety();
        trip?.Stop(reason);
        CloseRound();
        if (!travelOwnsRequest) return;
        travelOwnsRequest=false;
        try
        {
            if (IsTravelBusy())
            {
                safety.Note("Lifestream-Abbruch angefordert");
                pi.GetIpcSubscriber<object>("Lifestream.Abort").InvokeAction();
            }
        }
        catch (Exception) { travelNotice="Lifestream-Stopp nicht bestätigt. Bitte Lifestream prüfen."; safety.Note("Lifestream-Abbruch unbestätigt"); }
    }

    private void WorkshopTick(long now)
    {
        if (trip is not {} route || now<nextTravelCheck) return;
        if (panelRun is {} run)
        {
            nextTravelCheck=now+250;
            PanelTick(now,route,run);
            return;
        }
        if (!route.Running) return;
        nextTravelCheck=now+250;
        try
        {
            if (!RouteAllowed(route.Fc,route.Target.CID))
            {
                CancelTrip("Freigabe, Zuordnung oder Rückkehr nicht mehr gültig.");
                return;
            }
            bool loading=condition[ConditionFlag.BetweenAreas] || condition[ConditionFlag.BetweenAreas51];
            var cid=client.IsLoggedIn && automationPlayer.IsLoaded?automationPlayer.ContentId:0UL;
            bool live=cid!=0 && !loading;
            bool busy=IsTravelBusy();
            if (!busy) travelOwnsRequest=false;
            else if (!travelOwnsRequest && route.Phase==TravelPhase.Workshop)
            {
                CancelTrip("Anderer Auftrag in Lifestream erkannt.");
                return;
            }
            bool ready=safety.Delay(now)==0 && travelRead.Ready && !arrivals.Pending && !preLoginJob &&
                health.State(now,config.PollSeconds)==SyncState.Connected;
            var frame=new TravelState(cid,live?CurrentCompany():0,client.TerritoryType,loading,
                InDuty || condition[ConditionFlag.InCombat],busy,ready,true,
                live && automationPlayer.HomeWorld.RowId!=0 && automationPlayer.HomeWorld.RowId==automationPlayer.CurrentWorld.RowId,
                condition[ConditionFlag.Occupied] || condition[ConditionFlag.OccupiedInEvent] ||
                condition[ConditionFlag.Casting] || condition[ConditionFlag.WatchingCutscene] ||
                condition[ConditionFlag.OccupiedInCutSceneEvent] || condition[ConditionFlag.LoggingOut]);
            var step=route.Tick(now,frame);
            if (!route.Running)
            {
                if (route.Phase==TravelPhase.Stopped) CancelTrip(route.Status,fault:now>=route.Deadline?SafetyFault.Zeitlimit:SafetyFault.Reise);
                else
                {
                    travelOwnsRequest=false;
                    if (withVessels && route.Phase==TravelPhase.Done) panelRun=new(now);
                }
                return;
            }
            if (step==TravelStep.Wait) return;
            if (step==TravelStep.Refresh) { RequestTravelRead(); return; }
            automationRead.Refresh();
            if (automationRead.Flag("AutoRetainer.PluginState.GetMultiModeStatus") ||
                automationRead.Flag("AutoRetainer.PluginState.IsBusy") || IsTravelBusy() ||
                (automationRead.Loaded("vnavmesh")==true && (automationRead.Flag("vnavmesh.Path.IsRunning") ||
                    automationRead.Flag("vnavmesh.SimpleMove.PathfindInProgress"))))
            {
                CancelTrip("Andere Bewegung oder AutoRetainer-Auftrag aktiv. MultiMode prüfen.");
                return;
            }
            var target=ReadDestination(route.Fc,route.Target.CID);
            if (target.Name!=route.Target.Name || target.World!=route.Target.World ||
                !pi.GetIpcSubscriber<object>("Lifestream.Abort").HasAction)
            {
                CancelTrip("Ziel geändert oder Stoppfunktion fehlt.");
                return;
            }
            if(step==TravelStep.Travel && pi.GetIpcSubscriber<bool?>("Lifestream.HasFreeCompanyHouse").InvokeFunc()!=true)
            {
                CancelTrip("Kein erreichbarer FC-Hausätheryt auf der Heimatwelt.");
                return;
            }
            if(!Permit(step==TravelStep.Switch?AutomationAction.Wechsel:AutomationAction.Werkstattreise))
            {
                if(safety.Running) CancelTrip("Reisefreigabe abgelaufen. Kein Auftrag gesendet.");
                return;
            }
            if (step==TravelStep.Switch)
            {
                // ECommons.ErrorCode.Success is zero. Only the subsequent login proves arrival.
                int code=pi.GetIpcSubscriber<string,string,int>("Lifestream.ChangeCharacter").InvokeFunc(target.Name,target.World);
                if (code!=0) { CancelTrip($"Charakterwechsel abgelehnt (Code {code})."); return; }
            }
            else
            {
                // One owner for teleport, movement, entrance interaction and workshop selection.
                pi.GetIpcSubscriber<string,object>("Lifestream.ExecuteCommand").InvokeAction("workshop");
            }
            travelOwnsRequest=IsTravelBusy();
        }
        catch (Exception) { CancelTrip("Reiseschnittstelle nicht verfügbar. Einstellungen und Charakter prüfen.",fault:SafetyFault.Schnittstelle); }
    }

    private void DrawTrip()
    {
        DrawSafety();
        if(reservation is {} r && r.Window.Deadline==0) Hint("Warte auf Gildenreservierung …");
        if(safety.Running)
            Line($"Aktionen {safety.Count}/{safety.Limit} • Mindestpause noch {safety.Delay(Environment.TickCount64)/1000d:F1} s");
        if (panelRun is {} run)
        {
            Line(run.Status);
            if(run.Chest is {} chest && chest.Pages.Count>0 && ImGui.CollapsingHeader("Truhenvorschau • gelesene Plätze"))
                foreach(var (page,slots) in chest.Pages) DrawGrid(chest.Rules,slots,page);
            if(withDeposit) Hint($"{trip?.Target.Name} • weitere FCs in der Runde: {chestQueue.Count}");
            Hint($"Zeitlimit {(Math.Max(0,run.Deadline-Environment.TickCount64)+999)/1000} s");
            if (run.Batch!=null) Hint("Für laufende Spielaktionen AutoRetainer direkt stoppen.");
            if (ImGui.Button(run.Batch==null?"Auftrag stoppen":"Überwachung beenden")) CancelTrip("Manuell gestoppt.",manual:true);
        }
        else if (trip is { } route)
        {
            Line($"{route.Target.Name}@{route.Target.World} • {route.Status}");
            if (route.Running)
            {
                if (ImGui.Button("Reise stoppen##cancelTrip")) CancelTrip("Manuell gestoppt.",manual:true);
                ImGui.SameLine();
                Hint($"Zeitlimit {(Math.Max(0,route.Deadline-Environment.TickCount64)+999)/1000} s");
            }
        }
        if (travelNotice!="") Hint(travelNotice);
    }
}
