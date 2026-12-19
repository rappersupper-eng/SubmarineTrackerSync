using SubmarineTrackerSync;
internal static class LayoutTests
{
    internal static void Run()
    {
        var r=new DepositRules{Enabled=true,UseRows=true,Overflow=3};
        var pages=new SortedDictionary<int,Cell[]>{[1]=new Cell[50],[3]=new Cell[50]};
        var limits=new Dictionary<uint,int>{[22500]=99};
        Cell[] bags=[new(22500,4)];
        DepositMove? Next()=>DepositPlan.Next(bags,pages,r,limits);
        int n=0;
        for(int a=1;a<8;a++)
        for(int b=a+1;b<9;b++)
        for(int c=b+1;c<10;c++)
        {
            r.Boundaries=[a,b,c];
            Array.Clear(pages[1]);
            if(Next() is not {} choice || choice.Slot!=5*a || choice.Page!=1) throw new Exception("custom layout");
            Array.Fill(pages[1],new Cell(22500,99),5*a,5*(b-a));
            if(Next()?.Page!=3) throw new Exception("overflow");
            r.Tabs[22500]=1;
            if(Next()!=null) throw new Exception("fixed tab overflow");
            r.Tabs.Clear();
            n++;
        }
        pages.Remove(1);
        if(Next()!=null) throw new Exception("missing primary");
        r.Keep[22500]=6;
        var guard=new LootGuard([new(22500,3)]);
        if(!guard.Capture([new(22500,10),new(22500,5,true)],r) || guard.Available(new(22500,1))!=4 ||
            guard.Available(new(22500,1,true))!=0) throw new Exception("reserve");
        Console.WriteLine($"Storage OK: {n} layouts, overflow, fixed tabs, HQ and reserve");
    }
}
