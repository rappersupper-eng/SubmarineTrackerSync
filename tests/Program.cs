using SubmarineTrackerSync;
{
    Check(CompanyActionClock.Normalize("  Kampfroutine-Bonus\u00a0Ⅱ ")=="Kampfroutine-Bonus II","command label spacing");
    Check(CompanyActionClock.Normalize("Name\u200B   III")=="Name III","command label zero width");
    string[] effects=["Längere Nahrungseffekte","Kampfroutine-Bonus"];
    (uint,string)[] rows=[(31,"Kampfroutine-Bonus II"),(43,"Längere Nahrungseffekte II")];
    var catalog=new Dictionary<string,uint>{{"Kampfroutine-Bonus II",31},{"Längere Nahrungseffekte II",43},{"Kampfroutine-Bonus III",61}};
    var firstActive=CompanyActionClock.ActiveLabel(["Kampfroutine-Bonus II","2st"],catalog);
    var nextActive=CompanyActionClock.ActiveLabel(["2 St.","Längere Nahrungseffekte Ⅱ"],catalog);
    Check(firstActive==rows[0].Item2 && nextActive==rows[1].Item2,"active list rows with time");
    Check(CompanyActionClock.ActiveLabel(["Kampfroutine-Bonus III","2"],catalog)==null &&
          CompanyActionClock.ActiveLabel(["Kampfroutine-Bonus II","Kampfroutine-Bonus III","2st"],catalog)==null,
          "reject stock and ambiguous rank");
    var login=CompanyActionClock.Background(1000,effects,[7652,7655],rows,null,[])!;
    Check(login[0].Id==31 && login[1].End==8655,"closed login via action symbols");
    var resumed=CompanyActionClock.Background(1003,effects,[7652,7649],[],login,[])!;
    Check(resumed[0].Id==43 && resumed[1].Id==31 && CompanyActionClock.Matches(login,resumed,1),"reordered slots at relog");
    var renewed=CompanyActionClock.Background(1005,effects,[86399,7650],[],login,[(31u,rows[0].Item2,1L)])!;
    Check(renewed[0].End==87404 && renewed[1].End==8655 && !CompanyActionClock.Matches(login,renewed,5),"renew same action");
    var rankUp=CompanyActionClock.Background(1005,effects,[86399,7650],[],login,[(61u,"Kampfroutine-Bonus III",1L)])!;
    Check(rankUp[0].Id==61 && rankUp[1].Id==43,"activation rank wins over old rank");
    var swap=CompanyActionClock.Background(1006,["Neu",effects[0]],[7649,86398],[],login,[(7u,"Neu II",2L)])!;
    Check(swap[0].Id==43 && swap[1].Id==7,"changed effect with retained slot");
    Check(CompanyActionClock.Background(1006,[effects[0]],[0,7649],[],login,[])![0].Id==43,"one slot remains");
    Check(CompanyActionClock.Background(1000,effects,[0,0],rows,login,[])==null &&
          CompanyActionClock.Background(1000,[],[0,0],[],null,[])==null &&
          CompanyActionClock.Background(1005,effects,[86399,7650],[],login,[])==null &&
          CompanyActionClock.Background(1005,effects,[86401,7650],rows,login,[])==null &&
          CompanyActionClock.Background(1005,effects,[7650,7650],[],null,[])==null,
          "unknown rank, no clock, invalid clock and loading must not overwrite data");
    Check(!CompanyActionClock.Matches(login,CompanyActionClock.Background(1003,effects,[7652,7655],rows,null,[])!,1),"frozen background clock");
    var schedule=new BuffSchedule();
    Check(schedule.Ready(0,false),"login immediately");
    schedule.Measured(0,true,false);
    Check(!schedule.Ready(1999,false) && schedule.Ready(2000,false),"confirm at two seconds");
    schedule.Measured(2000,true,true);
    Check(!schedule.Ready(301999,false) && schedule.Ready(302000,false),"five minute interval");
    schedule.Measured(302000,false,false);
    Check(schedule.Due==602000,"regular failures stay on five minute interval");
    schedule.Trigger("Kommandoänderung");
    Check(schedule.Ready(302001,false),"renewal interrupts interval");
    schedule.Measured(302001,false,false);
    foreach(var offsetMs in new[]{10000,30000,60000})
    {
        long dueMs=302001+offsetMs;
        Check(!schedule.Ready(dueMs-1,false) && schedule.Ready(dueMs,false),"fixed retry offsets");
        schedule.Measured(dueMs,false,false);
    }
    Check(schedule.Due==662001 && !schedule.Ready(362002,false),"bounded loading");
    Check(schedule.Ready(362003,true),"manual window fallback");
    schedule.Measured(362003,true,false);
    schedule.Measured(364003,true,true);
    Check(!schedule.Ready(365003,true),"open window does not repeat");
    schedule.Trigger();
    schedule.Measured(0,false,false);
    schedule.Measured(10000,true,false);
    schedule.Measured(12000,true,false);
    Check(schedule.Due==30000 && !schedule.Confirming,"frozen clock returns to retry plan");
    schedule.Measured(30000,false,false);
    schedule.Measured(60000,true,false);
    Check(schedule.Due==62000 && schedule.Confirming,"last retry gets confirmation");
    schedule.Measured(62000,true,true);
    Check(schedule.Due==362000,"confirmed retry enters normal interval");
    schedule.Trigger();
    schedule.Measured(0,false,false);
    schedule.Measured(33000,false,false);
    Check(schedule.Due==60000,"no catch-up burst after delay");
    schedule.Trigger();
    schedule.Measured(34000,true,false);
    schedule.Trigger("Kommandoänderung");
    Check(!schedule.Confirming && schedule.Ready(34001,false),"activation interrupts confirmation");
    var buffLogTest=new BuffHistory();
    buffLogTest.Record("pause",true);
    buffLogTest.Record("pause",true);
    Check(buffLogTest.Entries.Length==1,"pause deduplicated");
    for(int k=0;k<15;k++) buffLogTest.Record("test "+k);
    Check(buffLogTest.Entries.Length==12 && buffLogTest.Entries[0].EndsWith("test 14"),"bounded recent history");
    Console.WriteLine("Buff schedule OK: login, 10/30/60, confirmation, 5 minutes, renewal, manual window, history");
    Console.WriteLine("Background buffs OK: login, renewal, rank change, slot swap, missing and frozen timers");
    var observed=CompanyActionClock.Read(1000,effects,rows,[7652,7655])!;
    Check(observed[0].End==8652 && observed[1].End==8655,"preserve distinct action timers");
    var pair=CompanyActionClock.Read(1000,effects,rows,[7200,6100])!;
    Check(pair.Length==2 && pair[0].Name=="Kampfroutine-Bonus II" && pair[0].End==8200 &&
        pair[1].Id==43 && pair[1].End==7100,"action rank and slot order independent of player statuses");
    Check(CompanyActionClock.Matches(pair,CompanyActionClock.Read(1003,effects,rows,[7197,6097])!,1),"countdown");
    Check(!CompanyActionClock.Matches(pair,CompanyActionClock.Read(1003,effects,rows,[7200,6100])!,1),"frozen timer");
    Check(CompanyActionClock.Read(1000,effects,rows,[0,7200])==null &&
        CompanyActionClock.Read(1000,effects,rows,[uint.MaxValue,7200])==null &&
        CompanyActionClock.Read(1000,effects,[],[0,0])==null,"missing and invalid slots");
    Check(CompanyActionClock.Read(1000,[],[],[0,0])?.Length==0,"confirmed empty");
    foreach(var suffix in new[]{""," II"," III"})
        Check(CompanyActionClock.Read(1000,["Test"],[(1u,"Test"+suffix)],[30,0])?[0].Name=="Test"+suffix,"rank and genuine final seconds");
}
{
    var ticketText = "STS2:abcdefghij:sb_publishable_0123456789:"+new string('A',64);
    Check(InviteCode.Parse(ticketText)?.Code==ticketText && InviteCode.Parse(" "+InviteCode.Prefix+ticketText+" ")?.Code==ticketText,"STS2 link and code");
    foreach(var badInvite in new[]{ticketText+"!",ticketText.Replace("STS2","STS1"),ticketText.Replace("abcdefghij","evil.example"),
        "https://example.org/#"+ticketText,ticketText[..^1],ticketText.Replace("sb_publishable_","sb_secret_")})
        Check(InviteCode.Parse(badInvite)==null,"invalid invite");
    var copyReply=new InviteResult{Id=Guid.NewGuid(),Ticket=new string('A',64)};
    Check(copyReply.CopyCode(copyReply.Id,"abcdefghij","sb_publishable_0123456789")==ticketText,"copy only plain STS2");
    Check(copyReply.CopyCode(Guid.NewGuid(),"x","x")==null && copyReply.CopyCode(Guid.Empty,"x","x")==null,"bind clipboard to selected invitation");
    copyReply.Ticket=null;
    Check(copyReply.CopyCode(copyReply.Id,"x","x")==null,"missing ticket");
    Console.WriteLine("Invitation format and clipboard selection OK");
}
VesselTests.Run();
DepositTests.Run();
RowTests.Run();
SafetyTests.Run();
PacingTests.Run();
ProtectionTests.Run();
LayoutTests.Run();
StatsTests.Run();
MetricTests.Run();
MenuTests.Run();
SimulationTests.Run();
Boat[] team = [new(1,90,120),new(2,70,200),new(3,60,0)];
Boat[] local = [new(2,80,100),new(1,80,220),new(4,55,80)];
Boat[] expected = [new(1,90,220),new(2,80,200),new(3,60,0),new(4,55,80)];
var merged = TimerMerge.Highest(team,local);
if (!merged.SequenceEqual(expected)) throw new Exception("IDs, level or maximum timer mismatch");
if (!TimerMerge.Highest(merged,local).SequenceEqual(expected)) throw new Exception("Repeated sync changed data");
if (!TimerMerge.Highest(merged,[new(5,1,999),new(1,90,0)]).SequenceEqual(expected))
    throw new Exception("Replaced a team slot or lowered a timer");
if (team[0].Return!=120) throw new Exception("Changed input");

var afterPickup=TimerMerge.Highest(merged,[new(1,95,0),new(2,75,300)]);
if (afterPickup[0]!=new Boat(1,95,220) || afterPickup[1]!=new Boat(2,80,300))
    throw new Exception("Pickup or redispatch did not preserve independent maxima");

var health = new SyncHealth();
void Check(bool ok,string context)
{
    if (!ok) throw new Exception(context);
}
Check(health.State(0,300)==SyncState.Waiting && health.Due(0,300,10),"first sync");
health.Complete(0,true);
Check(!health.Due(299999,300,10) && health.Due(300000,300,10),"poll boundary");
Check(health.State(300000,300)==SyncState.Connected && health.State(300001,300)==SyncState.Delayed,"overdue");
for (int i=0;i<3;i++)
{
    long now=300000+i*10000;
    health.Complete(now,false);
    Check(health.State(now,300)==(i==2?SyncState.Failed:SyncState.Delayed),"failure threshold");
    Check(health.Age(now)==now,"preserve last success");
    Check(!health.Due(now+9999,300,10) && health.Due(now+10000,300,10),"retry boundary");
}
health.Complete(330000,true);
Check(health.State(330000,300)==SyncState.Connected && health.Failures==0 && health.Age(330000)==0,"recovery");
Check(!health.Due(340000,300,10) && health.Due(340000,5,10),"live poll setting");
health.Reset();
health.Complete(400000,false);
Check(health.Age(400000)==null && health.State(400000,5)==SyncState.Delayed,"no prior success");

var changes = new TrackerChanges();
Check(!changes.Take(1000),"no write");
changes.Signal(1000);
changes.Signal(1100);
Check(!changes.Take(1199) && changes.Take(1200) && !changes.Take(1201),"coalesce writes");
changes.Signal(1300);
Check(changes.Take(6000),"retain changes during a running sync");
Check(!team[0].Collected(null) && !team[0].Collected(119) && team[0].Collected(120),"pickup applies to current voyage only");

var directory = Directory.CreateTempSubdirectory();
try
{
    var database = Path.Combine(directory.FullName,"submarine-sqlite.db");
    foreach (var suffix in new[]{"","-wal"})
    {
        var signal = new TrackerChanges();
        using var watch = signal.Watch(database);
        File.WriteAllText(database+suffix,"write");
        Check(SpinWait.SpinUntil(()=>signal.Take(Environment.TickCount64),5000),"database notification "+suffix);
    }
}
finally { directory.Delete(true); }

var access=new TeamAccess {Me="officer",Leader="lead",Officers=new(){{"officer",true}},Catalog=new(){{2,"A"}}};
Check(access.Admin && !access.Boss && !access.CanAssign("officer",2),"officer self assignment");
Check(access.CanAssign("member",2) && !access.CanAssign("member",3),"officer scope");
access.Me="member";
Check(!access.Admin && !access.CanAssign("lead",2),"member privileges");
access.Me="lead";
Check(access.Boss && access.CanAssign("lead",2),"leader assignment");

Check(Durability.Lowest(30000,12000,27000,18000)==12000 && Durability.Display(12000)=="40 %","weakest component");
Check(Durability.Lowest(1,2,null,4)==null && Durability.Lowest(0,30000,1,1)==0 && Durability.Lowest(1,2,3,30001)==null,"missing and invalid");
Check(Durability.Changed(100,30000,100) && Durability.Changed(30000,100,30000) && !Durability.Changed(null,100,30000),"repair and wear");
var stream=new FleetEvents();
Dictionary<ulong,Group> FleetAt(uint end,long stamp,string actor="other")=>new()
{
    [2]=new(1,[new(1,50,end),new(2,30,end)],null,new(){{1,new(stamp,"Alex",actor)}})
};
List<FleetEvent> Observe(long now,uint end,long stamp,string note,string actor="other")=>
    stream.Observe(FleetAt(end,stamp,actor),new(){{"other",note}},new(),"me",now);
Check(Observe(100,110,90,"alt").Count==0,"silent first read");
Check(Observe(110,110,90,"alt").Count(x=>x.Type==EventType.Return)==2,"simultaneous arrivals");
Check(Observe(111,110,90,"alt").Count==0,"duplicate refresh");
Check(Observe(112,110,112,"neu").Count==2,"note and pickup");
Check(Observe(113,120,113,"neu","me").Count==0,"own pickup");
Check(Observe(120,120,113,"neu","me").Count==2,"different voyage");
stream.Reset();
Check(Observe(130,130,128,"offline").Count==0,"reconnect");
Observe(140,150,128,"offline");
Check(stream.Observe(new(),new(),new(),"me",150).Count==0,"revoked FC");

Stock Sample(int fuel,bool full=true)
{
    var stock=new Stock {At=100,Revision=2,Complete=full,Limits=new(){{10155,100}}};
    for (int i=1;i<=5;i++) stock.Pages[i]=new(new(),100,"member",2);
    stock.Pages[1].Items["10155"]=fuel;
    stock.Pages[1].Items["10373"]=400;
    stock.Pages[2].Items["22500"]=2;
    stock.Pages[4].Items["22507"]=1;
    return stock;
}
var stockTest=Sample(99);
Check(stockTest.Value(110,id=>Catalog.Prices[id])==50500,"NPC total excludes materials");
Check(stockTest.Value(110,id=>null)==null && stockTest.Value(90000,id=>1)==null,"unknown price or expired");
Check(!Sample(0,false).Low(10155,110) && !stockTest.Low(10373,110),"partial or disabled");
stockTest.Pages.Remove(3);
Check(!stockTest.Confirmed(110),"missing tab");
var signals=new MaterialAlerts();
var warnings=0;
foreach (int qty in new[]{100,99,90,100,99}) warnings+=signals.Update(new(){{2,Sample(qty)}},110).Count;
Check(warnings==2,"two material crossings");
foreach (var name in new[]{"Ring","Ring EN","Bague","指輪",null})
{
    Check(Catalog.Label(22500,name)==(name??"Item #22500"),"localized label");
    Check(signals.Update(new(){{2,Sample(99)}},110).Count==0,"language must not trigger warnings");
}
var missing=Sample(90,false);
var crossing=new MaterialAlerts();
crossing.Update(new(){{2,Sample(110)}},110);
Check(crossing.Update(new(){{2,missing}},110).Count==0,"missing tab must not alert");
Check(crossing.Update(new(){{2,Sample(90)}},110).Count==1,"first complete low capture");
Check(crossing.Update(new(){{2,Sample(90)}},100000).Count==0,"expired stock must not alert");
var quality=Sample(100);
quality.Pages[1].Items["22500:HQ"]=1;
Check(quality.Count(22500,true)==1 && quality.Value(110,id=>Catalog.Prices[id])==null,"no unchecked HQ pricing");

Check(CostPolicy.Parse("percent","33,33",out var basis) && basis==3333,"percent basis points");
Check(CostPolicy.Parse("percent","0.01",out basis) && basis==1,"one basis point");
Check(!CostPolicy.Parse("percent","100.01",out _) && !CostPolicy.Parse("percent","1.999",out _) &&
      !CostPolicy.Parse("fixed","-1",out _) && !CostPolicy.Parse("fixed","2.5",out _),"invalid costs");
var invoice=new Settlement
{
    Gross=50500,Cost=500,Net=50000,Revision=2,Captured=100,Fingerprint=new string('a',64),
    Counts=Catalog.Prices.Keys.ToDictionary(k=>k,k=>(long)Sample(99).Count(k)),
    Prices=new(Catalog.Prices),Shares=new(){{"one",new("One",50000)}}
};
Check(invoice.Verified(Sample(99),101,id=>Catalog.Prices[id]),"valid preview");
Check(!invoice.Verified(Sample(99),101,id=>null) && !invoice.Verified(Sample(99,false),101,id=>Catalog.Prices[id]),"reject unverified prices or partial captures");
var routed=new DepositRules{UseRows=true,FirstBox=4,SecondBox=5};
Check(routed.BillingPages().SequenceEqual(new[]{4,5}),"row routing");
routed.SecondBox=0;
Check(routed.BillingPages().SequenceEqual(new[]{4}),"shared tab");
routed.Overflow=3;
Check(routed.BillingPages().SequenceEqual(new[]{3,4}),"overflow");
routed.Tabs=Catalog.Prices.Keys.ToDictionary(k=>k,k=>4);
Check(routed.BillingPages().SequenceEqual(new[]{4}),"no overflow for fixed targets");
routed.UseRows=false;
routed.Tabs[22501]=2;
Check(routed.BillingPages().SequenceEqual(new[]{2,4}),"fixed targets");
routed.Tabs[22501]=-1;
Check(routed.BillingPages().SequenceEqual(new[]{4}),"keep");
routed.Tabs.Clear();
Check(routed.BillingPages().Length==5,"free placement");
var subsetStock=Sample(99,false);
subsetStock.Pages[1]=subsetStock.Pages[1] with {At=1};
subsetStock.Pages[2].Items["22500:HQ"]=5;
invoice.LootPages=[4,5];
invoice.Gross=34500; invoice.Net=34000; invoice.Counts[22500]=0;
invoice.Shares["one"]=new("One",34000);
Check(invoice.Verified(subsetStock,101,id=>Catalog.Prices[id]) && !subsetStock.Low(10155,101),"sale only");
Check(!invoice.Verified(subsetStock,86501,id=>Catalog.Prices[id]),"stale selected");
subsetStock.Pages.Remove(5);
Check(!invoice.Verified(subsetStock,101,id=>Catalog.Prices[id]),"missing selected");
invoice.LootPages=null; invoice.Gross=50500; invoice.Net=50000; invoice.Counts[22500]=2;
invoice.Shares["one"]=new("One",50000);
Console.WriteLine("Billing scope OK: dynamic per FC, stock, freshness, fixed and overflow");
invoice.Net--;
Check(!invoice.Verified(Sample(99),101,id=>Catalog.Prices[id]),"sum mismatch");
var ledger=new Ledger(new(),[new(2,1,100,500,null),new(3,1,100,300,null),new(2,5,200,100,new(300,"user","Admin"))]);
Check(ledger.Due==800 && ledger.Paid==100,"personal cross-FC balance");
var decoded=System.Text.Json.JsonSerializer.Deserialize<Ledger>(System.Text.Json.JsonSerializer.Serialize(ledger));
Check(decoded?.Due==800 && decoded.Paid==100,"ledger round trip");

var observations=new Dictionary<string,long>();
var trip=new Boat(4,100,200);
var ships=new Dictionary<ulong,Group>{{2,new(1,[trip,new(5,99,0),new(6,110,99)])}};
Check(Voyages.Update(observations,ships,100) && observations.Count==1,"only active voyages");
Check(!Voyages.Update(observations,ships,150) && Voyages.Progress(observations,2,trip,150)==.5f,"stable progress");
Check(Voyages.Progress(observations,3,trip,150)==null && Voyages.Ready(ships[2],100)==1,"FC isolation and harbor");
Check(Voyages.Next(ships[2],150)==trip && Voyages.Next(ships[2],200)==null,"next arrival");
{
    var status=Voyages.OverlayStatus(ships,150);
    Check(status.Title("TOX@Shiva","TOX@Shiva","DancerSuS","00:00:50")=="1 bereit · TOX@Shiva · Nächste in 00:00:50 · DancerSuS","ready before timer");
    Check(Voyages.OverlayStatus(ships,200).Title("TOX","","","")=="2 bereit · TOX","all arrived at boundary");
    Check(Voyages.OverlayStatus(new(),150).Title("","","","")=="U-Boote","empty title");
    Check(Voyages.OverlayStatus(ships,98).Title("","TOX","A##","").StartsWith("Nächste Rückkehr  ·  TOX · A＃＃"),"timer only and safe labels");
    var other=new Dictionary<ulong,Group>{{2,ships[2]},{3,new(1,[new(7,99,160)])}};
    Check(Voyages.OverlayStatus(other,150).Title("TOX","True","","00:00:10")=="1 bereit · TOX · Nächste in 00:00:10 · True","separate timer company");
    Check(Voyages.OverlayStatus(other,160).Title("","TOX","","").StartsWith("2 bereit in 2 Gilden"),"multi FC count");
    Console.WriteLine("Overlay title OK: ready first, mixed guilds, timer, all arrived, empty");
}
var rowValues=new Dictionary<ulong,long>();
Check(Voyages.Summary(ships,new(){{2,Sample(110)}},new(),110,id=>Catalog.Prices[id],rowValues)==(50500L,1),"home valuation");
Check(Voyages.Summary(ships,new(),new(),110,id=>Catalog.Prices[id],rowValues)==(0L,0) && rowValues.Count==0,"missing stock");
Check(Voyages.Update(observations,new(),150) && observations.Count==0,"clear revoked voyage");

var loginGate=new LoginArrivals();
var handled=new HashSet<string>();
var arrivalsFleet=new Dictionary<ulong,Group>{{1,new(1,[new(1,1,0),new(2,1,95),new(3,1,200)],Pickups:new(){{2,new(96,"A","a")}})}};
bool LoginCheck(bool complete=true,bool duty=false,bool enabled=true)=>loginGate.Observe(handled,arrivalsFleet,100,complete,duty,enabled,out _);
Check(!LoginCheck() && loginGate.Transition(true),"title screen and initial login");
Check(!LoginCheck() && handled.Count==0,"ignore harbor, collected and future");
loginGate.Transition(false);
arrivalsFleet[2]=new(1,[new(4,1,99),new(5,1,100)]);
Check(!LoginCheck() && handled.Count==0,"offline poll cannot consume arrivals");
loginGate.Transition(true);
Check(!LoginCheck(false) && !LoginCheck(duty:true) && loginGate.Pending,"wait for valid in-game state");
Check(LoginCheck() && handled.Count==2 && !LoginCheck(),"one login opening for simultaneous returns");
loginGate.Transition(false);loginGate.Transition(true);
Check(!LoginCheck(),"manual dismissal survives relog");
arrivalsFleet[2]=new(2,[new(4,1,0)]);
Check(!LoginCheck() && handled.Count==0,"retire old arrivals");
loginGate.Transition(false);loginGate.Transition(true);
arrivalsFleet[2]=new(3,[new(4,1,100)]);
Check(!LoginCheck(enabled:false) && !LoginCheck(),"respect disabled auto-open");

{
    var gateDuty=new LoginArrivals();
    var seenDuty=new HashSet<string>();
    var boatsDuty=new Dictionary<ulong,Group>{{1,new(1,[new(1,1,80),new(2,1,120),new(3,1,130)])}};
    bool DutyPoll(long at,bool duty=false,bool valid=true,bool auto=true)=>
        gateDuty.Observe(seenDuty,boatsDuty,at,valid,duty,auto,out _);
    Check(gateDuty.Transition(true) && DutyPoll(100),"existing ready boat shown before duty");
    Check(!gateDuty.Transition(true,true) && !DutyPoll(120,true) && !DutyPoll(135,true) &&
        seenDuty.Count==1,"timer and sync in duty must not consume returns");
    Check(gateDuty.Transition(true,false) && !gateDuty.Transition(true,false) && gateDuty.Pending,
        "duty exit requests a single fresh poll");
    Check(!DutyPoll(136,valid:false) && gateDuty.Pending,"ignore stale or incomplete response");
    Check(DutyPoll(137) && !DutyPoll(138) && seenDuty.Count==3,"reopen once for simultaneous arrivals");
    gateDuty.Transition(true,true);
    Check(gateDuty.Transition(true,false) && !DutyPoll(150),"do not reopen dismissed boats");
    gateDuty.Transition(true,true);
    boatsDuty[2]=new(1,[new(4,1,151)]);
    Check(!DutyPoll(152,true),"return in second FC");
    boatsDuty[2]=new(2,[new(4,1,151)],Pickups:new(){{4,new(153,"A","a")}});
    Check(gateDuty.Transition(true,false) && !DutyPoll(154),"skip already collected boat");
    gateDuty.Transition(true,true);
    boatsDuty[2]=new(3,[new(4,1,155)]);
    Check(gateDuty.Transition(true,false) && !DutyPoll(160,auto:false) && !DutyPoll(161),
        "disabled option consumes the return without opening");
    var closed=new LoginArrivals();
    var none=new HashSet<string>();
    var one=new Dictionary<ulong,Group>{{1,new(1,[new(1,1,220)])}};
    closed.Transition(true);
    Check(!closed.Observe(none,one,200,true,false,true,out _),"overlay closed before duty");
    closed.Transition(true,true);
    Check(!closed.Observe(none,one,220,true,true,true,out _) && none.Count==0,"hidden in duty");
    Check(closed.Transition(true,false) && closed.Observe(none,one,240,true,false,true,out _),
        "open previously closed overlay after duty");
    Console.WriteLine("Duty exit overlay OK: closed, simultaneous, collected, stale, disabled and dismissed");
}

var titleStart=new StartupOverlay();
Check(!titleStart.TryOpen(false,false,true),"no startup overlay for pending or incomplete sync");
Check(titleStart.TryOpen(true,false,true),"first successful title sync opens without boats");
Check(!titleStart.TryOpen(true,false,true),"closing survives subsequent syncs and login");
var titleOff=new StartupOverlay();
Check(!titleOff.TryOpen(true,false,false) && !titleOff.TryOpen(true,false,true),"disabled consumes startup");
var delayedStart=new StartupOverlay();
Check(!delayedStart.TryOpen(true,true,true) && delayedStart.TryOpen(true,false,true),"never open in duty");
var titleHandled=new HashSet<string>();
Check(LoginArrivals.UpdateHandled(titleHandled,arrivalsFleet,100,out var freshTitle) && freshTitle,"ready at title screen");
var afterTitle=new LoginArrivals();
afterTitle.Transition(true);
Check(!afterTitle.Observe(titleHandled,arrivalsFleet,100,true,false,true,out _),"no duplicate opening at login");
afterTitle.Transition(false);
afterTitle.Transition(true);
Check(afterTitle.Observe(titleHandled,arrivalsFleet,200,true,false,true,out _),"new arrival after dismissal still opens");

var savedStock=Sample(500);
var partialStock=Sample(0,false);
partialStock.LastFull=savedStock;
Check(partialStock.DisplayStock(110)?.Material(10155)==500 && !partialStock.Low(10155,110),"partial uses last full only for display");
Check(partialStock.Value(110,id=>Catalog.Prices[id])==null,"no merged value");
Check(savedStock.DisplayStock(90000)?.Material(10155)==500 && !savedStock.Confirmed(90000),"expired snapshot display only");
Check(Sample(0,false).DisplayStock(110)==null,"unknown is not zero");
Check(Sample(0).DisplayStock(110)?.Material(10155)==0 && Sample(0).Low(10155,110),"confirmed zero is real");
var tabCheck=new PageChecks();
tabCheck.Observe(1,"");
Check(tabCheck.Evidence(1,false,true)==null,"placeholder is not a verified empty page");
tabCheck.Confirm(1);
Check(tabCheck.Evidence(1,false,true)=="manual","real empty confirmed");
tabCheck.Observe(1,"kit");
Check(tabCheck.Evidence(1,true,false)==null && tabCheck.Evidence(1,true,true)=="items","change invalidates manual check");
tabCheck.Confirm(1);
tabCheck.Observe(1,null);
Check(tabCheck.Evidence(1,true,true)==null,"page unloaded");
tabCheck.Observe(2,"fuel");
tabCheck.Confirm(2);
tabCheck.Clear();
Check(tabCheck.Evidence(2,true,true)==null,"reset between sessions");

Check(!new Boat(7,70,0).Collected(123),"harbor ignores old pickup");
var skewed=new Group(1,[new(1,1,120),new(2,1,125)],Pickups:new(){{1,new(120,"A","a")}});
Check(Voyages.Next(skewed,119)?.Id==2 && Voyages.Ready(skewed,120)==0,"skip reported arrivals even with clock skew");
Check(Voyages.OverlayStatus(new(){{2,skewed}},120).Ready==0,"overlay ignores collected boats");
var mixed=Sample(100);
mixed.Pages[3]=mixed.Pages[3] with { Member="other" };
Check(!mixed.Confirmed(101),"different members");
mixed.Pages[3]=mixed.Pages[3] with { Member="member",Revision=1 };
Check(!mixed.Confirmed(101),"different revisions");
mixed=Sample(100);
mixed.Revision++;
Check(mixed.Confirmed(86500) && !mixed.Confirmed(86501),"limit edit preserves snapshot and 24h cutoff");
Check(Catalog.Key(22500,true)=="22500:HQ" && Catalog.Key(99)=="99","cached and unknown item keys");

AutomationTests.Run();
WorkshopTests.Run();

// Exercise the dashboard calculations at the supported fleet limit, without rendering.
var fullFleet=Enumerable.Range(1,10).ToDictionary(i=>(ulong)i,i=>new Group(1,
    [new(1,90,90),new(2,90,100),new(3,90,200),new(4,90,300)]));
var fullStock=fullFleet.Keys.ToDictionary(id=>id,id=>Sample(100));
Func<uint,int?> lookup=id=>Catalog.Prices[id];
var destinationRules=fullFleet.Keys.ToDictionary(id=>id,id=>new DepositRules{UseRows=true,FirstBox=4,SecondBox=5});
{
    var part=Sample(90,false);
    part.Pages.Remove(3);
    part.Pages[1].Items["22500:HQ"]=5;
    part.Pages[5]=part.Pages[5] with {At=101,Member="other"};
    Check(part.Sale([4,5],86500,lookup)==(100L,34500L) && !part.Low(10155,110),"unrelated tabs and independent materials");
    Check(part.Sale([4,5],86501,lookup).Value==null && part.Sale([4,5],95,lookup).Value==null,"expiry and future");
    Check(part.Sale([4,4],110,lookup).Value==null && part.Sale([],110,lookup).Value==null && part.Sale([3],110,lookup).Value==null,"invalid selections");
    Check(part.Sale([4],110,id=>null).Value==null && part.Sale([1],110,lookup).Value==null,"HQ and price");
    Check(part.Count(22500,false,[4,5])==0 && part.Count(22500,false,[2])==2,"quantity scope");
    var two=new Dictionary<ulong,Stock>{{1,part},{2,Sample(110)}};
    var changed=destinationRules[2];
    changed.FirstBox=2;
    Check(Voyages.Summary(fullFleet,two,destinationRules,110,lookup,rowValues)==(50500L,2) && rowValues[2]==16000,"partial by FC");
    changed.FirstBox=3;
    Check(Voyages.Summary(fullFleet,two,destinationRules,110,lookup,rowValues)==(34500L,2) && rowValues[2]==0,"known zero after edit");
    changed.FirstBox=4;
    Check(Voyages.Summary(fullFleet,null,destinationRules,110,lookup,rowValues)==(0L,0) && rowValues.Count==0,"offline clears rows");
    Console.WriteLine("Scoped overview OK");
    var small=Sample(90,false);
    small.PageCount=3;
    small.Pages[5].Items["10155"]=900;
    small.Pages[4].Items["22500:HQ"]=5;
    var automatic=new DepositRules{Capacity=3};
    Check(small.MaterialsConfirmed(110) && small.Low(10155,110) && small.Material(10155)==90,"three page material");
    Check(small.Sale(small.Scope(automatic),110,lookup).Value==16000 && small.Sale(small.Scope(null),110,lookup).Value==16000,"three page sale");
    automatic.Tabs[22501]=4;
    Check(!automatic.ValidLayout() && automatic.BillingPages().Length==0,"locked target");
    automatic.Tabs.Clear();
    automatic.UseRows=true;
    automatic.Overflow=4;
    Check(!automatic.ValidLayout(),"locked overflow");
    small.Pages.Remove(3);
    Check(!small.MaterialsConfirmed(110) && !small.Low(10155,110),"missing permission is not a locked page");
    small.PageCount=1;
    Check(small.MaterialsConfirmed(110) && small.Scope(null)!.SequenceEqual(new[]{1}),"one page");
    Console.WriteLine("Capacity OK");
}
void CheckDashboard()
{
    Check(Voyages.Summary(fullFleet,fullStock,destinationRules,110,lookup,rowValues)==(345000L,10),"ten FC inventory total");
    foreach (var group in fullFleet.Values)
        Check(Voyages.Ready(group,110)==2 && Voyages.Next(group,110)?.Id==3,"four boats per FC");
}
for (int warm=0;warm<500;warm++) CheckDashboard();
for (int pass=1;pass<=3;pass++)
{
    const int iterations=2000;
    var watch=System.Diagnostics.Stopwatch.StartNew();
    long allocated=GC.GetAllocatedBytesForCurrentThread();
    for (int step=0;step<iterations;step++) CheckDashboard();
    long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
    watch.Stop();
    Console.WriteLine($"Dashboard sample {pass}: {watch.Elapsed.TotalMicroseconds/iterations:F2} us, {bytes/(double)iterations:F1} B per 10 FC / 40 boats");
}
