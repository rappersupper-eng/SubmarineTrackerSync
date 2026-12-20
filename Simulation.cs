using System.Numerics;

namespace SubmarineTrackerSync;

// No game, network, configuration store or live automation references.
// The model advances a virtual clock and mutates only its own fixtures.
internal sealed class Simulation
{
    internal readonly List<string> Steps=new();
    internal readonly List<string> Issues=new();
    internal readonly List<DepositMove> Moves=new();
    internal int Boats {get;private set;}
    internal int Actions=>actions.Count;
    internal long Time {get;private set;}
    private readonly AutomationSafety gate=new();
    private readonly List<AutomationAction> actions=new();
    private bool used;

    private void Step(string name,Action check)
    {
        try { check(); Steps.Add(name); }
        catch(InvalidOperationException ex) { Issues.Add(name+" • "+ex.Message); }
        catch(Exception) { Issues.Add(name+" • Testdaten nicht auswertbar"); }
    }
    private static void Require(bool valid,string message)
    {
        if(!valid) throw new InvalidOperationException(message);
    }
    private void Act(AutomationAction action)
    {
        Time+=gate.Delay(Time);
        Require(gate.Reserve(Time,action,true)==SafetyDecision.Allow,"Aktionsfreigabe fehlt");
        actions.Add(action);
    }

    internal void Run(Group group,VesselSnapshot? observed,DepositRules? configured,long utc,
        int seconds,int limit,bool gentle,int ms,int gentleIntervalMs=0)
    {
        if(used) throw new InvalidOperationException("Neuen Testlauf anlegen.");
        used=true;
        // Continue testing after a low configured limit, but flag that it would stop a real run.
        gate.Begin(0,seconds,AutomationSafety.MaxActions,gentle,ms,gentleIntervalMs);
        Step("Lokaler Doppelstartschutz",()=>{
            var local=new LocalRound();
            Require(local.Begin(1) && !local.Begin(2) && local.Matches(1),"Doppelstart prüfen");
            local.End();
            Require(local.Begin(1),"Neustart prüfen");
        });
        Step("Charakterwechsel, Gildenhaus und Werkstatt",Travel);
        Step("Weg zum Pult und Stillstanderkennung",()=>{
            Act(AutomationAction.Wegsuche);
            Act(AutomationAction.Bewegung);
            var walk=new WalkProgress();
            Require(!walk.Stalled(0,Vector3.Zero) && !walk.Stalled(5000,Vector3.One) &&
                walk.Stalled(13000,Vector3.One),"Stillstand nicht erkannt");
            Act(AutomationAction.Zielwahl);
            Act(AutomationAction.Werkstattpult);
        });
        Step("Flottendaten und Rückkehrzeiten",()=>{
            Require(group.Boats.Length is >=1 and <=4,"Flottengröße prüfen");
            if(observed!=null)
            {
                long future=Math.Max(utc,(long)group.Boats.Max(b=>b.Return));
                var check=VesselBatch.Prepare(observed,group,future);
                Boats=check.Count;
                Require(check.Pending(observed,future).Length==Boats,"Timer nicht eindeutig");
            }
        });
        int count=Boats>0?Boats:Math.Clamp(group.Boats.Length,1,4);
        var names=Enumerable.Range(1,count).Select(i=>"Test "+i).ToArray();
        var data=new VesselSnapshot { EnabledAirships=new(),EnabledSubs=new(names),
            OfflineSubmarineData=names.Select(n=>new VesselTimer{Name=n,ReturnTime=500}).ToList(),
            AdditionalSubmarineData=names.ToDictionary(n=>n,n=>new VesselPlan{VesselBehavior=1}) };
        var model=new Group(0,names.Select((n,i)=>new Boat((uint)i+1,1,500)).ToArray(),
            names.Select((n,i)=>(n,i)).ToDictionary(x=>(uint)x.i+1,x=>x.n));
        VesselBatch? batch=null;
        Step($"Rückkehr und Abholung von {count} Modellbooten",()=>{
            Require(Voyages.Ready(model,499)==0 && Voyages.Ready(model,500)==count,"Rückkehrzeit ungültig");
            batch=VesselBatch.Prepare(data,model,500);
            Require(batch.Pending(data,500).Length==count,"Alte Timer wurden akzeptiert");
            model=model with {Pickups=model.Boats.ToDictionary(b=>b.Id,b=>new Pickup(501,"Test","Test"))};
            Require(Voyages.Ready(model,501)==0 && model.Boats.All(b=>Voyages.Collected(model,b)),
                "Doppelte Abholung möglich");
        });
        Step("Reparatur eines defekten Bauteils",()=>{
            long?[] parts=[30000,0,18000,21000];
            int kits=1;
            Require(Durability.Lowest(parts)==0,"Defekt nicht erkannt");
            for(int i=0;i<parts.Length;i++)
                if(parts[i]==0 && kits>0) { parts[i]=30000; kits--; }
            Require(kits==0 && parts[1]==30000 && Durability.Lowest(parts)==18000,"Reparaturmodell prüfen");
        });
        Step("Erneute Entsendung und neue Timer",()=>{
            foreach(var timer in data.OfflineSubmarineData) timer.ReturnTime=90000;
            var sent=model.Boats.Select(b=>b with {Return=90000}).ToArray();
            model=model with {Boats=TimerMerge.Highest(model.Boats,sent)};
            Require(batch!=null && batch.Pending(data,501).Length==0 && Voyages.Ready(model,501)==0 &&
                Voyages.Ready(model,90000)==count,"Neue Timer nicht bestätigt");
        });
        Step("Gildentruhe und Einlagerungsregeln",()=>Storage(configured??new DepositRules()));
        Step("Notstopp und Schutz vor Doppelstart",()=>{
            Require(!gate.Begin(Time,seconds,limit),"Paralleler Start möglich");
            gate.Lock("Test");
            Require(gate.Reserve(Time+60000,AutomationAction.Wechsel,true)==SafetyDecision.Block,"Notstopp nicht wirksam");
        });
        if(Actions>limit) Issues.Add($"Benötigt {Actions} Testaktionen bei einem Limit von {limit}.");
    }

    private void Travel()
    {
        var route=new WorkshopTrip(1,new TravelCharacter{CID=2,FCID=1},3,0);
        var target=new TravelState(2,1,129,false,false,false,true,true,true,false);
        Require(route.Tick(0,target with {Character=3,Company=4})==TravelStep.Switch,"Wechsel fehlt");
        Act(AutomationAction.Wechsel);
        route.Tick(1000,target with {Character=0,Company=0,Loading=true});
        Require(route.Tick(2000,target)==TravelStep.Refresh,"Anmeldung nicht bestätigt");
        Require(route.Tick(3000,target)==TravelStep.Travel,"Reise fehlt");
        Act(AutomationAction.Werkstattreise);
        route.Tick(4000,target with {Zone=339,Busy=true});
        route.Tick(5000,target with {Zone=282,Busy=true});
        route.Tick(6000,target with {Zone=423});
        Require(route.Phase==TravelPhase.Done,"Werkstatt nicht erreicht");
    }

    private void Storage(DepositRules original)
    {
        // Enabling storage on this copy is deliberate: test every step even in travel-only mode.
        var rules=new DepositRules {Enabled=true,OnlyNew=original.OnlyNew,Keep=new(original.Keep),
            Tabs=new(original.Tabs),UseRows=original.UseRows,FirstBox=original.FirstBox,SecondBox=original.SecondBox,
            RowOrder=original.RowOrder.ToArray(),Boundaries=original.Boundaries.ToArray(),LastRow=original.LastRow,Overflow=original.Overflow};
        Require(rules.ValidLayout() && Catalog.Prices.Keys.All(id=>rules.Tab(id) is >=-1 and <=5),"Fächer und Reihen prüfen");
        Act(AutomationAction.Wegsuche);
        Act(AutomationAction.Bewegung);
        Act(AutomationAction.Zielwahl);
        Act(AutomationAction.Gildentruhe);
        var pages=new SortedDictionary<int,Cell[]>();
        for(int p=1;p<=5;p++) pages[p]=new Cell[50];
        var limits=Catalog.Prices.Keys.ToDictionary(id=>id,_=>99);
        var bags=new Cell[140];
        int i=0;
        foreach(uint id in Catalog.Prices.Keys.Order()) bags[i++]=new(id,5);
        var loot=new LootGuard([]);
        Require(loot.Capture(bags,rules),"Inventar nicht auswertbar");
        Require(DepositPlan.Next(bags,new(),rules,limits,loot)==null,"Unzugängliche Truhe");
        var guard=new BagGuard();
        int expected=bags.Where(c=>DepositPlan.Wanted(c,rules) && loot.Available(c)>=c.Count).Sum(c=>c.Count);
        int page=1;
        while(DepositPlan.Next(bags,pages,rules,limits,loot) is {} move)
        {
            if(rules.UseRows)
            {
                var range=rules.Range(move.Source.Id);
                Require(move.Slot>=range.Start && move.Slot<range.End && !rules.Reserved(move.Slot/5),"Zeile nicht freigegeben");
            }
            Require(Moves.Count<16 && guard.Matches(bags) && rules.Allows(move.Source.Id,move.Page),"Ungültige Verschiebung");
            if(page!=move.Page) { Act(AutomationAction.Fachwechsel); page=move.Page; }
            Act(AutomationAction.Einlagerung);
            var receipt=new DepositReceipt(move);
            var source=move.Source.Count==move.Quantity?default:move.Source with { Count=move.Source.Count-move.Quantity };
            var target=move.Source with { Count=move.Target.Count+move.Quantity };
            Require(receipt.Observe(Time+500,source,target)==ReceiptState.Waiting &&
                receipt.Observe(Time+1000,source,target)==ReceiptState.Stable && loot.Confirm(move),"Bestätigung nicht stabil");
            bags[move.BagIndex]=source;
            pages[move.Page][move.Slot]=target;
            guard.Confirm(move.BagIndex,source);
            Moves.Add(move);
            Time+=1000;
            gate.TransferConfirmed(Time);
        }
        int total=pages.Values.Sum(slots=>slots.Sum(c=>c.Count));
        Require(total==expected && total+bags.Sum(c=>c.Count)==i*5 && guard.Matches(bags),"Bestandsabgleich fehlgeschlagen");
        Act(AutomationAction.TruheSchließen);
        Steps.Add($"{total} von {i*5} Teststücken verschoben • {i*5-total} bleiben im Testinventar");
    }
}
