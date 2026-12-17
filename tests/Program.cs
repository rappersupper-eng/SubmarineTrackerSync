using SubmarineTrackerSync;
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
