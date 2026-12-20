namespace SubmarineTrackerSync;

// Only placement fields cross the team boundary. Never serialize a DepositRules instance to the server.
internal sealed record TeamLayout(bool UseRows,int FirstBox,int SecondBox,int Overflow,
    Dictionary<uint,int> Tabs,int[] Boundaries,int LastRow,uint[] RowOrder)
{
    internal static TeamLayout From(DepositRules r)=>new(r.UseRows,r.FirstBox,r.SecondBox,r.Overflow,
        new(r.Tabs),[..r.Boundaries],r.LastRow,[..r.RowOrder]);

    internal DepositRules Create(int capacity)=>new()
    {
        Capacity=capacity,UseRows=UseRows,FirstBox=FirstBox,SecondBox=SecondBox,Overflow=Overflow,
        Tabs=new(Tabs),Boundaries=[..Boundaries],LastRow=LastRow,RowOrder=[..RowOrder]
    };
}

public sealed class DepositRules
{
    public bool Enabled;
    public bool OnlyNew;
    public Dictionary<uint,int> Keep=new();
    public int[] Boundaries=[2,4,7];
    // Separate field keeps the three existing boundaries and old FC layouts intact.
    public int LastRow=10;
    internal void SetLastRow(int value)
    {
        LastRow=Math.Clamp(value,4,10);
        for(int i=2,limit=LastRow-1;i>=0;i--)
        {
            Boundaries[i]=Math.Clamp(Boundaries[i],i+1,limit);
            limit=Boundaries[i]-1;
        }
    }
    internal bool Reserved(int row)=>UseRows && row>=LastRow;
    public int Overflow;
    internal bool OverflowAllowed(uint id,int page)=>UseRows && Overflow>0 && page==Overflow &&
        Tabs.GetValueOrDefault(id)==0 && Tab(id)>0 && page!=Tab(id);
    internal bool ValidRows()=>Boundaries is {Length:3} && Boundaries[0]>=1 &&
        Boundaries[0]<Boundaries[1] && Boundaries[1]<Boundaries[2] && Boundaries[2]<LastRow && LastRow<=10;
    // 0 = automatic, 1..5 = fixed tab, -1 = leave in inventory.
    public Dictionary<uint,int> Tabs=new();
    // Existing FCs keep the free placement mode until they opt into rows.
    public bool UseRows;
    public int FirstBox=1, SecondBox; // 0 = shared box
    public uint[] RowOrder=DefaultOrder();
    internal static uint[] DefaultOrder()=>[22503,22500,22501,22502];

    // Immutable lookup for the 32 possible page sets. Recompute the mask on every settings change.
    private static readonly int[][] PageSets=Enumerable.Range(0,32)
        .Select(bits=>Enumerable.Range(1,5).Where(i=>(bits&(1<<(i-1)))!=0).ToArray()).ToArray();

    // Billing follows possible destinations, independently of the movement opt-in.
    // Runtime value comes from team stock, never from character permissions.
    internal int Capacity=5;
    internal DepositRules? Personal;
    internal int LayoutVersion;
    internal void ApplyPersonal(DepositRules local)
    {
        Personal=local;
        Enabled=local.Enabled;
        OnlyNew=local.OnlyNew;
        Keep=local.Keep;
    }
    internal static int[] OpenPages(int n)=>n is 1 or 3 or 4 or 5?PageSets[(1<<n)-1]:[];
    internal int[] BillingPages(int? available=null)
    {
        int count=available??Capacity;
        if(!ValidLayout(count)) return [];
        int mask=0;
        foreach(uint id in Catalog.Prices.Keys)
        {
            int tab=Tabs.GetValueOrDefault(id);
            if(tab is <-1 or >5) return [];
            if(tab==-1) continue;
            if(tab==0 && UseRows)
            {
                tab=id>=22504 && SecondBox!=0?SecondBox:FirstBox;
                if(Overflow>0) mask|=1<<Overflow;
            }
            mask|=tab==0?(1<<(count+1))-2:1<<tab;
        }
        return PageSets[mask>>1];
    }

    internal bool ValidLayout()=>ValidLayout(Capacity);
    private bool ValidLayout(int count)
    {
        if(Keep==null || Tabs==null || count is not (1 or 3 or 4 or 5)) return false;
        foreach(uint id in Catalog.Prices.Keys)
            if(Tabs.GetValueOrDefault(id) is int tab && (tab< -1 || tab>count)) return false;
        if(UseRows && (FirstBox>count || SecondBox>count || Overflow>count)) return false;
        foreach(var n in Keep.Values) if(n is <0 or >9999) return false;
        if(!UseRows) return true;
        if(!ValidRows() || Overflow is <0 or >5 || Overflow!=0 && (Overflow==FirstBox || Overflow==SecondBox)) return false;
        if(FirstBox is <1 or >5 || SecondBox is <0 or >5 || SecondBox==FirstBox || RowOrder is not {Length:4}) return false;
        int seen=0;
        foreach(uint id in RowOrder)
        {
            if(id is <22500 or >22503) return false;
            seen|=1<<(int)(id-22500);
        }
        if(seen!=15) return false;
        foreach(uint id in Catalog.Prices.Keys)
        {
            int tab=Tabs.GetValueOrDefault(id);
            if(tab!=-1 && tab!=0 && tab!=FirstBox && tab!=SecondBox) return false;
        }
        return true;
    }

    internal int Tab(uint id)
    {
        if(!Enabled || Personal?.Tabs.GetValueOrDefault(id)==-1 || !Catalog.Prices.ContainsKey(id)) return -1;
        int tab=Tabs.GetValueOrDefault(id);
        if(!UseRows || tab!=0) return tab;
        return id>=22504 && SecondBox!=0?SecondBox:FirstBox;
    }

    // Zero-based row boundaries. In shared boxes silver gets the odd row.
    internal int RowStart(int area)=>area==0?0:Boundaries[area-1];
    internal int RowEnd(int area)=>area==3?LastRow:Boundaries[area];
    internal int GoldStart(int area)=>(RowStart(area)+RowEnd(area)+1)/2;
    internal (int Start,int End) Range(uint id)
    {
        if(id is <22500 or >22507) return (0,0);
        bool gold=id>=22504;
        int area=Array.IndexOf(RowOrder,gold?id-4:id);
        if(area<0) return (0,0);
        int start=RowStart(area),end=RowEnd(area);
        if(SecondBox==0)
        {
            if(gold) start=GoldStart(area);
            else end=GoldStart(area);
        }
        return (5*start,5*end);
    }
    internal bool Allows(uint id,int page)=>page is >=1 and <=5 && (Tab(id)==0 || Tab(id)==page || OverflowAllowed(id,page));
}

internal readonly record struct Cell(uint Id,int Count,bool Hq=false);
internal readonly record struct DepositMove(int BagIndex,int Page,int Slot,Cell Source,Cell Target,int Quantity)
{
    internal bool Confirmed(Cell source,Cell target)=>
        source==(Source.Count==Quantity?default:Source with {Count=Source.Count-Quantity}) &&
        target==(Source with {Count=Target.Count+Quantity});
}

internal enum ReceiptState { Waiting, Stable, Reverted }

internal sealed class DepositReceipt(DepositMove move)
{
    internal DepositMove Move=>move;
    private long? matchedAt;
    internal bool AmountSent {get;private set;}
    internal static bool OwnedDialog(ushort chest,ushort parent,ushort host,ushort blocked,bool openedWithMove)=>
        chest!=0 && (parent==chest || host==chest || blocked==chest ||
            (openedWithMove && parent==0 && host==0 && blocked==0));
    internal bool AllowsAmount(uint min,uint max,uint initial,int shown,Cell source,Cell target)=>
        !AmountSent && !matchedAt.HasValue && source==move.Source && target==move.Target &&
        move.Quantity>0 && move.Quantity<=source.Count && min==1 &&
        (max==source.Count || max==move.Quantity) && move.Quantity<=max &&
        initial>=min && initial<=max && shown==initial;
    internal void MarkAmountSent()=>AmountSent=true;
    internal ReceiptState Observe(long now,Cell source,Cell target)
    {
        if(!move.Confirmed(source,target))
            return matchedAt.HasValue ? ReceiptState.Reverted : ReceiptState.Waiting;
        matchedAt??=now;
        return now-matchedAt.Value>=450 ? ReceiptState.Stable : ReceiptState.Waiting;
    }
}

internal static class DepositPlan
{
    internal static bool Wanted(Cell cell,DepositRules rules)=>cell.Count>0 && rules.Tab(cell.Id) is >=0 and <=5;

    // Consider partial stacks across all allowed tabs before consuming an empty slot.
    // For equal choices, reserve scarce space for fixed-tab items first.
    internal static DepositMove? Next(Cell[] bags,SortedDictionary<int,Cell[]> pages,DepositRules rules,
        IReadOnlyDictionary<uint,int> limits,LootGuard? loot=null)
    {
        if(rules.OnlyNew && loot==null) return null;
        if(!rules.ValidLayout()) return null;
        DepositMove? best=null;
        int score=8;
        // The first valid stack wins equal scores. Identical item + quality has the same destinations.
        Span<(uint Id,bool Hq)> seen=stackalloc (uint,bool)[16];
        int used=0;
        for(int i=0;i<bags.Length;i++)
        {
            var item=bags[i];
            if (!Wanted(item,rules) || !limits.TryGetValue(item.Id,out int limit) ||
                limit is <1 or >999 || item.Count>limit) continue;
            var key=(item.Id,item.Hq);
            // The client moves a whole stack or fills the target. Never assume a quantity selector.
            if(loot!=null && loot.Available(item)<item.Count) continue;
            if(rules.Keep.GetValueOrDefault(item.Id)>0 && loot==null) continue;
            if(loot==null && seen[..used].Contains(key)) continue;
            if(used<seen.Length) seen[used++]=key;
            int tab=rules.Tab(item.Id);
            int priority=tab==0?1:0;
            if(priority>=score) continue;
            for(int n=0;n<(tab==0?rules.Capacity:rules.OverflowAllowed(item.Id,rules.Overflow)?2:1);n++)
            {
                int page=tab==0?n+1:n==0?tab:rules.Overflow;
                int penalty=page==rules.Overflow && rules.UseRows?4:0;
                if(penalty!=0 && !pages.ContainsKey(tab)) continue;
                if(!pages.TryGetValue(page,out var slots)) continue;
                if(rules.UseRows && slots.Length!=50) continue;
                var (start,end)=rules.UseRows?rules.Range(item.Id):(0,slots.Length);
                int adjacent=-1;
                // Keep adjacent stacks inside the current variant range.
                for(int slot=start;slot<end;slot++)
                {
                    var dest=slots[slot];
                    if(rules.UseRows && dest.Id==item.Id && dest.Hq==item.Hq &&
                       slot+1<end && slots[slot+1]==default && adjacent<0) adjacent=slot+1;
                    if(dest!=default && (dest.Id!=item.Id || dest.Hq!=item.Hq || dest.Count<1 || dest.Count>=limit)) continue;
                    int candidate=priority+penalty+(dest==default?2:0);
                    if(candidate>=score) continue;
                    best=new(i,page,slot,item,dest,Math.Min(limit-dest.Count,item.Count));
                    score=candidate;
                    if(score==0) return best;
                    if(score==priority) break;
                }
                if(adjacent>=0 && best is {Target.Count:0} empty && empty.BagIndex==i && empty.Page==page &&
                   adjacent/5==empty.Slot/5)
                    best=empty with {Slot=adjacent};
            }
        }
        return best;
    }
}

// A start exists only on the frame in which the FC-specific overlay button was pressed.
internal readonly record struct OverlayOrder(ulong Fc,ulong Character,bool Vessels,bool Deposit)
{
    internal static OverlayOrder? InventoryClick(bool clicked,ulong fc,ulong character,DepositRules? rules,
        bool localWorkshop,bool busy,bool locked,bool simulation)
    {
        if(!clicked || fc==0 || character==0 || !localWorkshop || busy || locked || simulation ||
            rules is not {Enabled:true,OnlyNew:false} || !rules.ValidLayout()) return null;
        return new(fc,character,false,true);
    }
    internal static OverlayOrder? FromClick(bool clicked,ulong fc,ulong character,int mode,
        bool storageEnabled,bool layoutValid,bool ready,bool busy,bool locked,bool simulation)
    {
        if(!clicked || fc==0 || character==0 || !ready || busy || locked || simulation ||
            mode is <0 or >2) return null;
        bool deposit=mode==0 && storageEnabled;
        if(deposit && !layoutValid) return null;
        return new OverlayOrder(fc,character,mode!=2,deposit);
    }
}
