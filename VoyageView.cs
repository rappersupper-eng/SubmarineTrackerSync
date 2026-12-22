namespace SubmarineTrackerSync;

internal enum Page { Home,Boats,Storage,Pay,Team,Admin,Overlay,Alerts,Settings,Automation,Statistics,Diagnostics,Plugins }

internal static class Voyages
{
    internal static string Key(ulong fc,Boat b)=>$"{fc}/{b.Id}/{b.Return}";
    internal static bool Update(Dictionary<string,long> seen,Dictionary<ulong,Group> fleet,long now)
    {
        var current=new HashSet<string>();
        var changed=false;
        foreach (var (fc,g) in fleet)
        foreach (var boat in g.Boats)
        {
            if (boat.Return<=now) continue;
            var key=Key(fc,boat);
            current.Add(key);
            changed|=seen.TryAdd(key,now);
        }
        foreach (var key in seen.Keys.Where(x=>!current.Contains(x)).ToArray()) changed|=seen.Remove(key);
        return changed;
    }

    internal static float? Progress(Dictionary<string,long> seen,ulong fc,Boat boat,long now)
    {
        if (boat.Return==0) return null;
        if (boat.Return<=now) return 1f;
        if (!seen.TryGetValue(Key(fc,boat),out var start) || start>=boat.Return) return null;
        return Math.Clamp((float)(now-start)/(boat.Return-start),0f,1f);
    }

    internal static bool Collected(Group g,Boat b)=>b.Collected(g.Pickups?.GetValueOrDefault(b.Id)?.At);
    internal static int Ready(Group g,long now)
    {
        int count=0;
        foreach (var boat in g.Boats)
            if (boat.Return>0 && boat.Return<=now && !Collected(g,boat)) count++;
        return count;
    }
    internal readonly record struct OverlaySummary(int Ready,int Companies,ulong First,ulong NextFc,Boat? Next)
    {
        internal string Title(string readyLabel,string nextLabel,string name,string time)
        {
            var title=Ready==0?"":Companies==1?$"{Ready} bereit · {readyLabel}":$"{Ready} bereit in {Companies} Gilden";
            if (Next!=null)
            {
                if (Ready==0) title=$"Nächste Rückkehr  ·  {nextLabel}";
                else
                {
                    title+=time==""?" · Nächste Rückkehr":" · Nächste";
                    if (time!="") title+=" in "+time;
                    if (Companies!=1 || First!=NextFc) title+=" · "+nextLabel;
                }
                if (name!="") title+=" · "+name;
                if (Ready==0 && time!="") title+=" · "+time;
            }
            return title==""?"U-Boote":title.Replace('#','＃');
        }
    }

    internal static OverlaySummary OverlayStatus(Dictionary<ulong,Group> team,long now)
    {
        int ready=0,companies=0;
        ulong first=0,nextFc=0;
        Boat? next=null;
        foreach (var (id,g) in team)
        {
            int count=Ready(g,now);
            if (count>0)
            {
                if (companies++==0) first=id;
                ready+=count;
            }
            var candidate=Next(g,now);
            if (candidate!=null && (next==null || candidate.Return<next.Return))
            {
                next=candidate;
                nextFc=id;
            }
        }
        return new(ready,companies,first,nextFc,next);
    }

    internal static Boat? Next(Group g,long now)
    {
        Boat? next=null;
        foreach (var boat in g.Boats)
            if (boat.Return>now && (next==null || boat.Return<next.Return) && !Collected(g,boat)) next=boat;
        return next;
    }
    internal static (long Amount,int Known) Summary(Dictionary<ulong,Group> team,Dictionary<ulong,Stock>? stocks,
        Dictionary<ulong,DepositRules> rules,long now,Func<uint,int?> price,Dictionary<ulong,long> values)
    {
        values.Clear();
        long total=0;
        if (stocks!=null)
        foreach (var id in team.Keys)
        {
            if (!stocks.TryGetValue(id,out var stock) || stock==null) continue;
            var scope=stock.Scope(rules.GetValueOrDefault(id));
            if (stock.Sale(scope,now,price).Value is not long value) continue;
            values[id]=value;
            total+=value;
        }
        return (total,values.Count);
    }
}

// A return is identified by its FC, boat and scheduled arrival, not the display name.
internal sealed class LoginArrivals
{
    internal bool Pending { get; private set; }
    internal bool Online { get; private set; }

    private bool wasInDuty;

    internal bool Transition(bool online, bool inDuty=false)
    {
        // Keep the pre-duty handled set intact until a fresh post-duty poll.
        bool refresh=online && (!Online || (wasInDuty && !inDuty));
        Online=online;
        wasInDuty=online && inDuty;
        Pending=online && (Pending || refresh);
        return refresh;
    }

    internal bool Observe(HashSet<string> handled, Dictionary<ulong,Group> fleet, long now,
        bool complete, bool inDuty, bool enabled, out bool changed)
    {
        changed=false;
        if (!Online || !complete || inDuty) return false;
        changed=UpdateHandled(handled,fleet,now,out var fresh);
        var open=Pending && enabled && fresh;
        Pending=false;
        return open;
    }

    internal static bool UpdateHandled(HashSet<string> handled, Dictionary<ulong,Group> fleet,
        long now, out bool fresh)
    {
        var ready=new HashSet<string>();
        foreach (var (fc,g) in fleet)
        foreach (var b in g.Boats)
            if (b.Return>0 && b.Return<=now && !Voyages.Collected(g,b))
                ready.Add(Voyages.Key(fc,b));
        fresh=!ready.IsSubsetOf(handled);
        if (ready.SetEquals(handled)) return false;
        handled.Clear();
        handled.UnionWith(ready);
        return true;
    }
}

internal sealed class StartupOverlay
{
    private bool finished;

    internal bool TryOpen(bool complete, bool inDuty, bool enabled)
    {
        if (finished || !complete || inDuty) return false;
        finished=true;
        return enabled;
    }
}
