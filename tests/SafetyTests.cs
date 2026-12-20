using SubmarineTrackerSync;

internal static class SafetyTests
{
    private static void Check(bool ok,string context)
    {
        if(!ok) throw new Exception($"Safety: {context}");
    }

    internal static void Run()
    {
        const AutomationAction a=AutomationAction.Einlagerung;
        var guard=new AutomationSafety();
        Check(guard.Reserve(0,a,true)==SafetyDecision.Block,"idle");
        Check(guard.Begin(0,0,2) && !guard.Begin(0,2,300),"no overlapping start");
        Check(guard.Reserve(0,a,false)==SafetyDecision.Wait && guard.Count==0,"stale sync");
        Check(guard.Reserve(0,a,true)==SafetyDecision.Allow,"first");
        Check(guard.Reserve(1999,AutomationAction.Wechsel,true)==SafetyDecision.Wait,"shared cooldown");
        Check(guard.Reserve(2000,AutomationAction.Wechsel,true)==SafetyDecision.Allow,"boundary");
        Check(guard.Reserve(5000,a,true)==SafetyDecision.Block && guard.Locked && !guard.Running,"budget");
        Check(!guard.Begin(6000,2,5),"locked");
        guard.Unlock();
        Check(!guard.Running && guard.Reserve(6000,a,true)==SafetyDecision.Block,"no auto resume");

        Check(guard.Begin(6000,30,999) && guard.Limit==300,"clamp");
        Check(guard.Reserve(6000,a,true)==SafetyDecision.Allow,"new round");
        guard.Lock("Notstopp");
        guard.Unlock();
        Check(guard.Begin(6100,2,5) && guard.Reserve(15999,a,true)==SafetyDecision.Wait,"stop cannot bypass delay");
        Check(guard.Reserve(16000,a,true)==SafetyDecision.Allow,"maximum interval");
        guard.Finish(false);
        Check(guard.Begin(16001,2,5) && guard.Reserve(16001,a,true)==SafetyDecision.Wait,"abort cannot bypass delay");
        Check(guard.Reserve(70000,a,true)==SafetyDecision.Allow && guard.Reserve(70000,a,true)==SafetyDecision.Wait,"no bursts");
        Check(guard.Monitor(70000,0,25000,15),"grace boundary");
        Check(!guard.Monitor(70001,0,25001,15) && guard.Failures==1,"overdue");
        guard.Fail(SafetyFault.Truhe);
        Check(guard.Failures==1,"one failure per round");
        Check(guard.Begin(71000,2,5) && !guard.Monitor(71001,1,1,15) && !guard.Locked,"sync error");
        Check(guard.Begin(72000,2,5) && !guard.Monitor(72001,0,null,15) && guard.Locked,"three consecutive errors");
        guard.Unlock();
        guard.Begin(73000,2,5);
        guard.Fail(SafetyFault.Reise);
        guard.Begin(74000,2,5);
        guard.Finish(true);
        Check(guard.Failures==0,"success resets streak");
        guard.Begin(75000,2,5);
        guard.Fail(SafetyFault.Bestätigung,true);
        Check(guard.Locked && !guard.Running,"uncertain transfer");
        guard.Unlock();
        guard.Begin(80000,2,5);
        Check(!guard.Monitor(1880000,0,0,15) && guard.Locked,"maximum duration");
        for(int i=0;i<140;i++) guard.Note(i.ToString());
        Check(guard.History.Count()==100 && guard.History.First().Event=="40","bounded log");
        guard.Clear();
        Check(guard.Locked && !guard.History.Any(),"clear does not unlock");

        var bag=new BagGuard();
        Cell[] contents=[new(22500,10),new(10155,1)];
        Check(bag.Matches(contents),"inventory baseline");
        contents[0]=default;
        Check(!bag.Matches(contents) && bag.Matches(contents,0),"only pending slot can change");
        contents[1]=new(10155,2);
        Check(!bag.Matches(contents,0),"unrelated inventory change");
        contents[1]=new(10155,1);
        bag.Confirm(0,default);
        Check(bag.Matches(contents) && !bag.Matches([]),"new baseline and length");

        foreach(var action in Enum.GetValues<AutomationAction>())
        {
            var s=new AutomationSafety();
            s.Begin(0,2,1);
            Check(s.Reserve(0,action,true)==SafetyDecision.Allow && s.Count==1,"all actions counted");
            s.Lock("Notstopp");
            Check(s.Reserve(5000,action,true)==SafetyDecision.Block && !s.Begin(5000,2,2),"halt every action");
        }
        foreach(int extra in new[]{0,30,100,400})
        foreach(int seconds in new[]{2,5,10})
        foreach(var action in Enum.GetValues<AutomationAction>())
        {
            var pacing=new AutomationSafety();
            Check(pacing.Begin(0,seconds,10,extra!=0,extra),"begin pacing");
            Check(pacing.Reserve(extra,action,true)==SafetyDecision.Allow,"first dispatch");
            int gap=(action is AutomationAction.Wegsuche or AutomationAction.Zielwahl ? 250 : seconds*1000)+extra;
            Check(pacing.Delay(extra)==gap,"per action delay "+action);
            Check(pacing.Reserve(extra+gap-1,AutomationAction.Wegsuche,true)==SafetyDecision.Wait &&
                  pacing.Reserve(extra+gap,AutomationAction.Wegsuche,false)==SafetyDecision.Wait &&
                  pacing.Reserve(extra+gap,AutomationAction.Wegsuche,true)==SafetyDecision.Allow &&
                  pacing.Count==2,"no early local action");
        }
        var yard=new AutomationSafety();
        yard.Begin(0,2,10,true,100);
        foreach(int at in new[]{100,450,800})
            Check(yard.Reserve(at,AutomationAction.Wegsuche,true)==SafetyDecision.Allow,"plot 52 retry");
        Check(yard.Reserve(1150,AutomationAction.Bewegung,true)==SafetyDecision.Allow &&
              yard.Reserve(3249,AutomationAction.Zielwahl,true)==SafetyDecision.Wait &&
              yard.Reserve(3250,AutomationAction.Zielwahl,true)==SafetyDecision.Allow &&
              yard.Reserve(3600,AutomationAction.Eingang,true)==SafetyDecision.Allow &&
              yard.Delay(3600)==2100,"plot 52 cadence");
        Console.WriteLine("Local pacing OK: 3 searches to movement 1050 ms, entrance cooldown 2100 ms");
        var load=new AutomationSafety();
        load.Begin(0,2,300);
        int allowed=0;
        for(int ms=0;ms<600000;ms++)
            if(load.Reserve(ms,a,true)==SafetyDecision.Allow) allowed++;
        Check(allowed==300 && load.Locked,"600000 requests capped");
        Console.WriteLine("Automation safety checks OK");
    }
}
