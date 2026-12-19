using SubmarineTrackerSync;

internal static class RowTests
{
    internal static void Run()
    {
        static void Check(bool ok,string context)
        {
            if(!ok) throw new Exception($"Row layout: {context}");
        }
        var rules=new DepositRules {Enabled=true,UseRows=true,FirstBox=2,SecondBox=5};
        var pages=new SortedDictionary<int,Cell[]> { [1]=new Cell[50],[2]=new Cell[50],[5]=new Cell[50] };
        var limits=Catalog.Prices.Keys.ToDictionary(id=>id,_=>99);
        DepositMove? Find(uint id,bool hq=false)=>DepositPlan.Next([new Cell(id,90,hq)],pages,rules,limits);

        uint[] kinds=[22503,22500,22501,22502];
        int[] starts=[0,10,20,35,50];
        int cases=0;
        foreach(int second in new[]{5,0})
        {
            rules.SecondBox=second;
            for(int i=0;i<4;i++)
            foreach(uint variant in new[]{0u,4u})
            {
                uint id=kinds[i]+variant;
                int box=second==0 || variant==0 ? 2 : 5;
                var cells=pages[box];
                int begin=starts[i],end=starts[i+1];
                for(int slot=begin;slot<end;slot++)
                {
                    var move=Find(id);
                    Check(move?.Page==box && move?.Slot==slot,"box, row boundary or slot order");
                    cells[slot]=new(id,99);
                    cases++;
                }
                Check(Find(id)==null,"no spill into another group or box");
                Array.Clear(cells);
            }
        }
        // Five full bracelets and a sixth stack of 31 in row 6.
        var first=pages[2];
        for(int i=20;i<25;i++) first[i]=new(22501,99);
        first[25]=new(22501,31);
        first[0]=new(22501,1);
        Check(Find(22501) is {Page:2,Slot:25,Quantity:68},"fill matching stack in assigned block");
        first[25]=new(22501,99);
        Check(Find(22501) is {Slot:26},"continue bracelet row");
        first[26]=new(123,1);
        Check(Find(22501) is {Slot:27},"preserve unrelated items");
        first[13]=new(22500,48);
        Check(Find(22500) is {Slot:13,Quantity:51},"partial ring before free space");
        Check(Find(22500,true) is {Slot:10},"do not mix quality");
        first[13]=new(22500,99);
        Check(Find(22500) is {Slot:14},"follow matching stack");
        first[35]=new(22502,41);
        Check(Find(22506) is {Page:2,Slot:36},"shared box, separate variants");
        rules.SecondBox=5;
        Check(Find(22506) is {Page:5,Slot:35},"separate variants across boxes");
        rules.Tabs[22506]=2;
        Check(Find(22506) is {Page:2,Slot:36},"explicit in-layout override");
        rules.Tabs[22506]=-1;
        Check(Find(22506)==null,"keep exclusion");
        rules.Tabs[22506]=3;
        Check(!rules.ValidLayout() && Find(22500)==null,"conflicting override");
        rules.Tabs.Clear();
        rules.SecondBox=2;
        Check(!rules.ValidLayout() && Find(22500)==null,"duplicate box");
        rules.SecondBox=5;
        rules.RowOrder=[22500,22500,22502,22503];
        Check(!rules.ValidLayout() && Find(22500)==null,"duplicate row");
        rules.RowOrder=[22502,22503,22500,22501];
        Check(Find(22502) is {Slot:1},"custom ordering");
        pages.Remove(5);
        Check(Find(22506)==null,"missing second box");
        rules.UseRows=false;
        Check(Find(22506) is {Page:1,Slot:0},"legacy placement");
        Console.WriteLine($"Chest row tests OK ({cases} placements plus edge cases)");
    }
}
