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

internal sealed class VesselBatch
{
    private readonly Dictionary<string,uint> due=new(StringComparer.Ordinal);
    internal int Count=>due.Count;
    internal static VesselBatch Prepare(VesselSnapshot s,Group group,long utc)
    {
        if (s.EnabledAirships is not { Count:0 })
            throw new InvalidOperationException("Luftschiffe in AutoRetainer deaktivieren und Auswahl prüfen.");
        if (s.EnabledSubs is not {Count: >0 and <=4} || s.OfflineSubmarineData==null || s.AdditionalSubmarineData==null)
            throw new InvalidOperationException("U-Boot-Auswahl und Daten in AutoRetainer prüfen.");
        var batch=new VesselBatch();
        foreach (var name in s.EnabledSubs)
        {
            var rows=s.OfflineSubmarineData.Where(x=>x.Name==name).ToArray();
            if (string.IsNullOrWhiteSpace(name) || rows.Length!=1 || rows[0].ReturnTime==0)
                throw new InvalidOperationException("Unklares oder nicht entsandtes Boot in AutoRetainer. Auswahl prüfen.");
            if (s.AdditionalSubmarineData.GetValueOrDefault(name)?.VesselBehavior is not (>=1 and <=4))
                throw new InvalidOperationException($"{name} • in AutoRetainer eine Entsendung statt nur Abholung wählen.");
            var timer=rows[0].ReturnTime;
            var boats=group.Boats.Where(b=>group.Labels?.GetValueOrDefault(b.Id)==name).ToArray();
            if (boats.Length!=1 || boats[0].Return!=timer || Voyages.Collected(group,boats[0]))
                throw new InvalidOperationException($"{name} • Name, Timer oder Abholung widersprechen dem Teamstand.");
            if (timer<=utc) batch.due.Add(name,timer);
        }
        if (batch.Count==0) throw new InvalidOperationException("Kein aktiviertes U-Boot ist fällig.");
        return batch;
    }

    internal string[] Pending(VesselSnapshot s,long utc) =>
        due.Where(pair=>s.OfflineSubmarineData?.Count(v=>v.Name==pair.Key)!=1 ||
            !s.OfflineSubmarineData.Any(v=>v.Name==pair.Key && v.ReturnTime>utc && v.ReturnTime>pair.Value))
            .Select(pair=>pair.Key).ToArray();
}

internal sealed class CleanupPlan
{
    public Guid GUID {get;set;}
    public List<uint>? IMDiscardList {get;set;}
    public bool AdditionModeDiscardList {get;set;}=true;
    internal bool Safe(CleanupPlan defaults)=>IMDiscardList is {Count:0} &&
        (!AdditionModeDiscardList || defaults.IMDiscardList is {Count:0});
}
