using SubmarineTrackerSync;

internal static class RowTests
{
    private static void Check(bool ok,string context)
    {
        if(!ok) throw new Exception($"Row layout: {context}");
    }

    internal static void Run()
    {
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
                if(second==0)
                {
                    int split=i switch {0=>5,1=>15,2=>30,_=>45};
                    if(variant==4) begin=split;
                    else end=split;
                }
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
        Check(Find(22506) is {Page:2,Slot:45},"shared box, separate rows");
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
        VerifyReserved();
        VerifyLayouts();
        Measure();
        Console.WriteLine($"Chest row tests OK ({cases} placements plus edge cases)");
    }

    private static void VerifyReserved()
    {
        var rules=new DepositRules{Enabled=true,UseRows=true,FirstBox=4,Overflow=3,LastRow=9};
        var other=new DepositRules{Enabled=true,UseRows=true,FirstBox=1};
        var pages=new SortedDictionary<int,Cell[]>{[4]=new Cell[50],[3]=new Cell[50],[5]=new Cell[50]};
        var limits=Catalog.Prices.Keys.ToDictionary(id=>id,_=>99);
        DepositMove? Find(uint id)=>DepositPlan.Next([new Cell(id,4)],pages,rules,limits);
        int[] silver=[0,10,20,35],gold=[5,15,30,40];
        for(int i=0;i<4;i++)
        {
            uint id=rules.RowOrder[i];
            Check(Find(id)?.Slot==silver[i] && Find(id+4)?.Slot==gold[i],"2/4/7/9 preview");
        }
        foreach(var slots in pages.Values)
        {
            slots[45]=new(22506,3);
            slots[35]=new(22506,4);
        }
        Check(Find(22506) is {Page:4,Slot:40},"no topping up reserved/silver row");
        Array.Fill(pages[4],new Cell(22506,99),40,5);
        Check(Find(22506) is {Page:3,Slot:40},"shared overflow respects gold rows");
        Array.Fill(pages[3],new Cell(22506,99),40,5);
        Check(Find(22506)==null && pages[4][45]==new Cell(22506,3),"reserved stacks untouched");
        rules.SecondBox=5;
        Array.Fill(pages[5],new Cell(22506,99),35,10);
        Array.Fill(pages[3],new Cell(22506,99),35,10);
        Check(Find(22506)==null && rules.Range(22506)==(35,45),"two boxes exclude last row");
        rules.SecondBox=0;
        rules.Boundaries=[3,6,9];
        rules.SetLastRow(9);
        Check(rules.ValidLayout() && rules.Boundaries.SequenceEqual(new[]{3,6,8}) && Find(22506)==null,"single row leaves gold in bags");
        rules.SetLastRow(1);
        Check(rules.ValidRows() && rules.LastRow==4 && rules.Reserved(4) && !rules.Reserved(3),"four areas minimum");
        Check(other.LastRow==10 && !other.Reserved(9),"independent FC defaults");
        rules.LastRow=11;
        Check(!rules.ValidLayout() && Find(22500)==null,"invalid fourth boundary");
        int count=0;
        for(int last=4;last<=10;last++)
        for(int a=1;a<last-2;a++)
        for(int b=a+1;b<last-1;b++)
        for(int c=b+1;c<last;c++)
        {
            rules.LastRow=last;
            rules.Boundaries=[a,b,c];
            int begin=0;
            foreach(uint id in rules.RowOrder)
            {
                var low=rules.Range(id);
                var high=rules.Range(id+4);
                Check(low.Start==begin && low.End==high.Start && high.End<=5*last &&
                    (low.End-low.Start-(high.End-high.Start)) is 0 or 5,"split without gaps");
                begin=high.End;
            }
            Check(begin==last*5,"last occupied row");
            count++;
        }
        Check(count==210,"boundary combinations");
        Console.WriteLine("Shared silver/gold OK: 210 layouts, reserved rows, partial stacks, overflow and FC isolation");
    }

    private static void VerifyLayouts()
    {
        var rules=new DepositRules {Enabled=true,UseRows=true};
        var pages=new SortedDictionary<int,Cell[]>();
        for(int p=1;p<=5;p++) pages.Add(p,new Cell[50]);
        var limits=Catalog.Prices.Keys.ToDictionary(id=>id,_=>99);
        int[] first=[0,10,20,35],last=[9,19,34,49];
        int layouts=0;
        uint[] kinds=[22500,22501,22502,22503];
        foreach(var a in kinds)
        foreach(var b in kinds.Where(x=>x!=a))
        foreach(var c in kinds.Where(x=>x!=a && x!=b))
        {
            uint d=kinds.Single(x=>x!=a && x!=b && x!=c);
            rules.RowOrder=[a,b,c,d];
            for(int main=1;main<=5;main++)
            for(int extra=0;extra<=5;extra++)
            {
                if(main==extra) continue;
                rules.FirstBox=main;
                rules.SecondBox=extra;
                layouts++;
                for(int group=0;group<4;group++)
                foreach(bool premium in new[]{false,true})
                {
                    uint id=rules.RowOrder[group]+(premium?4u:0u);
                    int target=premium && extra!=0?extra:main;
                    Cell[] source=[new(id,42)];
                    var slots=pages[target];
                    var plan=DepositPlan.Next(source,pages,rules,limits);
                    int low=first[group],high=last[group];
                    if(extra==0)
                    {
                        int cut=group switch {0=>5,1=>15,2=>30,_=>45};
                        if(premium) low=cut;
                        else high=cut-1;
                    }
                    Check(plan?.Page==target && plan?.Slot==low && plan?.Quantity==42,"first cell");
                    slots[high]=new(id,96);
                    plan=DepositPlan.Next(source,pages,rules,limits);
                    Check(plan?.Page==target && plan?.Slot==high && plan?.Quantity==3,"last partial stack");
                    Array.Fill(slots,new Cell(123,1),low,high-low+1);
                    Check(DepositPlan.Next(source,pages,rules,limits)==null,"block full");
                    Array.Clear(slots);
                }
            }
        }
        Check(layouts==600,"layout count");
        Console.WriteLine($"Chest layouts OK ({layouts} layouts, {layouts*8*3} placement checks)");
    }

    private static void Measure()
    {
        var ids=Catalog.Prices.Keys.ToArray();
        var limits=ids.ToDictionary(id=>id,_=>99);
        var bags=Enumerable.Range(0,140).Select(i=>new Cell(ids[i%8],20)).ToArray();
        var rules=new DepositRules{Enabled=true,UseRows=true,FirstBox=2};
        var pages=new SortedDictionary<int,Cell[]>{[2]=new Cell[50],[4]=new Cell[50]};
        foreach(int second in new[]{0,4})
        {
            rules.SecondBox=second;
            int box=second==0?2:4;
            pages[box][49]=new(22506,97);
            for(int pass=0;pass<=3;pass++)
            {
                const int count=4000;
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                long before=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<count;i++)
                {
                    var plan=DepositPlan.Next(bags,pages,rules,limits);
                    if(plan is not {Slot:49,Quantity:2} move || move.Page!=box || move.Source.Id!=22506)
                        throw new Exception("Wrong destination under load");
                }
                long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
                double us=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds/count;
                if(pass>0) Console.WriteLine($"Row sample {(second==0?1:2)} box(es) {pass}: {us:F2} us, {bytes/(double)count:F1} B per plan");
            }
            pages[box][49]=default;
        }
    }
}
