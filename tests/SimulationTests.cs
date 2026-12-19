using SubmarineTrackerSync;

internal static class SimulationTests
{
    internal static void Run()
    {
        static void Check(bool ok,string name)
        {
            if(!ok) throw new Exception("Dry run: "+name);
        }
        int cases=0;
        for(int count=1;count<=4;count++)
        for(int due=0;due<=count;due++)
        foreach(bool storage in new[]{false,true})
        foreach(bool onlyNew in new[]{false,true})
        foreach(int delay in new[]{30,100,400})
        {
            var names=Enumerable.Range(1,count).ToDictionary(i=>(uint)i,i=>"Boat "+i);
            var fleet=new Group(3,names.Keys.Select(id=>new Boat(id,20,id<=due?500u:90000u+id)).ToArray(),names);
            var snapshot=new VesselSnapshot
            {
                EnabledAirships=new(), EnabledSubs=new(names.Values),
                AdditionalSubmarineData=names.Values.ToDictionary(n=>n,n=>new VesselPlan{VesselBehavior=1}),
                OfflineSubmarineData=fleet.Boats.Select(b=>new VesselTimer{Name=names[b.Id],ReturnTime=b.Return}).ToList()
            };
            var rules=new DepositRules{Enabled=storage,OnlyNew=onlyNew,UseRows=true,FirstBox=2,SecondBox=5};
            rules.Tabs[22501]=-1;
            rules.Keep[22500]=5;
            var model=new Simulation();
            model.Run(fleet,snapshot,rules,1000,2,300,true,delay);
            Check(model.Issues.Count==0,string.Join(", ",model.Issues));
            Check(model.Boats==count && model.Actions>=16 && model.Time>=model.Actions*delay,"all vessels");
            Check(model.Moves.Count==6 && model.Moves.All(m=>m.Source.Id!=22500 && m.Source.Id!=22501 &&
                m.Page==(m.Source.Id>=22504?5:2)),"rules");
            Check(rules.Enabled==storage && rules.OnlyNew==onlyNew && rules.Keep[22500]==5 &&
                snapshot.OfflineSubmarineData.Select(x=>x.ReturnTime).SequenceEqual(fleet.Boats.Select(x=>x.Return)) &&
                Voyages.Ready(fleet,1000)==due,"source changed");
            if(due==0)
            {
                bool blocked=false;
                try { VesselBatch.Prepare(snapshot,fleet,1000); } catch(InvalidOperationException) { blocked=true; }
                Check(blocked && OverlayOrder.FromClick(true,100,20,0,true,true,false,false,false,false)==null,"live gate");
            }
            Check(OverlayOrder.FromClick(true,100,20,0,true,true,true,false,false,true)==null,"simulation cannot start live");
            cases++;
        }
        var team=new Group(3,[new Boat(1,1,65000)]);
        var bad=new Simulation();
        bad.Run(team,null,new(){UseRows=true,FirstBox=0},1000,2,2,true,400);
        Check(bad.Issues.Count==2 && bad.Moves.Count==0,"layout and limit");
        var fallback=new Simulation();
        fallback.Run(team,null,null,1000,2,300,false,100);
        Check(fallback.Moves.Count==8 && fallback.Issues.Count==0 && fallback.Boats==0,"standalone fixture");
        var conflict=new Simulation();
        conflict.Run(team,new VesselSnapshot(),null,1000,2,300,true,100);
        Check(conflict.Issues.Count>0 && conflict.Moves.Count==8,"continue after failed checks");
        Console.WriteLine($"Simulation OK: {cases} combinations including all sailing, unchanged timers, no live start and independent fallback checks");
    }
}
