using SubmarineTrackerSync;

internal static class DepositTests
{
    internal static void Run()
    {
        static void Check(bool ok,string reason)
        {
            if(!ok) throw new Exception($"Deposit: {reason}");
        }
        const uint a=22500,b=22501;
        var rules=new DepositRules{Enabled=true};
        var limits=Catalog.Prices.Keys.ToDictionary(id=>id,_=>99);
        var pages=new SortedDictionary<int,Cell[]>{[1]=[default],[2]=[new(a,90)]};
        Cell[] bags=[new(10155,20),new(10373,10),new(50000,11),new(a,30),new(a,8)];
        DepositMove? Next()=>DepositPlan.Next(bags,pages,rules,limits);
        var first=Next()!.Value;
        Check(first.Page==2 && first.Quantity==9 && first.BagIndex==3,"partial before empty");
        Check(!first.Confirmed(new(a,21),new(a,90)) && !first.Confirmed(new(a,30),new(a,99)),"one side only");
        Check(!first.Confirmed(new(a,21),new(a,99,true)) && !first.Confirmed(new(a,21),new(b,99)),"wrong quality or id");
        Check(first.Confirmed(new(a,21),new(a,99)),"exact confirmation");
        rules.Tabs[a]=1;
        Check(Next() is {Page:1,Quantity:30},"hard assignment");
        rules.Tabs[a]=3;
        Check(Next()==null,"unavailable page");
        rules.Tabs[a]=-1;
        Check(Next()==null,"excluded");
        rules.Tabs[a]=0;
        rules.Enabled=false;
        Check(Next()==null,"disabled FC");
        rules.Enabled=true;
        pages[2][0]=new(a,70,true);
        Check(Next() is {Page:1},"HQ must not mix");
        pages[1][0]=new(b,50);
        Check(Next()==null,"no space");
        pages[1][0]=default;
        pages[2][0]=default;
        bags=[new(a,1),new(b,1)];
        rules.Tabs[b]=1;
        Check(Next() is {BagIndex:1,Page:1},"fixed tab priority");
        bags=[new(10155,50),new(10373,1),new(123,1)];
        Check(Next()==null,"materials and unrelated items");
        foreach(var id in Catalog.Prices.Keys)
        foreach(bool hq in new[]{false,true})
        for(int count=1;count<=99;count+=7)
        for(int target=0;target<=99;target+=3)
        {
            rules.Tabs[id]=0;
            bags=[new(id,count,hq),new(id,5,hq)];
            pages[1]=[default,default];
            pages[2]=[target==0 ? default : new(id,target,hq)];
            int transferred=0;
            while(Next() is {} m)
            {
                Check(m.Quantity>0 && m.Quantity<=m.Source.Count && m.Target.Count+m.Quantity<=99,"capacity");
                var src=m.Source;
                bags[m.BagIndex]=src.Count==m.Quantity?default:src with {Count=src.Count-m.Quantity};
                pages[m.Page][m.Slot]=new(id,m.Target.Count+m.Quantity,hq);
                Check(m.Confirmed(bags[m.BagIndex],pages[m.Page][m.Slot]),"two-sided acknowledgement");
                transferred+=m.Quantity;
                Check(transferred<=count+5,"duplicate transfer");
            }
            Check(transferred==count+5 && pages.Values.Sum(p=>p.Sum(c=>c.Count))==target+count+5,"entire stock conserved");
        }
        var ready=new Group(1,[new(1,1,80)]);
        var team=new Dictionary<ulong,Group>{{1,ready},{2,ready},{3,ready},{4,new(1,[new(1,1,101)])},{5,ready}};
        var characters=new Dictionary<ulong,ulong>{{1,10},{2,20},{3,30},{4,40}};
        var settings=new Dictionary<ulong,DepositRules>{{1,rules},{2,rules},{3,new()},{4,rules},{5,rules}};
        var queue=new DepositQueue();
        queue.Start(1,false,team,characters,settings,100);
        Check(queue.Count==0,"single FC");
        queue.Start(1,true,team,characters,settings,100);
        Check(queue.Count==1 && queue.Take(out var item) && item==(2UL,20UL) && !queue.Take(out _),"one pass only");
        queue.Start(1,true,team,characters,settings,100);
        queue.Clear();
        Check(!queue.Take(out _),"cancel remaining FCs");
        Console.WriteLine("Deposit checks OK (8160 inventory combinations plus routing and confirmation)");
    }
}
