namespace SubmarineTrackerSync;

internal enum AutomationAction
{
    Wechsel, Werkstattreise, Wegsuche, Bewegung, Zielwahl, Werkstattpult, Gildentruhe,
    Fachwechsel, Einlagerung, TruheSchließen, Testpult, Bootsliste, Zurück, Testtruhe, Eingang, WerkstattBetreten, HausBetreten, MengeBestätigen
}

internal enum SafetyDecision { Allow, Wait, Block }
internal enum SafetyFault { Start, Reise, Werkstatt, Truhe, Verbindung, Zeitlimit, Bestätigung, Schnittstelle, Aktionslimit, Reservierung }
internal readonly record struct SafetyEntry(DateTimeOffset Time,int Round,int Count,string Event)
{
    public override string ToString()=>$"{Time:HH:mm:ss} · Runde {Round} · #{Count} · {Event}";
}

// All mutations occur on the plugin's framework thread. Wall time is only for display.
internal sealed class AutomationSafety
{
    internal const int MinGentleIntervalMs=250;
    internal static int IntervalMs(int seconds,bool gentle,int gentleIntervalMs)
    {
        int standard=1000*Math.Clamp(seconds,MinSeconds,MaxSeconds);
        // Zero means no separate millisecond value has been saved yet.
        return gentle && gentleIntervalMs>0 ? Math.Clamp(gentleIntervalMs,MinGentleIntervalMs,MaxSeconds*1000) : standard;
    }
    internal const int MinSeconds=2,MaxSeconds=10,MaxActions=300,MaxFailures=3,HistorySize=100;
    internal Action<SafetyFault>? OnFault {get;set;}
    private readonly Queue<SafetyEntry> history=new(HistorySize);
    private long next,started;
    private int round,interval;
    private long? transferStarted;
    internal int FixedMs {get;private set;}
    internal int ExtraMs {get;private set;}
    internal void TransferConfirmed(long now)
    {
        if(!Running || transferStarted is not long sent) return;
        transferStarted=null;
        if(FixedMs==0) return;
        int previous=ExtraMs;
        ExtraMs=ServerPacing.Adjust(previous,now-sent,1500);
        // If a confirmation is slow, leave a recovery gap even when the ordinary interval elapsed.
        next=Math.Max(next,Math.Max(sent+interval+FixedMs+ExtraMs,now+FixedMs+ExtraMs));
        if(previous!=ExtraMs) Note($"Transfer bestätigt • dynamischer Zuschlag {ExtraMs} ms");
    }
    internal bool Running {get;private set;}
    internal bool Locked {get;private set;}
    internal int Count {get;private set;}
    internal int Limit {get;private set;}
    internal int Failures {get;private set;}
    internal string Reason {get;private set;}="";
    internal IEnumerable<SafetyEntry> History=>history;
    internal long Delay(long now)=>Math.Max(0,next-now);
    internal void Note(string description)
    {
        if(history.Count>=HistorySize) history.Dequeue();
        history.Enqueue(new(DateTimeOffset.Now,round,Count,description));
    }
    internal void Clear()=>history.Clear();
    internal bool Begin(long now,int seconds,int limit,bool gentle=false,int delayMs=ServerPacing.DefaultMs,int gentleIntervalMs=0)
    {
        if(Locked || Running) return false;
        round++;
        Count=0;
        Limit=Math.Clamp(limit,1,MaxActions);
        interval=IntervalMs(seconds,gentle,gentleIntervalMs);
        FixedMs=ServerPacing.Fixed(gentle,delayMs);
        ExtraMs=0;
        transferStarted=null;
        if(FixedMs>0) next=Math.Max(next,now+FixedMs);
        Running=true;
        started=now;
        Reason="";
        Note(FixedMs==0?"Gestartet":$"Gestartet • Schonmodus {interval} ms +{FixedMs} ms");
        return true;
    }
    internal void Lock(string reason)
    {
        Locked=true;
        Running=false;
        Reason=reason;
        Note(reason);
    }
    internal void Unlock()
    {
        if(!Locked || Running) return;
        Locked=false;
        Reason="";
        Failures=0;
        Note("Manuell freigegeben");
    }
    internal void Finish(bool completed)
    {
        if(!Running) return;
        Running=false;
        if(completed) Failures=0;
        Note(completed?"Abgeschlossen":"Abgebrochen");
    }
    internal void Fail(SafetyFault fault,bool uncertain=false)
    {
        if(!Running) return;
        Running=false;
        Failures++;
        OnFault?.Invoke(fault);
        Note($"Fehler {Failures} · {fault}");
        if(uncertain) Lock("Unbestätigte Verschiebung. Inventar und Truhe prüfen.");
        else if(Failures>=MaxFailures) Lock("Drei fehlgeschlagene Runden. Ursache vor dem Neustart prüfen.");
    }
    internal bool Monitor(long now,int failures,long? syncAge,int pollSeconds)
    {
        if(!Running || Locked) return false;
        if(now<started || now-started>=1800000)
        {
            OnFault?.Invoke(SafetyFault.Zeitlimit);
            Lock("Zeitlimit der Runde erreicht.");
            return false;
        }
        if(failures!=0 || !syncAge.HasValue || syncAge.Value>pollSeconds*1000L+10000)
        {
            Fail(SafetyFault.Verbindung);
            return false;
        }
        return true;
    }
    internal SafetyDecision Reserve(long now,AutomationAction action,bool fresh)
    {
        if(!Running || Locked) return SafetyDecision.Block;
        if(Count>=Limit)
        {
            OnFault?.Invoke(SafetyFault.Aktionslimit);
            Lock("Aktionslimit erreicht. Restliche Aufträge verworfen.");
            return SafetyDecision.Block;
        }
        if(!fresh || now<next) return SafetyDecision.Wait;
        // Reserve before dispatch, including failed attempts. No catch-up bursts after a stalled frame.
        // A pending path must finish and a selected target must still match before dispatch.
        // Never shorten the previous reservation, movement or world interaction.
        bool local=action is AutomationAction.Wegsuche or AutomationAction.Zielwahl;
        next=now+(local ? 250 : interval)+FixedMs+ExtraMs;
        if(action==AutomationAction.Einlagerung) transferStarted=now;
        Count++;
        Note(action.ToString());
        return SafetyDecision.Allow;
    }
}

// Compare every inventory slot while the chest is open. Only a pending move may change its source.
internal sealed class BagGuard
{
    private Cell[]? snapshot;
    internal bool Matches(Cell[] bags,int pending=-1)
    {
        snapshot??=(Cell[])bags.Clone();
        if(snapshot.Length!=bags.Length) return false;
        for(int i=0;i<bags.Length;i++)
            if(i!=pending && bags[i]!=snapshot[i]) return false;
        return true;
    }
    internal void Confirm(int index,Cell source)=>snapshot![index]=source;
}
