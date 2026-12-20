using SubmarineTrackerSync;
using System.Numerics;

internal static class ProtectionTests
{
    static void Check(bool valid,string name)
    {
        if(!valid) throw new Exception("Protection: "+name);
    }
    internal static void Run()
    {
        var path=new WalkProgress();
        Check(!path.Stalled(0,Vector3.Zero) && !path.Stalled(7999,new(0.1f,0,0)) &&
            path.Stalled(8000,Vector3.Zero),"stationary");
        Check(!path.Stalled(8001,Vector3.One) && !path.Stalled(16000,Vector3.One),"progress");
        var localRound=new LocalRound();
        var otherClient=new LocalRound();
        Check(!localRound.Active && !localRound.Begin(0) && !localRound.Matches(0),"no unassigned round");
        Check(localRound.Begin(42) && !localRound.Begin(42) && !localRound.Begin(43),"no local overlap");
        Check(localRound.Matches(42) && !localRound.Matches(43) && otherClient.Begin(42),"independent clients");
        localRound.End();
        Check(!localRound.Active && localRound.Begin(42) && otherClient.Matches(42),"immediate restart");
        Console.WriteLine("Local round: same FC on independent clients, immediate restart, local guard OK");
        var v=new VisitEvidence();
        for(int i=0;i<6;i++)
        {
            v.Observe(1,"items",1,i*400);
            v.Observe(2,"cached",1,i*400);
        }
        Check(v.Trusted(1) && !v.Trusted(2),"unopened tab");
        v.Observe(1,"changed",2,2500);
        Check(!v.Trusted(1),"inactive change");
        for(int i=0;i<=4;i++) v.Observe(2,"",2,3000+i*400);
        Check(v.Trusted(2),"empty tab eligible for manual review");
        v.Clear();
        Check(!v.Trusted(2),"new session");

        var rules=new DepositRules {Enabled=true,OnlyNew=true};
        var pages=new SortedDictionary<int,Cell[]> { [1]=new Cell[50] };
        var limits=new Dictionary<uint,int>{[22500]=99};
        Check(DepositPlan.Next([new(22500,10)],pages,rules,limits)==null,"no baseline");
        var lost=new LootGuard([new(22500,10)]);
        Check(!lost.Capture([new(22500,9)]),"lost stock");
        var mixed=new LootGuard([new(22500,20)]);
        Cell[] after=[new(22500,25),new(22500,3),new(22500,2,true)];
        Check(mixed.Capture(after) && !mixed.Capture(after),"single baseline");
        var next=DepositPlan.Next(after,pages,rules,limits,mixed);
        Check(next is {BagIndex:1,Quantity:3} && mixed.Confirm(next.Value),"smaller stack");
        after[1]=default;
        Check(DepositPlan.Next(after,pages,rules,limits,mixed) is {BagIndex:2,Quantity:2},"quality");
        int cases=0;
        for(int old=0;old<=99;old++)
        for(int added=0;added<=99-old;added++)
        {
            Cell[] bags=[new(22500,old+added)];
            var guard=new LootGuard([new(22500,old)]);
            Check(guard.Capture(bags),"before/after");
            var move=DepositPlan.Next(bags,pages,rules,limits,guard);
            Check((move?.Quantity??0)==(old==0?added:0),"preserve mixed stack");
            cases++;
        }
        Console.WriteLine($"Protection OK: {cases} stack cases, quality, local rounds, tabs, walking");
    }
}
