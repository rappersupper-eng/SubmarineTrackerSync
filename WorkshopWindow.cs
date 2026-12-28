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

    private bool LocalWorkshop(ulong fc,ulong cid)=>client.IsLoggedIn && automationPlayer.IsLoaded &&
        automationPlayer.ContentId==cid && WorkshopTrip.IsWorkshop(client.TerritoryType) && CurrentCompany()==fc &&
        LiveRules(fc) is {Enabled:true,OnlyNew:false} rules && rules.ValidLayout();

    private bool RouteAllowed(ulong fc,ulong cid,bool test=false,bool inventory=false) =>
        config.AutomationEnabled && config.AutomationChecksEnabled && active && !connecting && !leaving &&
        state is { Pending:false, Incomplete:false, Rights.Secured:true } && health.Failures==0 &&
        config.AutomationCharacters.GetValueOrDefault(fc)==cid && cid!=0 &&
        state.Team.TryGetValue(fc,out var g) && (inventory ? !test && LocalWorkshop(fc,cid) :
            WorkshopVisit.Eligible(test,Voyages.Ready(g,DateTimeOffset.UtcNow.ToUnixTimeSeconds())>0));

    private TravelCharacter ReadDestination(ulong fc,ulong cid)
    {
        if (!automationRead.RegisteredCharacters().Contains(cid))
            throw new InvalidOperationException("Zielcharakter nicht bei AutoRetainer registriert.");
        var data=pi.GetIpcSubscriber<ulong,TravelCharacter>("AutoRetainer.GetOfflineCharacterData").InvokeFunc(cid);
        if (data==null) throw new InvalidOperationException("AutoRetainer liefert keine Charakterdaten.");
        if(data.CID!=cid) throw new InvalidOperationException("AutoRetainer meldet eine andere Charakter-ID.");
        if(data.FCID!=0 && data.FCID!=fc) throw new InvalidOperationException("AutoRetainer meldet eine andere FC.");
        if(!data.ValidFor(cid,fc)) throw new InvalidOperationException("AutoRetainer • Name oder Heimatwelt fehlt.");
        return data;
    }

    private void RequestTravelRead()
    {
        // Ignore an already running job. Require a full poll started after this request.
        travelRead.Request();
        changes.Signal(Environment.TickCount64-200);
    }

    private long nextTitleProbe;
    private bool titleReady;
    private bool TitleReady(bool force=false)
    {
        if(client.IsLoggedIn || arrivals.Online || InDuty || condition[ConditionFlag.LoggingOut]) return false;
        long now=Environment.TickCount64;
        if(!force && now<nextTitleProbe) return titleReady;
        nextTitleProbe=now+500;
        try { titleReady=automationRead.Flag("Lifestream.CanAutoLogin"); }
        catch(Exception) { titleReady=false; }
        return titleReady;
    }

    private void BeginTrip(OverlayOrder order,bool test=false,bool title=false)
    {
        if(!config.AutomationEnabled) return;
        var (fc,cid,vessels,deposit)=order;
        bool inventory=deposit && !vessels;
        if(title && (test || inventory || !TitleReady(true)))
        { travelNotice="Titelmenü nicht bereit. Kein Auftrag gestartet."; return; }
        if(inventory && (arrivals.Pending || preLoginJob || !LocalWorkshop(fc,cid) ||
            health.State(Environment.TickCount64,config.PollSeconds)!=SyncState.Connected))
        { travelNotice="Einlagerung • Anmeldung, Werkstatt und Teamabgleich prüfen."; return; }
        if(test && !VisitReady()) return;
        if(localRound.Active || AutomationRunning || safety.Running || safety.Locked || simulate!=test || !overlay ||
           test && (vessels || deposit || preLoginJob || arrivals.Pending) ||
           !RouteAllowed(fc,cid,test,inventory) || !safety.Begin(Environment.TickCount64,config.ActionSeconds,
               config.RoundLimit,config.GentleMode,config.GentleDelayMs,config.GentleIntervalMs))
        {
            travelNotice="Keine Startfreigabe. Sicherheitssteuerung prüfen.";
            return;
        }
        roundStart=Environment.TickCount64;
        roundCompanies=roundItems=roundHandoffs=0;
        config.UnfinishedRound=true;
        SaveSafety();
        if(safetySaveFailed)
        {
            travelNotice="Start abgebrochen. Absturzschutz konnte nicht gespeichert werden.";
            safety.Lock(travelNotice);
            return;
        }
        measuredFc=fc;
        measuredCharacter=cid;
        if(!localRound.Begin(fc))
        { safety.Lock("Lokaler Auftrag bereits aktiv oder Gilde ungültig."); SaveSafety(); return; }
        withVessels=vessels;
        withDeposit=deposit;
        if(!test && (vessels || deposit))
            safety.Note(inventory?"Nur Truhe • vorhandene Verkaufsartikel nach FC-Regeln":
                deposit?"Boote und Truhe • Einlagerung nach Entsendung":
                LiveRules(fc)?.Enabled==true?"Nur Boote • Auftrag ohne Einlagerung":"Nur Boote • Einlagerung für diese FC nicht freigegeben");
        trip=null;
        travelNotice="";
        if (!RouteAllowed(fc,cid,test,inventory) || InDuty ||
            (title ? !TitleReady(true) : !client.IsLoggedIn || !automationPlayer.IsLoaded || automationPlayer.ContentId==0))
        {
            CancelTrip("Anmeldung, Teamrechte und Rückkehr prüfen.",fault:SafetyFault.Start);
            return;
        }
        try
        {
            automationRead.Refresh();
            var target=ReadDestination(fc,cid);
            roundCompanies++;
            trip=new(fc,target,title?0UL:automationPlayer.ContentId,Environment.TickCount64,test);
            travelOwnsRequest=false;
            nextTravelCheck=0;
            RequestTravelRead();
        }
        catch (InvalidOperationException ex) { CancelTrip(ex.Message,fault:SafetyFault.Start); }
        catch (Exception) { CancelTrip("AutoRetainer-Daten fehlen oder widersprechen der FC. Zuordnung prüfen.",fault:SafetyFault.Start); }
    }

    private void CancelTrip(string reason,bool manual=false,SafetyFault fault=SafetyFault.Reise)
    {
        travelNotice=reason;
        if(panelRun==null && (safety.Running || AutomationRunning)) safety.Note(reason);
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
            bool inventory=withDeposit && !withVessels;
            if (!RouteAllowed(route.Fc,route.Target.CID,route.Visit!=null,inventory))
            {
                CancelTrip("Freigabe, Zuordnung oder Rückkehr nicht mehr gültig.");
                return;
            }
            bool loading=condition[ConditionFlag.BetweenAreas] || condition[ConditionFlag.BetweenAreas51];
            var cid=client.IsLoggedIn && automationPlayer.IsLoaded?automationPlayer.ContentId:0UL;
            bool live=cid!=0 && !loading;
            bool busy=IsTravelBusy();
            if (!busy) { travelOwnsRequest=false; route.EndObservation(); }
            else if (!travelOwnsRequest && route.Phase==TravelPhase.Workshop && !route.ObservingTravel(now))
            {
                CancelTrip("Anderer Auftrag in Lifestream erkannt.");
                return;
            }
            bool fromTitle=route.AwaitingTitle;
            if(fromTitle && !TitleReady(true))
            { CancelTrip("Titelmenü nicht mehr bereit. Keine Anmeldung gesendet.",manual:true); return; }
            bool ready=safety.Delay(now)==0 && travelRead.Ready && !arrivals.Pending && (fromTitle || !preLoginJob) &&
                health.State(now,config.PollSeconds)==SyncState.Connected;
            var frame=new TravelState(cid,live?CurrentCompany():0,client.TerritoryType,loading || live && (automationPlayer.HomeWorld.RowId==0 || automationPlayer.CurrentWorld.RowId==0),
                InDuty || condition[ConditionFlag.InCombat],busy,ready,true,
                live && automationPlayer.HomeWorld.RowId!=0 && automationPlayer.HomeWorld.RowId==automationPlayer.CurrentWorld.RowId,
                condition[ConditionFlag.Occupied] || condition[ConditionFlag.OccupiedInEvent] ||
                condition[ConditionFlag.Casting] || condition[ConditionFlag.WatchingCutscene] ||
                condition[ConditionFlag.OccupiedInCutSceneEvent] || condition[ConditionFlag.LoggingOut],
                live && InsideHousing());
            if(route.CheckPlot && live && !busy && !frame.Loading && frame.Company==route.Fc &&
                cid==route.Target.CID && WorkshopTrip.District(frame.Zone) && !frame.Inside)
                frame=frame with { Plot=TravelDistance(route.Phase==TravelPhase.Workshop) };
            if(inventory && (loading || !live || cid!=route.Target.CID || frame.Company!=route.Fc ||
                !WorkshopTrip.IsWorkshop(frame.Zone) || busy || frame.Occupied))
            { CancelTrip("Truhenauftrag • Werkstatt verlassen oder Charakter beschäftigt."); return; }
            var previousReason=route.PendingReason;
            var step=route.Tick(now,frame);
            if(route.Running && route.PendingReason is {} waitReason && previousReason!=waitReason)
                safety.Note(waitReason+" • warte bis zu 10 s");
            if(step==TravelStep.Wait && route.Running)
                route.ExplainWait(frame,travelRead.Ready,arrivals.Pending || preLoginJob,safety.Delay(now)>0);
            if(route.Phase==TravelPhase.Workshop && route.TrackZone(frame))
                safety.Note($"Reise • Gebiet {frame.Zone} • {route.Status} • Lifestream {(busy?"aktiv":"frei")}");
            if (!route.Running)
            {
                if (route.Phase==TravelPhase.Stopped) CancelTrip($"{route.Status} (Gebiet {frame.Zone})",fault:now>=route.Deadline?SafetyFault.Zeitlimit:SafetyFault.Reise);
                else
                {
                    travelOwnsRequest=false;
                    safety.Note("Werkstatt erreicht • FC bestätigt");
                    if(inventory)
                    {
                        if(!LocalWorkshop(route.Fc,route.Target.CID) || automationRead.Flag("AutoRetainer.PluginState.IsBusy") ||
                            automationRead.Flag("AutoRetainer.PluginState.GetMultiModeStatus") || SelectVisible() || ChestShown())
                        { CancelTrip("Vor dem Einlagern AutoRetainer und offene Menüs prüfen."); return; }
                        if(LiveRules(route.Fc) is not {Enabled:true} currentRules || !currentRules.ValidLayout())
                        { CancelTrip("Fachregel nicht verfügbar."); return; }
                        panelRun=new(now){Chest=new(currentRules),WaitingForPanel=true,
                            Deadline=now+45000,Status="Vorhandene Verkaufsartikel prüfen"};
                    }
                    else if ((route.Visit!=null || withVessels) && route.Phase==TravelPhase.Done) panelRun=new(now);
                }
                return;
            }
            if (step==TravelStep.Wait) return;
            if (step==TravelStep.Refresh) { RequestTravelRead(); return; }
            automationRead.Refresh();
            if (automationRead.Flag("AutoRetainer.PluginState.GetMultiModeStatus"))
            { CancelTrip("AutoRetainer MultiMode ist aktiv. Vor dem Einzelstart ausschalten."); return; }
            if(IsTravelBusy()) { CancelTrip("Lifestream führt bereits einen Auftrag aus."); return; }
            if(automationRead.Flag("AutoRetainer.PluginState.IsBusy"))
            { CancelTrip("AutoRetainer führt bereits einen Auftrag aus."); return; }
            if(!fromTitle && automationRead.Loaded("vnavmesh")==true && (automationRead.Flag("vnavmesh.Path.IsRunning") ||
                automationRead.Flag("vnavmesh.SimpleMove.PathfindInProgress")))
            { CancelTrip("vnavmesh bewegt den Charakter oder sucht bereits einen Weg."); return; }
            if(route.Visit!=null) VerifyVisit();
            TravelCharacter target;
            try { target=ReadDestination(route.Fc,route.Target.CID); }
            catch(InvalidOperationException ex) { CancelTrip(ex.Message); return; }
            if(step is TravelStep.FrontDoor or TravelStep.Entrance)
            {
                if(route.IdentityError(target.CID,target.FCID,cid,frame.Company) is {} problem)
                { CancelTrip(problem); return; }
                if(target.Name!=route.Target.Name || target.World!=route.Target.World)
                { CancelTrip("AutoRetainer • Name oder Heimatwelt des Zielcharakters geändert."); return; }
                if(target.FCID==0 && !route.ReportedLiveFc)
                {
                    route.ReportedLiveFc=true;
                    safety.Note("AutoRetainer ohne FC-ID • aktive FC und Charakter im Spiel bestätigt");
                }
            }
            if(step==TravelStep.FrontDoor)
            {
                var proximity=LocatePlot(out var plot);
                if(proximity==PlotProximity.Unknown)
                {
                    if(route.PendingReason==null) safety.Note("Grundstück wird geladen • warte bis zu 10 s");
                    route.WaitForEstate(now,plot.Id==0?"FC-Grundstück fehlt":"Bezirk, Welt oder Eingangsmarkierung unklar",step,frame.Zone);
                    return;
                }
                if(proximity!=PlotProximity.Near)
                { CancelTrip("FC-Grundstück außerhalb des Hauswegs • kein weiterer Teleport."); return; }
                route.EstateConfirmed();
                if(objects.LocalPlayer is not {} local || !HouseApproach.Valid(local.Position) || !HouseApproach.Valid(plot.Position))
                { CancelTrip("Position am Gildenhaus ungültig."); return; }
                var origin=local.Position;
                var marker=HouseApproach.ApproachMarker(plot,origin,EntranceGround,out var source);
                panelRun=new(now){Entrance=true,RawPlot=plot,Exterior=marker,Status="Gildengrundstück bestätigt • Haustür suchen",Deadline=now+90000};
                safety.Note($"Bezirk {plot.Ward+1} • Grundstück {plot.Index+1} • zu Fuß zur Haustür");
                safety.Note($"Markierung • horizontal {HouseApproach.Horizontal(origin,plot.Position):F1} m • Höhendifferenz {plot.Position.Y-origin.Y:F1} m • Zielhöhe aus {source}");
                return;
            }
            if(step==TravelStep.Entrance)
            {
                if(!OwnCompanyHouse(out var reason,out var pending))
                {
                    if(pending)
                    {
                        if(route.PendingReason!=reason) safety.Note(reason+" • warte bis zu 10 s");
                        route.WaitForEstate(now,reason,step,frame.Zone);
                    }
                    else CancelTrip(reason+" • kein Zutritt.");
                    return;
                }
                route.EstateConfirmed();
                panelRun=new(now){Entrance=true,Status="Gildenhaus bestätigt • Eingang zur Werkstatt suchen",Deadline=now+90000};
                safety.Note(panelRun.Status);
                return;
            }
            if (target.Name!=route.Target.Name || target.World!=route.Target.World ||
                !pi.GetIpcSubscriber<object>("Lifestream.Abort").HasAction)
            {
                CancelTrip("Ziel geändert oder Stoppfunktion fehlt.");
                return;
            }
            if(step==TravelStep.Travel && WorkshopTrip.District(client.TerritoryType) &&
                TravelDistance()!=PlotProximity.Far)
            { CancelTrip("Standort am Gildenhaus prüfen. Kein Teleport."); return; }
            if(step==TravelStep.Travel && (InsideHousing() || WorkshopTrip.IsHouse(client.TerritoryType)))
            { CancelTrip("Standort im Haus geändert. Kein Teleport."); return; }
            if(step==TravelStep.Travel && pi.GetIpcSubscriber<bool?>("Lifestream.HasFreeCompanyHouse").InvokeFunc()!=true)
            {
                CancelTrip("Kein erreichbarer FC-Hausätheryt auf der Heimatwelt.");
                return;
            }
            if(fromTitle && (step!=TravelStep.Switch || !TitleReady(true)))
            { CancelTrip("Anmeldung nicht mehr verfügbar.",manual:true); return; }
            if(!Permit(step==TravelStep.Switch?AutomationAction.Wechsel:AutomationAction.Werkstattreise,fromTitle))
            {
                if(safety.Running) CancelTrip("Reisefreigabe abgelaufen. Kein Auftrag gesendet.");
                return;
            }
            if (step==TravelStep.Switch)
            {
                if(fromTitle) safety.Note("Titelmenü • Anmeldung über Lifestream");
                // ECommons.ErrorCode.Success is zero. Only the subsequent login proves arrival.
                int code=pi.GetIpcSubscriber<string,string,int>("Lifestream.ChangeCharacter").InvokeFunc(target.Name,target.World);
                if (code!=0) { CancelTrip($"Charakterwechsel abgelehnt (Code {code})."); return; }
            }
            else
            {
                safety.Note($"Außerhalb des Hauswegs • Gebiet {frame.Zone} • Lifestream zum Gildenhaus");
                // One owner for teleport, movement, entrance interaction and workshop selection.
                pi.GetIpcSubscriber<string,object>("Lifestream.ExecuteCommand").InvokeAction("workshop");
            }
            travelOwnsRequest=IsTravelBusy();
            if(step==TravelStep.Travel)
            {
                route.Dispatched(now,travelOwnsRequest);
                safety.Note(route.Status);
            }
        }
        catch (Exception ex) { CancelTrip($"Reiseschnittstelle • {route.Status} ({ex.GetType().Name})",fault:SafetyFault.Schnittstelle); }
    }

    private string TravelProgress(WorkshopTrip route)=>
        panelRun?.Status??route.Status;

    private void DrawTrip(bool showStop=true)
    {
        if(showStop) DrawSafety();
        if(safety.Running)
            Line($"Aktionen {safety.Count}/{safety.Limit} • Mindestpause noch {safety.Delay(Environment.TickCount64)/1000d:F1} s");
        if (panelRun is {} run)
        {
            Line(run.Status);
            if(run.Chest is {} chest && chest.Pages.Count>0 && ImGui.CollapsingHeader("Truhenvorschau • gelesene Plätze"))
                foreach(var (page,slots) in chest.Pages) DrawGrid(chest.Rules,slots,page);
            Hint($"Zeitlimit {(Math.Max(0,run.Deadline-Environment.TickCount64)+999)/1000} s");
            if (run.Handoff!=null) Hint("Für laufende Spielaktionen AutoRetainer direkt stoppen.");
            if (ImGui.Button(run.Handoff==null?"Auftrag stoppen":"Überwachung beenden")) CancelTrip("Manuell gestoppt.",manual:true);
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
