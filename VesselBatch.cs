namespace SubmarineTrackerSync;

// Read-only IPC projection. Missing selection data must never mean "no airships".
internal sealed class VesselSnapshot
{
    public ulong CID {get;set;}
    public ulong FCID {get;set;}
    public Guid? InventoryCleanupPlan {get;set;}
    public HashSet<string>? EnabledAirships {get;set;}
    public HashSet<string>? EnabledSubs {get;set;}
    public List<VesselTimer>? OfflineSubmarineData {get;set;}
    public Dictionary<string,VesselPlan>? AdditionalSubmarineData {get;set;}
}
internal sealed class VesselTimer
{
    public string Name {get;set;}="";
    public uint ReturnTime {get;set;}
}
internal sealed class VesselPlan
{
    public int VesselBehavior {get;set;}=-1;
}

internal sealed class VesselConflict(string message) : InvalidOperationException(message);

internal sealed class VesselBatch
{
    private readonly Dictionary<string,uint> due=new(StringComparer.Ordinal);
    internal int Count=>due.Count;
    private Dictionary<string,uint>? awaiting;
    internal bool NeedsEvidence=>awaiting is {Count:>0};
    internal string Unverified=>awaiting==null?"":string.Join(", ",awaiting.Keys);
    private readonly List<string> sailing=[];
    internal IReadOnlyList<string> Sailing=>sailing;
    private static bool Same(string? left,string right)=>string.Equals(left?.Trim().Normalize(),right.Trim().Normalize(),StringComparison.OrdinalIgnoreCase);
    // The enabled name remains the key for the plan. Match timer rows consistently
    // across preparation, panel evidence and resend confirmation.
    private static int Timers(List<VesselTimer>? rows,string name,out uint timer)
    {
        timer=0;
        int matches=0;
        if(rows!=null)
            foreach(var row in rows)
                if(row!=null && row.Name.AsSpan().Trim().Equals(name.AsSpan().Trim(),StringComparison.OrdinalIgnoreCase))
                {
                    matches++;
                    timer=row.ReturnTime;
                }
        return matches;
    }
    private static Boat? Named(Group? g,string name,string source)
    {
        if(g==null) return null;
        Boat? match=null;
        foreach(var b in g.Boats)
        {
            if(!Same(g.Labels?.GetValueOrDefault(b.Id),name)) continue;
            if(match!=null) throw new VesselConflict($"{name} • Name in {source} mehrfach vorhanden.");
            match=b;
        }
        return match;
    }
    private static string Time(uint? t)=>t is null or 0?"–":DateTimeOffset.FromUnixTimeSeconds(t.Value).ToLocalTime().ToString("dd.MM. HH:mm:ss");
    internal static VesselBatch Prepare(VesselSnapshot s,Group group,long utc,Group? local=null,Group? workshop=null,bool refreshed=false)
    {
        if (s.EnabledAirships is not { Count:0 })
            throw new InvalidOperationException("Luftschiffe in AutoRetainer deaktivieren und Auswahl prüfen.");
        if (s.EnabledSubs is not {Count: >0 and <=4} || s.OfflineSubmarineData==null || s.AdditionalSubmarineData==null)
            throw new InvalidOperationException("U-Boot-Auswahl und Daten in AutoRetainer prüfen.");
        var batch=new VesselBatch();
        var ids=new HashSet<uint>();
        foreach (var name in s.EnabledSubs)
        {
            if(string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("AutoRetainer • Leerer Bootsname in der aktiven Auswahl. Auswahl prüfen.");
            int matches=Timers(s.OfflineSubmarineData,name,out var timer);
            if(matches==0)
                throw new InvalidOperationException($"{name} • AutoRetainer hat keinen Bootseintrag. Name und Auswahl prüfen.");
            if(matches>1)
                throw new InvalidOperationException($"{name} • AutoRetainer meldet {matches} Einträge. Doppelte Namen prüfen.");
            if(timer==0)
                throw new InvalidOperationException($"{name} • AutoRetainer meldet keine Rückkehrzeit. Auftrag am Pult prüfen.");
            if (s.AdditionalSubmarineData.GetValueOrDefault(name)?.VesselBehavior is not (>=1 and <=4))
                throw new InvalidOperationException($"{name} • in AutoRetainer eine Entsendung statt nur Abholung wählen.");
            var team=Named(group,name,"Team");
            var tracker=Named(local,name,"lokalem Tracker");
            var live=Named(workshop,name,"Werkstatt");
            var id=live?.Id??tracker?.Id??team?.Id;
            if(id is null or 0) throw new VesselConflict($"{name} • Kein passender Bootsname im Team, im Tracker oder in der Werkstatt.");
            if((team!=null && team.Id!=id) || (tracker!=null && tracker.Id!=id) || !ids.Add(id.Value))
                throw new VesselConflict($"{name} • Widersprüchliche oder doppelte Registrierungs-ID.");
            var boat=group.Boats.SingleOrDefault(b=>b.Id==id);
            if(boat==null) throw new VesselConflict($"{name} • Registrierung {id} fehlt im Team.");
            if(Voyages.Collected(group,boat))
                throw new VesselConflict($"{name} • Für die Rückkehr {Time(boat.Return)} ist bereits eine Abholung erfasst.");
            var current=workshop?.Boats.SingleOrDefault(b=>b.Id==id);
            var stored=local?.Boats.SingleOrDefault(b=>b.Id==id);
            if(current!=null && live==null)
                throw new VesselConflict($"{name} • Die Werkstatt meldet einen anderen Namen für Registrierung {id}.");
            // Never use an offline timer as evidence against a newer voyage or a confirmed pickup.
            bool confirmed=current!=null && current.Return==boat.Return && boat.Return!=0;
            // Only a new team read can supersede an expired offline cache without live data.
            // A future voyage never enters due or counts as a successful resend.
            bool expiredCache=refreshed && workshop==null && team!=null && tracker!=null &&
                stored?.Return==timer && timer<=utc && !Voyages.Collected(local!,tracker);
            if(boat.Return>utc && timer<=utc && (confirmed || expiredCache) &&
               (stored==null || stored.Return<=boat.Return))
            {
                batch.sailing.Add($"{name} • laut Team unterwegs bis {Time(boat.Return)} • nicht als fällig gezählt");
                continue;
            }
            if(expiredCache && timer<boat.Return && boat.Return<=utc)
            {
                // Both sources agree it is due. Opening the panel may refresh the cache.
                // Require a separate observation of this exact voyage before counting a resend.
                batch.due.Add(name,boat.Return);
                (batch.awaiting??=new(StringComparer.Ordinal)).Add(name,id.Value);
                continue;
            }
            if(boat.Return==0 || current!=null && !confirmed || stored!=null && stored.Return>boat.Return ||
               team==null && !confirmed && tracker?.Return!=boat.Return ||
               timer!=boat.Return && !(confirmed && timer<boat.Return && boat.Return<=utc))
                throw new VesselConflict($"{name} • Rückkehrzeiten • AutoRetainer {Time(timer)} • Team {Time(boat.Return)} • lokal {Time(stored?.Return)} • Werkstatt {Time(current?.Return)}");
            timer=boat.Return;
            if (timer<=utc) batch.due.Add(name,timer);
        }
        if (batch.Count==0) throw new InvalidOperationException(batch.sailing.Count==0 ?
            "Kein aktiviertes U-Boot ist fällig." : "Kein aktiviertes U-Boot ist fällig. "+string.Join(" | ",batch.sailing));
        return batch;
    }

    // Called only after the panel or AutoRetainer has acknowledged the interaction.
    internal void ObservePanel(VesselSnapshot snapshot,Group? workshop)
    {
        if(awaiting==null) return;
        foreach(var (name,expected) in due)
        {
            if(!awaiting.TryGetValue(name,out var id)) continue;
            var live=Named(workshop,name,"Werkstatt");
            var byId=workshop?.Boats.SingleOrDefault(b=>b.Id==id);
            if(live!=null && live.Id!=id || byId!=null && live==null)
                throw new VesselConflict($"{name} • Registrierung am geöffneten Pult abweichend.");
            if(byId!=null)
            {
                if(byId.Return==expected) awaiting.Remove(name);
                continue;
            }
            int matches=Timers(snapshot.OfflineSubmarineData,name,out var timer);
            if(matches==1 && timer==expected) awaiting.Remove(name);
        }
    }

    // Up to four boats. Reuse the last result while the same boats are outstanding.
    private int previousMask=-1;
    private string[] outstanding=[];
    internal string[] Pending(VesselSnapshot s,long utc)
    {
        int mask=0, bit=1;
        foreach (var (name,oldTimer) in due)
        {
            int matches=Timers(s.OfflineSubmarineData,name,out var timer);
            if (matches!=1 || timer<=utc || timer<=oldTimer || awaiting?.ContainsKey(name)==true) mask|=bit;
            bit<<=1;
        }
        if (previousMask!=mask)
        {
            previousMask=mask;
            outstanding=new string[System.Numerics.BitOperations.PopCount((uint)mask)];
            bit=1;
            int index=0;
            foreach (var name in due.Keys)
            {
                if ((mask&bit)!=0) outstanding[index++]=name;
                bit<<=1;
            }
        }
        return outstanding;
    }
}

internal sealed class CleanupPlan
{
    public Guid GUID {get;set;}
    public List<uint>? IMDiscardList {get;set;}
    public bool AdditionModeDiscardList {get;set;}=true;
    internal bool Safe(CleanupPlan defaults)=>IMDiscardList is {Count:0} &&
        (!AdditionModeDiscardList || defaults.IMDiscardList is {Count:0});
}

internal enum HandoffProbe { Waiting, Timeout, Blocked, Busy, Idle }
internal enum HandoffPhase { Opening, Menu, Working, Settling, NoPanel, NoWorker, Finished }

// Observe AutoRetainer only. An open menu alone never authorizes a chest transfer.
internal sealed class PanelHandoff(long openedAt)
{
    internal bool ActiveSeen { get; private set; }
    private long? menuAt,freeSince;
    private long? unavailableSince;
    internal string? MissingChannel { get; private set; }

    // Only the three read-only status calls may wait. No panel or inventory
    // action is ever retried. Missing time cannot count toward five idle seconds.
    internal HandoffProbe Probe(long now,Func<string,bool?> read)
    {
        if(unavailableSince is long start && now-start>=10000) return HandoffProbe.Timeout;
        const string travel="Lifestream.IsBusy";
        const string multi="AutoRetainer.PluginState.GetMultiModeStatus";
        const string worker="AutoRetainer.PluginState.IsBusy";
        if(read(travel) is not bool moving) return Missing(travel);
        if(moving) return HandoffProbe.Blocked;
        if(read(multi) is not bool enabled) return Missing(multi);
        if(enabled) return HandoffProbe.Blocked;
        if(read(worker) is not bool busy) return Missing(worker);
        MissingChannel=null;
        unavailableSince=null;
        return busy ? HandoffProbe.Busy : HandoffProbe.Idle;

        HandoffProbe Missing(string channel)
        {
            freeSince=null;
            unavailableSince??=now;
            MissingChannel=channel;
            return HandoffProbe.Waiting;
        }
    }

    internal HandoffPhase Tick(long now,bool busy,bool menu,bool occupied)
    {
        if(MissingChannel!=null) throw new InvalidOperationException("Statusabfrage unvollständig.");
        if(menu) menuAt??=now;
        if(busy) ActiveSeen=true;
        if(!ActiveSeen)
        {
            if(menuAt is long seen) return now-seen>=30000 ? HandoffPhase.NoWorker : HandoffPhase.Menu;
            return now-openedAt>=15000 ? HandoffPhase.NoPanel : HandoffPhase.Opening;
        }
        if(busy || menu || occupied)
        {
            freeSince=null;
            return HandoffPhase.Working;
        }
        freeSince??=now;
        return now-freeSince.Value>=5000 ? HandoffPhase.Finished : HandoffPhase.Settling;
    }
}
