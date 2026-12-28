namespace SubmarineTrackerSync;

// Only this small projection of AutoRetainer's offline data is needed. Never persist it.
internal sealed class TravelCharacter
{
    public ulong CID { get; set; }
    public ulong FCID { get; set; }
    public string Name { get; set; }="";
    public string World { get; set; }="";
    internal bool ValidFor(ulong character,ulong company) =>
        character!=0 && company!=0 && CID==character && (FCID==0 || FCID==company) &&
        !string.IsNullOrWhiteSpace(Name) && Name!="Unknown" && !string.IsNullOrWhiteSpace(World);
}

// Only a complete team read that began after the latest request may open the gate.
internal sealed class TravelReadGate
{
    private long requested,started=-1,completed=-1;
    internal void Request()=>requested++;
    internal void Begin(bool full)=>started=full?requested:-1;
    internal void Finish(bool valid) { if (valid && started>=0) completed=started; }
    internal bool Ready=>requested>0 && completed==requested;
}

internal enum TravelPhase { Check, Login, Recheck, Workshop, Done, Stopped }
internal enum TravelStep { Wait, Switch, Refresh, Travel, Entrance, FrontDoor }
internal readonly record struct TravelState(ulong Character,ulong Company,uint Zone,bool Loading,
    bool Restricted,bool Busy,bool Verified,bool Authorized,bool Home,bool Occupied,bool Inside=false,PlotProximity Plot=PlotProximity.Unknown);

internal sealed class WorkshopTrip(ulong fc,TravelCharacter target,ulong origin,long start,bool test=false)
{
    internal WorkshopVisit? Visit {get;}=test?new():null;
    internal ulong Fc { get; }=fc;
    internal TravelCharacter Target { get; }=target;
    internal TravelPhase Phase {get;private set;}=TravelPhase.Check;
    internal long Deadline {get;private set;}=start+30000;
    internal bool Running=>Phase is not (TravelPhase.Stopped or TravelPhase.Done);
    internal string Status {get;private set;}=test?"Wegtest • Teamfreigabe prüfen":"Teamfreigabe und Rückkehr prüfen";
    private bool doorStarted,entranceStarted;
    private bool loggedOut;
    private long estateUntil=-1;
    private TravelStep pendingEstate;
    private uint pendingZone;
    private string missing="";
    internal string? PendingReason=>estateUntil>=0?missing:null;
    internal bool ReportedLiveFc;

    internal string? IdentityError(ulong cid,ulong offlineFc,ulong liveCid,ulong liveFc)
    {
        if(cid==0 || cid!=Target.CID || liveCid!=cid) return "Charakter-ID stimmt nicht mit der Zuordnung überein.";
        if(Fc==0 || liveFc!=Fc) return "Aktive FC im Spiel nicht bestätigt.";
        if(offlineFc!=0 && offlineFc!=Fc) return "AutoRetainer meldet eine andere FC.";
        return null;
    }

    // Only reissue a local check. Never resend a teleport, login or interaction.
    internal TravelStep WaitForEstate(long now,string reason,TravelStep step=TravelStep.Wait,uint zone=0)
    {
        if(estateUntil<0) estateUntil=now+10000;
        if(step!=TravelStep.Wait) { pendingEstate=step; pendingZone=zone; }
        missing=reason;
        Status=reason+" • erneute Prüfung (max. 10 s)";
        return TravelStep.Wait;
    }
    internal void EstateConfirmed()
    {
        estateUntil=-1;
        pendingEstate=TravelStep.Wait;
    }
    internal bool AwaitingTitle=>origin==0 && Phase==TravelPhase.Check && Visit==null;
    internal bool CheckPlot=>!doorStarted && !entranceStarted && Phase is TravelPhase.Check or TravelPhase.Recheck or TravelPhase.Workshop;

    private TravelStep Approach(long now,bool exterior)
    {
        idleSince=-1;
        Deadline=now+120000;
        if(exterior)
        {
            doorStarted=true;
            Status="Haus in der Nähe • Grundstück prüfen";
            return TravelStep.FrontDoor;
        }
        entranceStarted=true;
        Status="Im Haus • Eigentümer prüfen";
        return TravelStep.Entrance;
    }
    private uint departure;
    private long idleSince=-1,ackUntil=-1;
    private uint lastZone;
    private bool observing;
    internal void Dispatched(long now,bool busy)
    {
        ackUntil=busy?-1:now+2000;
        Status=busy?"Lifestream aktiv • zur Werkstatt":"Reise gesendet • warte auf Lifestream";
    }
    // A delayed busy signal is not proof of ownership. Observe only, never abort that task.
    internal void EndObservation() { if(observing) { observing=false; ackUntil=-1; } }
    internal bool ObservingTravel(long now)
    {
        if(now<=ackUntil) observing=true;
        return observing;
    }
    internal bool TrackZone(TravelState s)
    {
        if(s.Loading || s.Zone==0 || lastZone==s.Zone) return false;
        lastZone=s.Zone;
        return true;
    }
    internal void ExplainWait(TravelState s,bool synced,bool login,bool delay)
    {
        if(AwaitingTitle || Phase is not (TravelPhase.Check or TravelPhase.Recheck)) return;
        if(s.Verified && !s.Occupied && s.Character==Target.CID && s.Company==Fc &&
            District(s.Zone) && s.Plot==PlotProximity.Unknown && !s.Inside && !s.Loading) return;
        Status=s.Loading || s.Zone==0 ? "Gebiet oder Weltdaten laden" :
            login ? "Anmeldung und Teamdaten abgleichen" :
            !synced ? "Aktuellen Teamstand abrufen" :
            delay ? "Sicherheitspause vor Reise" :
            !s.Verified ? "Verbindung zum Team prüfen" :
            s.Company==0 ? "Gildenzugehörigkeit wird geladen" :
            s.Occupied ? "Charakter beschäftigt • offene Menüs schließen" : "Warte auf Reisefreigabe";
    }
    internal static bool IsWorkshop(uint zone)=>zone is 423 or 424 or 425 or 653 or 984;
    internal static bool IsHouse(uint zone)=>zone is >=282 and <=284 or >=342 and <=347 or >=649 and <=651 or >=980 and <=982;
    internal static bool District(uint zone)=>zone is 339 or 340 or 341 or 641 or 979;
    internal TravelStep Stop(string reason)
    {
        if (Running) { Phase=TravelPhase.Stopped; Status=reason; }
        return TravelStep.Wait;
    }

    internal TravelStep Tick(long now,TravelState s)
    {
        if (!Running) return TravelStep.Wait;
        if (estateUntil>=0 && now>=estateUntil) return Stop(missing+" • nach 10 s nicht bestätigt. Kein weiterer Auftrag.");
        if (now>=Deadline) return Stop("Zeitlimit • "+Status);
        if (!s.Authorized) return Stop("Freigabe, Zuordnung oder Rückkehr nicht mehr gültig.");
        if (s.Restricted) return Stop("Kampf oder Inhalt aktiv.");
        if (AwaitingTitle)
        {
            if (s.Character!=0 || s.Loading || s.Busy || s.Occupied)
                return Stop("Titelmenü verlassen oder Anmeldung bereits aktiv.");
            if (!s.Verified) { Status="Titelmenü • Teamfreigabe prüfen"; return TravelStep.Wait; }
            Phase=TravelPhase.Login;
            Status="Anmeldung • auf zugewiesenen Charakter warten";
            Deadline=now+180000;
            return TravelStep.Switch;
        }
        if (Phase==TravelPhase.Login)
        {
            if (s.Character==0) { loggedOut=true; return TravelStep.Wait; }
            if (s.Character!=Target.CID)
            {
                if (!loggedOut && s.Character==origin) return TravelStep.Wait;
                return Stop("Anderer Charakter angemeldet.");
            }
            if (s.Loading || s.Busy) return TravelStep.Wait;
            Phase=TravelPhase.Recheck;
            Deadline=now+45000;
            Status="Zielcharakter angemeldet • FC und Team erneut prüfen";
            return TravelStep.Refresh;
        }
        if (Phase==TravelPhase.Workshop && s.Loading) { idleSince=-1; return TravelStep.Wait; }
        if (s.Character==0 || s.Character!=(Phase==TravelPhase.Check?origin:Target.CID))
            return Stop("Anmeldung geändert.");
        if (s.Loading || s.Zone==0) { idleSince=-1; return TravelStep.Wait; }
        if (Phase==TravelPhase.Check && origin!=Target.CID)
        {
            if (!s.Verified) return TravelStep.Wait;
            if (s.Busy || s.Occupied) return Stop("Charakter oder Reisedienst belegt.");
            Phase=TravelPhase.Login;
            Status="Charakterwechsel • auf Zielcharakter warten";
            Deadline=now+180000;
            return TravelStep.Switch;
        }
        if (s.Company==0 && !s.Busy && (District(s.Zone) || IsHouse(s.Zone) || s.Inside))
            return WaitForEstate(now,"FC-ID im Spiel fehlt");
        if (s.Company==0 && Phase!=TravelPhase.Workshop) return TravelStep.Wait;
        if (s.Company!=0 && s.Company!=Fc) return Stop("Aktive FC stimmt nicht mit der Auswahl überein.");
        if (!s.Home) return Stop("Bitte zuerst auf die Heimatwelt zurückkehren.");
        if(pendingEstate!=TravelStep.Wait)
        {
            if(s.Zone!=pendingZone || s.Character!=Target.CID) return Stop("Standort oder Charakter während der Hausprüfung geändert.");
            if(!s.Verified || s.Occupied || s.Busy || s.Company!=Fc) return TravelStep.Wait;
            return pendingEstate;
        }
        if (IsWorkshop(s.Zone))
        {
            if (s.Company!=Fc || s.Busy || !s.Verified) return TravelStep.Wait;
            Phase=TravelPhase.Done;
            Status="Werkstatt erreicht • Reise beendet";
            return TravelStep.Wait;
        }
        if (Phase!=TravelPhase.Workshop)
        {
            if (!s.Verified || s.Occupied) return TravelStep.Wait;
            if (s.Busy) return Stop("Lifestream ist bereits belegt.");
            if(District(s.Zone) && !s.Inside && s.Plot==PlotProximity.Unknown)
            return WaitForEstate(now,"Grundstück oder Eingangsmarkierung fehlt • kein Teleport");
            Phase=TravelPhase.Workshop;
            departure=s.Zone;
            if(IsHouse(s.Zone) || s.Inside) return Approach(now,false);
            if(District(s.Zone) && s.Plot==PlotProximity.Near) return Approach(now,true);
            EstateConfirmed();
            Status="Teleport zum FC-Haus und Weg zur Werkstatt";
            departure=s.Zone;
            Deadline=now+180000;
            return TravelStep.Travel;
        }
        if (s.Zone!=departure && !District(s.Zone) && !IsHouse(s.Zone))
            return Stop("Unerwartetes Gebiet betreten.");
        if (IsHouse(s.Zone)) Status="Im Haus • Werkstatteingang suchen";
        else if (District(s.Zone)) Status="Im Wohngebiet • zum Hauseingang";
        if (s.Busy || lastZone!=0 && s.Zone!=lastZone) idleSince=-1;
        else if (idleSince<0) idleSince=now;
        else if(now-idleSince>=2000 && !doorStarted && !entranceStarted && District(s.Zone) &&
            !s.Inside && s.Plot==PlotProximity.Unknown && s.Company==Fc && s.Verified && !s.Occupied)
            return WaitForEstate(now,"Grundstück oder Eingangsmarkierung fehlt nach Anreise");
        else if(now-idleSince>=2000 && s.Company==Fc && s.Verified && !s.Occupied && !entranceStarted &&
            (IsHouse(s.Zone) || s.Inside || !doorStarted && District(s.Zone) && s.Plot==PlotProximity.Near))
            return Approach(now,!IsHouse(s.Zone) && !s.Inside);
        else if (now-idleSince>=12000) return Stop(doorStarted && District(s.Zone) ?
            "Hauseintritt nicht bestätigt. Zutritt zum Gildenhaus prüfen." : IsHouse(s.Zone) ?
            "Lifestream beendet • Weg vom Hauseingang zur Werkstatt prüfen." : District(s.Zone) ?
            "Lifestream beendet • FC-Hausweg zum Eingang und Zutritt prüfen." :
            "Lifestream beendet • kein Übergang zur Werkstatt erkannt.");
        return TravelStep.Wait;
    }
}

internal enum VisitStage { ToPanel, MainMenu, List, Back, Leaving, ToChest, Chest, Finished }
internal sealed class WorkshopVisit
{
    internal VisitStage Stage { get; private set; }
    internal bool AtChest=>Stage is VisitStage.ToChest or VisitStage.Chest;
    internal bool Navigating=>Stage is VisitStage.ToPanel or VisitStage.ToChest;
    internal long After {get; private set;}
    internal static bool Eligible(bool test,bool ready)=>test || ready;
    internal static bool Safe(bool resend,bool busy,bool multi)=>!resend && !busy && !multi;
    internal static bool Allows(AutomationAction action)=>action is AutomationAction.Wechsel or
        AutomationAction.Werkstattreise or AutomationAction.Wegsuche or AutomationAction.Bewegung or
        AutomationAction.Zielwahl or AutomationAction.Eingang or AutomationAction.HausBetreten or AutomationAction.WerkstattBetreten or AutomationAction.Testpult or AutomationAction.Bootsliste or
        AutomationAction.Zurück or AutomationAction.Testtruhe;
    internal static int Management(string[] entries,string label,string cancel)
    {
        if(entries.Length<2 || string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(cancel) ||
           label==cancel || entries[^1]!=cancel) return -1;
        int i=Array.IndexOf(entries,label);
        return i>=0 && Array.LastIndexOf(entries,label)==i ? i : -1;
    }
    internal static bool IsList(string[] entries,string label,string[] names)=>
        entries.Length>=2 && !entries.Contains(label) &&
        names.Any(n=>!string.IsNullOrWhiteSpace(n) && entries.SkipLast(1).Any(e=>e.Contains(n,StringComparison.Ordinal)));
    internal void Advance(VisitStage next,long now)
    {
        if((int)next!=(int)Stage+1 || (int)next>(int)VisitStage.Finished || now<After)
            throw new InvalidOperationException("Unerwarteter Schritt im Wegtest.");
        Stage=next;
        After=now+500;
    }
}

internal static class PanelReach
{
    internal static bool Close(float distance)=>distance is >=0 and <=3.5f;
}

internal static class WorkshopEntrance
{
    internal static bool Matches(ulong current,ulong owned)=>
        current!=0 && current!=ulong.MaxValue && current==owned;
    internal static int Find(string[] choices,string label)
    {
        if(string.IsNullOrWhiteSpace(label)) return -1;
        int i=Array.IndexOf(choices,label);
        return i>=0 && Array.LastIndexOf(choices,label)==i ? i : -1;
    }
}

internal enum PlotProximity { Unknown, Near, Far }
internal readonly record struct EstateDoor(ulong Id,int Ward,int Index,System.Numerics.Vector3 Position)
{
    internal static PlotProximity Locate(uint zone,int world,int ward,uint territory,int ownerWorld,int ownerWard,
        int index,int currentPlot,float distance)
    {
        if(!WorkshopTrip.District(zone) || !WorkshopTrip.District(territory) ||
           world<=0 || ownerWorld!=world || ward is <0 or >=30 || ownerWard is <0 or >=30 ||
           index is <0 or >=60) return PlotProximity.Unknown;
        if(territory!=zone || ward!=ownerWard) return PlotProximity.Far;
        if(!float.IsFinite(distance) || distance<0) return PlotProximity.Unknown;
        return currentPlot==index || distance<=65 ? PlotProximity.Near : PlotProximity.Far;
    }
    // A plot entrance from Lifestream is at the garden gate, not necessarily at the house door.
    // Only use it to prove distance when the game's own door marker is unloaded.
    internal static PlotProximity FromGate(PlotProximity initial,bool sameWard,bool onPlot,float distance)=>
        initial==PlotProximity.Unknown && sameWard && !onPlot && float.IsFinite(distance) && distance>65
            ? PlotProximity.Far : initial;
    internal bool IsDoor(System.Numerics.Vector3 point)=>
        System.Numerics.Vector3.DistanceSquared(Position,point)<=16;
    internal static bool Confirm(string expected,string prompt)=>
        !string.IsNullOrWhiteSpace(expected) && expected.Trim()==prompt.Trim();
}

internal static class DoorGuide
{
    // Some localized object rows contain grammatical annotations which are not displayed in game.
    internal static string Name(string value)
    {
        if(value.Contains('['))
            value=System.Text.RegularExpressions.Regex.Replace(value,@"\[[^\]]*\]","");
        return string.Join(" ",value.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
    }
    internal static bool Matches(bool exterior,uint id,string display,string primary,string secondary)
    {
        if(exterior ? id is 2002737 or 2002739 : id==2004353) return true;
        if(string.IsNullOrWhiteSpace(display)) return false;
        string key=Name(display);
        return key.Length>0 && (key.Equals(primary,StringComparison.OrdinalIgnoreCase) ||
            exterior && key.Equals(secondary,StringComparison.OrdinalIgnoreCase));
    }
    internal static System.Numerics.Vector3? Destination(EstateDoor? plot,System.Numerics.Vector3? found)
    {
        if(plot is not {} own) return found;
        return found is {} p && own.IsDoor(p) ? p : own.Position;
    }
    internal static bool CanSelect(bool identified,bool targetable,float distance)=>
        identified && targetable && PanelReach.Close(distance);
}
