namespace SubmarineTrackerSync;

public sealed class DepositRules
{
    public bool Enabled;
    // 0 = automatic, 1..5 = fixed tab, -1 = leave in inventory.
    public Dictionary<uint,int> Tabs=new();
    internal int Tab(uint id)=>Enabled && Catalog.Prices.ContainsKey(id) ? Tabs.GetValueOrDefault(id) : -1;
    internal bool Allows(uint id,int page)=>page is >=1 and <=5 && (Tab(id)==0 || Tab(id)==page);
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
        IReadOnlyDictionary<uint,int> limits)
    {
        DepositMove? best=null;
        int score=4;
        // The first valid stack wins equal scores. Identical item + quality has the same destinations.
        Span<(uint Id,bool Hq)> seen=stackalloc (uint,bool)[16];
        int used=0;
        for(int i=0;i<bags.Length;i++)
        {
            var item=bags[i];
            if (!Wanted(item,rules) || !limits.TryGetValue(item.Id,out int limit) ||
                limit is <1 or >999 || item.Count>limit) continue;
            var key=(item.Id,item.Hq);
            if(seen[..used].Contains(key)) continue;
            if(used<seen.Length) seen[used++]=key;
            int tab=rules.Tab(item.Id);
            int priority=tab==0?1:0;
            if(priority>=score) continue;
            for(int page=tab==0?1:tab;page<=(tab==0?5:tab);page++)
            {
                if(!pages.TryGetValue(page,out var slots)) continue;
                for(int slot=0;slot<slots.Length;slot++)
                {
                    var dest=slots[slot];
                    if(dest!=default && (dest.Id!=item.Id || dest.Hq!=item.Hq || dest.Count<1 || dest.Count>=limit)) continue;
                    int candidate=priority+(dest==default?2:0);
                    if(candidate>=score) continue;
                    best=new(i,page,slot,item,dest,Math.Min(limit-dest.Count,item.Count));
                    score=candidate;
                    if(score==0) return best;
                    if(score==priority) break;
                }
            }
        }
        return best;
    }
}

internal sealed class DepositQueue
{
    private readonly Queue<(ulong Fc,ulong Cid)> remaining=new();
    internal int Count=>remaining.Count;
    internal void Clear()=>remaining.Clear();
    internal void Start(ulong first,bool multiple,Dictionary<ulong,Group> team,Dictionary<ulong,ulong> assignments,
        Dictionary<ulong,DepositRules> rules,long utc)
    {
        Clear();
        if(!multiple) return;
        foreach(var (fc,group) in team)
            if(fc!=first && assignments.TryGetValue(fc,out ulong cid) && cid!=0 &&
               rules.GetValueOrDefault(fc)?.Enabled==true && Voyages.Ready(group,utc)>0)
                remaining.Enqueue((fc,cid));
    }
    internal bool Take(out (ulong Fc,ulong Cid) next)=>remaining.TryDequeue(out next);
}
