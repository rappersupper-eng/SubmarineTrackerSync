using SubmarineTrackerSync;

internal static class VesselTests
{
    internal static void Run()
    {
        var fleet=new Group(1,[new(1,1,80),new(2,1,90),new(3,1,200)],new(){[1]="A",[2]="B",[3]="C"});
        VesselSnapshot Sample()=>new()
        {
            EnabledAirships=[], EnabledSubs=["A","B","C"],
            OfflineSubmarineData=[new(){Name="A",ReturnTime=80},new(){Name="B",ReturnTime=90},new(){Name="C",ReturnTime=200}],
            AdditionalSubmarineData=new(){["A"]=new(){VesselBehavior=1},["B"]=new(){VesselBehavior=4},["C"]=new(){VesselBehavior=2}}
        };
        void Reject(Action<VesselSnapshot> change,Group? group=null)
        {
            var s=Sample();
            change(s);
            try { VesselBatch.Prepare(s,group??fleet,100); }
            catch (InvalidOperationException) { return; }
            throw new Exception("Unsafe handoff allowed");
        }
        Reject(s=>s.EnabledAirships=["Air"]);
        Reject(s=>s.EnabledAirships=null);
        Reject(s=>s.EnabledSubs=["C"]);
        Reject(s=>s.EnabledSubs=[]);
        Reject(s=>s.EnabledSubs=["missing"]);
        Reject(s=>s.OfflineSubmarineData![0].ReturnTime=0);
        Reject(s=>s.OfflineSubmarineData![0].ReturnTime=82);
        Reject(s=>s.OfflineSubmarineData!.Add(new(){Name="A",ReturnTime=80}));
        Reject(s=>s.AdditionalSubmarineData!["B"].VesselBehavior=0);
        Reject(s=>s.AdditionalSubmarineData!["B"].VesselBehavior=5);
        Reject(s=>s.AdditionalSubmarineData!.Remove("A"));
        Reject(_=>{},fleet with {Pickups=new(){[1]=new(90,"a","b")}});
        Reject(_=>{},fleet with {Labels=null});
        var input=Sample();
        var batch=VesselBatch.Prepare(input,fleet,100);
        if(batch.Count!=2 || batch.Pending(input,101).Length!=2) throw new Exception("Selection");
        var rows=input.OfflineSubmarineData!;
        rows[0].ReturnTime=0;
        rows[1].ReturnTime=400;
        if (!batch.Pending(input,102).SequenceEqual(new[]{"A"})) throw new Exception("Pickup alone");
        rows[0].ReturnTime=103;
        if(batch.Pending(input,103).Length!=1) throw new Exception("Expired timer");
        rows[0].ReturnTime=300;
        if(batch.Pending(input,105).Length!=0) throw new Exception("New voyages");
        rows.RemoveAt(0);
        if(batch.Pending(input,106).Length!=1) throw new Exception("Missing timer");
        var clean=new CleanupPlan{IMDiscardList=[]};
        var discard=new CleanupPlan{IMDiscardList=[1]};
        if(!clean.Safe(clean) || clean.Safe(discard) || discard.Safe(clean) || new CleanupPlan().Safe(clean))
            throw new Exception("Discard plan");
        Console.WriteLine("Voyage checks passed");
    }
}
