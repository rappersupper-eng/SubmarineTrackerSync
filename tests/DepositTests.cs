using SubmarineTrackerSync;

internal static class DepositTests
{
    private static void Check(bool ok,string reason)
    {
        if(!ok) throw new Exception($"Deposit: {reason}");
    }

    internal static void Run()
    {
        var local=new DepositRules{Enabled=true,OnlyNew=true,Keep=new(){{22500,3}},UseRows=true,FirstBox=4,SecondBox=5,LastRow=9};
        var json=System.Text.Json.JsonSerializer.Serialize(TeamLayout.From(local));
        Check(!json.Contains("Keep") && !json.Contains("Enabled") && !json.Contains("OnlyNew"),"private fields");
        var shared=System.Text.Json.JsonSerializer.Deserialize<TeamLayout>(json)!;
        var member=shared.Create(5);
        Check(!member.Enabled && member.LastRow==9 && member.BillingPages().SequenceEqual(new[]{4,5}),"new member");
        var sharedStock=new Stock{TeamLayout=shared,LayoutVersion=1,TeamPages=[4,5]};
        Check(sharedStock.Scope(null)!.SequenceEqual(new[]{4,5}) && sharedStock.Scope(new DepositRules())!.SequenceEqual(new[]{4,5}),"shared scope");
        local.Tabs[22501]=-1;
        member.ApplyPersonal(local);
        Check(member.Keep[22500]==3 && member.OnlyNew && member.Tab(22501)==-1 && member.Tab(22505)==5,"personal retention");
        Check(!shared.Create(3).ValidLayout(),"locked team boxes");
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
        var amount4=new DepositMove(3,4,25,new(a,4),default,4);
        var prompt4=new DepositReceipt(amount4);
        Check(DepositReceipt.OwnedDialog(20,20,0,0,false) && DepositReceipt.OwnedDialog(20,0,0,0,true) &&
              !DepositReceipt.OwnedDialog(20,0,0,0,false) && !DepositReceipt.OwnedDialog(20,99,0,0,true) &&
              !DepositReceipt.OwnedDialog(0,0,0,0,true),"only own modal");
        Check(prompt4.AllowsAmount(1,4,4,4,new(a,4),default) &&
            !prompt4.AllowsAmount(1,4,4,3,new(a,4),default) &&
            !prompt4.AllowsAmount(1,3,3,3,new(a,4),default) &&
            !prompt4.AllowsAmount(1,4,4,4,new(a,4,true),default) &&
            !prompt4.AllowsAmount(1,4,4,4,new(a,4),new(b,2)),"amount and identity");
        prompt4.MarkAmountSent();
        Check(!prompt4.AllowsAmount(1,4,4,4,new(a,4),default) &&
            prompt4.Observe(100,default,default)==ReceiptState.Waiting &&
            prompt4.Observe(200,default,new(a,4))==ReceiptState.Waiting &&
            prompt4.Observe(650,default,new(a,4))==ReceiptState.Stable,"one callback and stable receipt");
        Check(new DepositReceipt(first).AllowsAmount(1,30,30,30,first.Source,first.Target) &&
            !WorkshopVisit.Allows(AutomationAction.MengeBestätigen),"partial fill and simulation guard");
        Console.WriteLine("Chest amount OK: own dialog, four items, partial stack, single confirmation and both sides");
        var receipt=new DepositReceipt(first);
        Check(receipt.Observe(0,new(a,30),new(a,90))==ReceiptState.Waiting,"no change");
        Check(receipt.Observe(500,new(a,21),new(a,99))==ReceiptState.Waiting,"one matching read");
        Check(receipt.Observe(949,new(a,21),new(a,99))==ReceiptState.Waiting,"too soon");
        Check(receipt.Observe(950,new(a,21),new(a,99))==ReceiptState.Stable,"stable transfer");
        receipt=new(first);
        Check(receipt.Observe(100,new(a,21),new(a,99))==ReceiptState.Waiting &&
              receipt.Observe(600,new(a,30),new(a,90))==ReceiptState.Reverted,"rollback");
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
        OverlayOrder? Click(ulong fc,bool clicked=true,bool busy=false,bool locked=false,bool simulation=false,
            bool ready=true,int mode=0,bool storage=true,bool layout=true)=>
            OverlayOrder.FromClick(clicked,fc,fc*10,mode,storage,layout,ready,busy,locked,simulation);
        for(ulong fc=1;fc<=10;fc++)
        {
            Check(Click(fc,false)==null && Click(fc,ready:false)==null,"no click, no start");
            Check(Click(fc,busy:true)==null && Click(fc,locked:true)==null && Click(fc,simulation:true)==null,"blocked");
            Check(Click(fc)==new OverlayOrder(fc,fc*10,true,true),"one guild only");
            Check(Click(fc,mode:2)==new OverlayOrder(fc,fc*10,false,false),"travel only");
            Check(Click(fc,mode:1)==Click(fc,storage:false) && Click(fc,storage:false)?.Deposit==false,"boats only");
            Check(Click(fc,layout:false)==null && Click(fc,mode:3)==null,"invalid setup");
            Check(Click(fc,false)==null && Click(fc+1,false)==null,"no follow-up");
        }
        Console.WriteLine("Overlay start OK: 10 guilds, manual single selection, no follow-up");
        var existing=new DepositRules{UseRows=true,FirstBox=4,SecondBox=5};
        OverlayOrder? Inventory(bool click=true,bool here=true,bool active=false,bool locked=false,bool simulation=false)=>
            OverlayOrder.InventoryClick(click,1,10,existing,here,active,locked,simulation);
        Check(Inventory()==null,"explicit FC permission required");
        existing.Enabled=true;
        Check(Inventory()==new OverlayOrder(1,10,false,true),"chest only without ready vessels");
        Check(Inventory(false)==null && Inventory(here:false)==null && Inventory(active:true)==null &&
            Inventory(locked:true)==null && Inventory(simulation:true)==null,"manual local workshop guard");
        var boxes=new SortedDictionary<int,Cell[]>{[4]=new Cell[50],[5]=new Cell[50]};
        for(uint item=22500;item<=22507;item++)
        {
            var proposal=DepositPlan.Next([new Cell(item,3)],boxes,existing,limits);
            Check(proposal is {} move && move.Page==(item<22504?4:5) &&
                move.Slot==existing.Range(item).Start,"inventory box and row");
        }
        existing.OnlyNew=true;
        Check(Inventory()==null,"no retrospective new loot");
        existing.OnlyNew=false;
        existing.SecondBox=4;
        Check(Inventory()==null,"invalid chest layout");
        Console.WriteLine("Inventory OK: manual chest only, own workshop, opt-in, no new-only, rows in tabs 4 and 5");
        ComparePlans();
        Console.WriteLine("Deposit checks OK (8160 inventory combinations plus routing and confirmation)");
    }

    // Reference from the first 0.7.3 build, independent of the fast path.
    private static DepositMove? Reference(Cell[] bags,SortedDictionary<int,Cell[]> pages,DepositRules rules,
        IReadOnlyDictionary<uint,int> limits)
    {
        DepositMove? best=null;
        int score=4;
        for(int i=0;i<bags.Length;i++)
        {
            var item=bags[i];
            if (!DepositPlan.Wanted(item,rules) || !limits.TryGetValue(item.Id,out int limit) ||
                limit is <1 or >999 || item.Count>limit) continue;
            int priority=rules.Tab(item.Id)==0?1:0;
            foreach(var (page,slots) in pages)
            {
                if (!rules.Allows(item.Id,page)) continue;
                for(int slot=0;slot<slots.Length;slot++)
                {
                    var dest=slots[slot];
                    if(dest!=default && (dest.Id!=item.Id || dest.Hq!=item.Hq || dest.Count<1 || dest.Count>=limit)) continue;
                    int candidate=priority+(dest==default?2:0);
                    if(candidate>=score) continue;
                    best=new(i,page,slot,item,dest,Math.Min(limit-dest.Count,item.Count));
                    score=candidate;
                    if(score==0) return best;
                }
            }
        }
        return best;
    }

    private static void ComparePlans()
    {
        var random=new Random(731);
        var ids=Catalog.Prices.Keys.ToArray();
        var limits=ids.ToDictionary(id=>id,_=>99);
        var rules=new DepositRules{Enabled=true};
        var bags=new Cell[140];
        var pages=new SortedDictionary<int,Cell[]>();
        Cell RandomCell()=>new(ids[random.Next(ids.Length)],random.Next(1,100),random.Next(2)==1);
        for(int pass=0;pass<1000;pass++)
        {
            foreach(var id in ids) rules.Tabs[id]=random.Next(-1,6);
            for(int i=0;i<bags.Length;i++) bags[i]=random.Next(4)==0?default:RandomCell();
            pages.Clear();
            for(int page=1;page<=5;page++)
            {
                if(random.Next(5)==0) continue;
                var slots=pages[page]=new Cell[50];
                for(int j=0;j<slots.Length;j++)
                    slots[j]=random.Next(8) switch {0=>default,1=>RandomCell(),_=>new(123,1)};
            }
            Check(Reference(bags,pages,rules,limits)==DepositPlan.Next(bags,pages,rules,limits),$"target selection {pass}");
        }
        Console.WriteLine("Deposit comparison OK (1000 seeded cases)");
        rules.Tabs.Clear();
        for(int i=0;i<bags.Length;i++) bags[i]=new(ids[i%8],20);
        for(int i=1;i<=5;i++) pages[i]=Enumerable.Repeat(new Cell(123,1),50).ToArray();
        pages[1][0]=default;
        pages[5][49]=new(ids[^1],95);
        void Sample(string label,Func<DepositMove?> read)
        {
            const int count=500;
            for(int i=0;i<100;i++) read();
            var start=System.Diagnostics.Stopwatch.GetTimestamp();
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<count;i++)
                if(read() is not {Page:5,Slot:49,Quantity:4,BagIndex:7}) throw new Exception("Deposit load case");
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            double us=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds/count;
            Console.WriteLine($"Deposit sample {label}: {us:F2} us, {bytes/(double)count:F1} B per plan");
        }
        for(int pass=1;pass<=3;pass++)
        {
            Sample($"original {pass}",()=>Reference(bags,pages,rules,limits));
            Sample($"current {pass}",()=>DepositPlan.Next(bags,pages,rules,limits));
        }
    }
}
