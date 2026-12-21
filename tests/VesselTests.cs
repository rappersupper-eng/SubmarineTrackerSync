using SubmarineTrackerSync;

internal static class VesselTests
{
    internal static void Run()
    {
        var handoff=new PanelHandoff(0);
        if(handoff.Tick(14999,false,false,false)!=HandoffPhase.Opening ||
           handoff.Tick(15000,false,false,false)!=HandoffPhase.NoPanel) throw new Exception("No panel");
        handoff=new(0);
        if(handoff.Tick(100,false,true,false)!=HandoffPhase.Menu ||
           handoff.Tick(30100,false,false,false)!=HandoffPhase.NoWorker) throw new Exception("Menu alone");
        handoff=new(0);
        if(handoff.Tick(100,true,false,false)!=HandoffPhase.Working ||
           handoff.Tick(200,false,false,false)!=HandoffPhase.Settling ||
           handoff.Tick(5100,true,false,false)!=HandoffPhase.Working ||
           handoff.Tick(6000,false,true,false)!=HandoffPhase.Working ||
           handoff.Tick(7000,false,false,true)!=HandoffPhase.Working ||
           handoff.Tick(8000,false,false,false)!=HandoffPhase.Settling ||
           handoff.Tick(12999,false,false,false)!=HandoffPhase.Settling ||
           handoff.Tick(13000,false,false,false)!=HandoffPhase.Finished) throw new Exception("AutoRetainer idle guard");
        foreach(var unavailable in new[]{"Lifestream.IsBusy","AutoRetainer.PluginState.GetMultiModeStatus","AutoRetainer.PluginState.IsBusy"})
        {
            var h=new PanelHandoff(0);
            bool? Down(string channel)=>channel==unavailable ? null : false;
            if(h.Probe(100,c=>c=="AutoRetainer.PluginState.IsBusy")!=HandoffProbe.Busy ||
               h.Tick(100,true,false,false)!=HandoffPhase.Working ||
               h.Tick(1000,false,false,false)!=HandoffPhase.Settling ||
               h.Probe(5999,Down)!=HandoffProbe.Waiting || h.MissingChannel!=unavailable ||
               h.Probe(8000,_=>false)!=HandoffProbe.Idle || h.MissingChannel!=null ||
               h.Tick(8000,false,false,false)!=HandoffPhase.Settling ||
               h.Tick(12999,false,false,false)!=HandoffPhase.Settling ||
               h.Tick(13000,false,false,false)!=HandoffPhase.Finished)
                throw new Exception("IPC recovery must restart idle guard: "+unavailable);
            h=new(0);
            if(h.Probe(200,Down)!=HandoffProbe.Waiting || h.ActiveSeen ||
               h.Probe(10199,Down)!=HandoffProbe.Waiting ||
               h.Probe(10200,_=>false)!=HandoffProbe.Timeout || h.ActiveSeen)
                throw new Exception("IPC timeout: "+unavailable);
        }
        handoff=new(0);
        if(handoff.Probe(50,_=>null)!=HandoffProbe.Waiting ||
           handoff.Probe(100,_=>false)!=HandoffProbe.Idle ||
           handoff.Tick(15000,false,false,false)!=HandoffPhase.NoPanel)
            throw new Exception("IPC recovery is not proof of takeover");
        foreach(var blocker in new[]{"Lifestream.IsBusy","AutoRetainer.PluginState.GetMultiModeStatus"})
        {
            var h=new PanelHandoff(0);
            if(h.Probe(0,_=>null)!=HandoffProbe.Waiting ||
               h.Probe(500,c=>c==blocker)!=HandoffProbe.Blocked)
                throw new Exception("IPC recovery must respect "+blocker);
        }
        Console.WriteLine("Panel IPC recovery, timeout and interlocks OK");
        var gate=new AutomationSafety();
        if(!gate.Begin(0,2,5,true,100) ||
           gate.Reserve(100,AutomationAction.Zielwahl,true)!=SafetyDecision.Allow ||
           gate.Reserve(449,AutomationAction.Eingang,true)!=SafetyDecision.Wait ||
           gate.Reserve(450,AutomationAction.Eingang,true)!=SafetyDecision.Allow ||
           gate.Reserve(2549,AutomationAction.HausBetreten,true)!=SafetyDecision.Wait ||
           gate.Reserve(2550,AutomationAction.HausBetreten,true)!=SafetyDecision.Allow || gate.Count!=3)
            throw new Exception("Door timing");
        Console.WriteLine("Direct handoff and door timing OK");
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
        void CheckReason(Action<VesselSnapshot> change,string reason)
        {
            var s=Sample();
            change(s);
            try { VesselBatch.Prepare(s,fleet,100); }
            catch(InvalidOperationException ex) when(ex.Message.Contains(reason)) { return; }
            throw new Exception("Missing diagnosis: "+reason);
        }
        CheckReason(s=>s.EnabledSubs=[" "],"Leerer Bootsname");
        CheckReason(s=>s.OfflineSubmarineData!.RemoveAt(0),"A • AutoRetainer hat keinen Bootseintrag");
        CheckReason(s=>s.OfflineSubmarineData![1].ReturnTime=0,"B • AutoRetainer meldet keine Rückkehrzeit");
        CheckReason(s=>s.OfflineSubmarineData!.Add(new(){Name=" a ",ReturnTime=80}),"A • AutoRetainer meldet 2 Einträge");
        var spaced=Sample();
        spaced.OfflineSubmarineData![0].Name=" a ";
        var spacedBatch=VesselBatch.Prepare(spaced,fleet,100);
        spaced.OfflineSubmarineData[0].ReturnTime=350;
        if(spacedBatch.Count!=2 || !spacedBatch.Pending(spaced,100).SequenceEqual(new[]{"B"}))
            throw new Exception("Timer matching across handoff");
        spaced.OfflineSubmarineData.Add(new(){Name="A",ReturnTime=350});
        if(spacedBatch.Pending(spaced,100).Length!=2) throw new Exception("Ambiguous resend");
        var local=fleet with {Labels=new(){[1]="TestVessel",[2]="B",[3]="C"}};
        VesselSnapshot TestVessel(uint timer=80)
        {
            var v=Sample();
            v.EnabledSubs=["TestVessel","B","C"];
            v.OfflineSubmarineData![0].Name="TestVessel";
            v.OfflineSubmarineData[0].ReturnTime=timer;
            v.AdditionalSubmarineData!["TestVessel"]=new(){VesselBehavior=1};
            return v;
        }
        if(VesselBatch.Prepare(TestVessel(),fleet,100,local).Count!=2 ||
           VesselBatch.Prepare(TestVessel(70),fleet,100,null,local).Count!=2 ||
           VesselBatch.Prepare(TestVessel(),local with {Labels=new(){[1]=" TESTVESSEL ",[2]="B",[3]="C"}},100).Count!=2)
            throw new Exception("Registration reconciliation");
        void Conflict(Group team,Group? stored,Group? active,uint time,string reason)
        {
            try { VesselBatch.Prepare(TestVessel(time),team,100,stored,active); }
            catch(VesselConflict ex) when(ex.Message.Contains(reason)) { return; }
            throw new Exception("Expected conflict: "+reason);
        }
        Conflict(fleet,null,null,80,"Kein passender Bootsname");
        Conflict(fleet,local,null,82,"Rückkehrzeiten");
        Conflict(local,local,local,81,"Rückkehrzeiten");
        Conflict(local,local,local with {Boats=[new(1,1,250)]},80,"Rückkehrzeiten");
        Conflict(local,local with {Labels=new(){[2]="TestVessel"}},null,80,"Registrierungs-ID");
        Conflict(local with {Pickups=new(){[1]=new(80,"a","b")}},local,local,80,"Abholung");
        Conflict(local with {Labels=new(){[1]="TestVessel",[2]="TestVessel"}},local,null,80,"mehrfach");
        Console.WriteLine("Reconcile OK: aliases, registrations, expired cache, mismatched times, duplicate labels, prior pickup");
        CheckSailing();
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
        Measure();
        Console.WriteLine("Voyage checks passed");
    }

    private static void CheckSailing()
    {
        static uint Stamp(int day,int hour,int min,int sec)=>
            (uint)new DateTimeOffset(2026,12,day,hour,min,sec,TimeSpan.FromHours(1)).ToUnixTimeSeconds();
        var old=Stamp(12,21,50,0);
        var now=Stamp(19,15,55,0);
        var future=Stamp(20,1,55,0);
        var team=new Group(3,[new(1,1,future),new(2,1,now-30)],new(){[1]="TestSub",[2]="B"});
        var local=team with {Boats=[new(1,1,old),team.Boats[1]]};
        var s=new VesselSnapshot
        {
            EnabledAirships=[], EnabledSubs=["TestSub","B"],
            OfflineSubmarineData=[new(){Name="TestSub",ReturnTime=old},new(){Name="B",ReturnTime=now-30}],
            AdditionalSubmarineData=new(){["TestSub"]=new(){VesselBehavior=1},["B"]=new(){VesselBehavior=1}}
        };
        void Block(Group g,Group? stored,Group? live=null,bool refresh=true)
        {
            try { VesselBatch.Prepare(s,g,now,stored,live,refresh); }
            catch(InvalidOperationException) { return; }
            throw new Exception("Unverified future voyage permitted");
        }
        Block(team,local,null,false);
        Block(team,null);
        Block(team,local,local);
        Block(team,local with {Labels=new(){[2]="TestSub"}});
        Block(team,local with {Boats=[new(1,1,old+1),local.Boats[1]]});
        Block(team with {Pickups=new(){[2]=new(now,"a","b")}},local);
        var mixed=team with {Boats=[team.Boats[0],new(2,1,now-4500)]};
        var stale=local with {Boats=[local.Boats[0],new(2,1,old-3600)]};
        var second=s.OfflineSubmarineData[1];
        second.ReturnTime=old-3600;
        Block(mixed,stale,null,false);
        Block(mixed,stale,stale);
        Block(mixed,stale with {Pickups=new(){[2]=new(now,"a","b")}});
        Block(mixed with {Pickups=new(){[2]=new(now,"a","b")}},stale);
        Block(mixed,stale with {Boats=[local.Boats[0],new(2,1,old)]});
        var pending=VesselBatch.Prepare(s,mixed,now,stale,null,true);
        var viaPanel=VesselBatch.Prepare(s,mixed,now,stale,null,true);
        if(!pending.NeedsEvidence || pending.Count!=1 || pending.Sailing.Count!=1 || pending.Unverified!="B")
            throw new Exception("Mixed expired cache");
        second.ReturnTime=now+500;
        pending.ObservePanel(s,null);
        if(!pending.NeedsEvidence || pending.Pending(s,now).Length!=1) throw new Exception("Future jump alone accepted");
        second.ReturnTime=now-4500;
        pending.ObservePanel(s,stale);
        if(!pending.NeedsEvidence) throw new Exception("Contradictory workshop ignored");
        pending.ObservePanel(s,null);
        viaPanel.ObservePanel(s,mixed);
        if(pending.NeedsEvidence || viaPanel.NeedsEvidence || pending.Pending(s,now).Length!=1)
            throw new Exception("Due refresh counted as resend");
        second.ReturnTime=0;
        if(pending.Pending(s,now).Length!=1) throw new Exception("Pickup alone accepted");
        second.ReturnTime=now+500;
        if(pending.Pending(s,now).Length!=0) throw new Exception("Resend not detected");
        second.ReturnTime=now-30;
        Console.WriteLine("Due OK: mixed fleet, stale pair, refresh, panel evidence, no false resend or pickup");
        var result=VesselBatch.Prepare(s,team,now,local,null,true);
        if(result.Count!=1 || result.Sailing.Count!=1 || !result.Pending(s,now).SequenceEqual(new[]{"B"}) ||
           VesselBatch.Prepare(s,team,now,local,team).Count!=1) throw new Exception("Wrong due selection");
        s.OfflineSubmarineData[0].ReturnTime=future;
        if(result.Pending(s,now).Length!=1) throw new Exception("Cache refresh counted as resend");
        s.OfflineSubmarineData[1].ReturnTime=now+500;
        if(result.Pending(s,now).Length!=0) throw new Exception("Actual resend missing");
        s.EnabledSubs=["TestSub"];
        s.OfflineSubmarineData[0].ReturnTime=old;
        Block(team,local);
        Console.WriteLine("Sailing OK: TestSub, refreshed team, one due, future excluded, zero due, identity and pickup guards");
    }

    private static void Measure()
    {
        var due=new Dictionary<string,uint>{{"A",80},{"B",85},{"C",90},{"D",95}};
        var fleet=new Group(1,[new(1,1,80),new(2,1,85),new(3,1,90),new(4,1,95)],
            new(){[1]="A",[2]="B",[3]="C",[4]="D"});
        var rows=due.Select(p=>new VesselTimer{Name=p.Key,ReturnTime=p.Value}).ToList();
        var input=new VesselSnapshot
        {
            EnabledAirships=[], EnabledSubs=[..due.Keys], OfflineSubmarineData=rows,
            AdditionalSubmarineData=due.ToDictionary(p=>p.Key,p=>new VesselPlan{VesselBehavior=1})
        };
        var batch=VesselBatch.Prepare(input,fleet,100);
        string[] Reference()=>due.Where(pair=>input.OfflineSubmarineData?.Count(v=>v.Name==pair.Key)!=1 ||
            !input.OfflineSubmarineData.Any(v=>v.Name==pair.Key && v.ReturnTime>100 && v.ReturnTime>pair.Value))
            .Select(pair=>pair.Key).ToArray();
        void Compare()
        {
            if(!batch.Pending(input,100).Order().SequenceEqual(Reference().Order()))
                throw new Exception("Inconsistent pending voyages");
        }
        // Every combination of unchanged, collected, redeployed and expired timers.
        for(int code=0; code<256; code++)
        {
            for(int i=0;i<4;i++) rows[i].ReturnTime=((code>>(2*i))&3) switch
                {0=>due[rows[i].Name],1=>0u,2=>500u,_=>100u};
            Compare();
        }
        input.OfflineSubmarineData=null;
        Compare();
        input.OfflineSubmarineData=rows;
        rows.Reverse();
        rows[0].ReturnTime=rows[1].ReturnTime=500;
        rows.Add(rows[0]);
        Compare();
        rows.RemoveAt(4);
        Compare();
        void Sample(string label,Func<string[]> read)
        {
            const int count=20000;
            for(int i=0;i<2000;i++) read();
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            long before=GC.GetAllocatedBytesForCurrentThread();
            int sum=0;
            for(int i=0;i<count;i++) sum+=read().Length;
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            double ns=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalNanoseconds/count;
            if(sum!=count*2) throw new Exception("Partial deployment benchmark");
            Console.WriteLine($"Voyage sample {label}: {ns:F1} ns, {bytes/(double)count:F1} B per check");
        }
        // Change which two boats are pending without changing the count.
        string[] Swap(bool original)
        {
            (rows[0].ReturnTime,rows[2].ReturnTime)=(rows[2].ReturnTime,rows[0].ReturnTime);
            var pending=original ? Reference() : batch.Pending(input,100);
            if (pending.Contains(rows[0].Name)!=(rows[0].ReturnTime<=100))
                throw new Exception("Stale pending list");
            return pending;
        }
        for(int i=1;i<=3;i++)
        {
            Sample($"original {i}",Reference);
            Sample($"current {i}",()=>batch.Pending(input,100));
            Sample($"changing original {i}",()=>Swap(true));
            Sample($"changing current {i}",()=>Swap(false));
        }
    }
}
