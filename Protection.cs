using System.Numerics;

namespace SubmarineTrackerSync;

internal sealed class WalkProgress
{
    private Vector3 anchor;
    private long since;
    private bool initialized;
    internal bool Stalled(long now,Vector3 position)
    {
        if(!initialized || Vector3.DistanceSquared(anchor,position)>=0.25f)
        {
            initialized=true;
            since=now;
            anchor=position;
        }
        return now<since || now-since>=8000;
    }
}

internal sealed class LootGuard
{
    private readonly Dictionary<(uint,bool),int> original=new();
    private readonly Dictionary<(uint,bool),int> remaining=new();
    private static void Count(Cell[] bags,Dictionary<(uint,bool),int> totals)
    {
        foreach(var c in bags)
            if(Catalog.Prices.ContainsKey(c.Id))
                totals[(c.Id,c.Hq)]=checked(totals.GetValueOrDefault((c.Id,c.Hq))+c.Count);
    }
    internal LootGuard(Cell[] before)=>Count(before,original);
    private bool ready;
    internal bool Capture(Cell[] after,DepositRules? rules=null)
    {
        if(ready) return false;
        remaining.Clear();
        Count(after,remaining);
        foreach(var (key,count) in original)
        {
            if(remaining.GetValueOrDefault(key)<count) return false;
            remaining[key]-=count;
        }
        if(rules!=null)
            foreach(var (id,minimum) in rules.Keep)
                foreach(bool hq in new[]{false,true})
                {
                    var key=(id,hq);
                    remaining[key]=Math.Max(0,remaining.GetValueOrDefault(key)-Math.Max(0,minimum-original.GetValueOrDefault(key)));
                }
        ready=true;
        return true;
    }
    internal int Available(Cell c)=>ready?remaining.GetValueOrDefault((c.Id,c.Hq)):0;
    internal bool Confirm(DepositMove move)
    {
        if(move.Quantity<=0 || move.Quantity>Available(move.Source)) return false;
        remaining[(move.Source.Id,move.Source.Hq)]-=move.Quantity;
        return true;
    }
}

internal sealed class LeaseWindow
{
    // A target selection is local. Never release an interrupted external operation early.
    private bool dispatched,handoff;
    // Confirmed quiet checkpoint after travel and walking, before dispatch to AutoRetainer.
    internal void AtPanel(bool idle)
    {
        if(idle && !handoff) dispatched=false;
    }
    internal void Record(AutomationAction action)
    {
        if(action!=AutomationAction.Zielwahl) dispatched=true;
        if(action is AutomationAction.Werkstattpult or AutomationAction.Testpult or AutomationAction.Testtruhe
            or AutomationAction.Gildentruhe or AutomationAction.Einlagerung or AutomationAction.Fachwechsel
            or AutomationAction.TruheSchließen) handoff=true;
    }
    internal bool CanRelease(bool completed)=>completed || !dispatched;
    internal static bool OccupiedBeforeStart(string status,long deadline,int actions)=>
        status=="busy" && deadline==0 && actions==0;
    internal long RenewAt {get;private set;}
    internal long Deadline {get;private set;}
    internal bool Valid(long now)=>now>=0 && now<Deadline;
    internal bool Accept(long sent,long now)
    {
        if(now<sent || now-sent>=30000 || Deadline!=0 && !Valid(now)) return false;
        RenewAt=sent+50000;
        Deadline=sent+110000;
        return true;
    }
}

// An inventory container may remain loaded even if the player never visited the tab.
internal sealed class VisitEvidence
{
    private readonly string?[] confirmed=new string?[6];
    private int selected;
    private string? sample;
    private long since,last;

    internal void Clear()
    {
        Array.Clear(confirmed);
        selected=0;
        sample=null;
    }

    internal void Observe(int page,string? signature,int active,long now)
    {
        if(confirmed[page]!=signature) confirmed[page]=null;
        if(page!=active) return;
        if(selected!=page || sample!=signature || now<last || now-last>800)
        {
            selected=page;
            sample=signature;
            since=now;
        }
        else if(now-since>=1600) confirmed[page]=signature;
        last=now;
    }
    internal void Interrupt()
    {
        selected=0;
        sample=null;
    }
    internal bool Trusted(int page)=>confirmed[page]!=null;
}
