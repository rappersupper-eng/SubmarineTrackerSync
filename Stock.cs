using System.Globalization;

namespace SubmarineTrackerSync;

internal static class Catalog
{
    internal static readonly Dictionary<uint,int> Prices=new()
    {
        [22503]=13000,[22507]=34500,[22500]=8000,[22504]=27000,
        [22501]=9000,[22505]=28500,[22502]=10000,[22506]=30000
    };
    internal static readonly uint[] Materials=[10155,10373];
    internal static bool Tracked(uint id)=>Prices.ContainsKey(id)||Materials.Contains(id);
    private static readonly Dictionary<uint,(string Normal,string High)> Keys=Prices.Keys.Concat(Materials)
        .ToDictionary(id=>id,id=>(Format(id,false),Format(id,true)));
    private static string Format(uint id,bool hq)=>id.ToString(CultureInfo.InvariantCulture)+(hq?":HQ":"");
    internal static string Key(uint id,bool hq=false)=>Keys.TryGetValue(id,out var keys)
        ? (hq?keys.High:keys.Normal) : Format(id,hq);
    internal static string Label(uint id,string? name)=>string.IsNullOrWhiteSpace(name)?$"Item #{id}":name;
}

internal sealed record StockPage(Dictionary<string,int> Items,long At,string Member,int Revision);
internal sealed record Capture(long At,Dictionary<int,Dictionary<string,int>> Pages,Dictionary<int,string> Evidence,int Rank=0);

// A manual check is only valid for the exact contents in this chest session.
internal sealed class PageChecks
{
    private readonly Dictionary<int,string> manual=new();
    private readonly Dictionary<int,string> seen=new();
    internal void Clear() { manual.Clear(); seen.Clear(); }
    internal void Observe(int page,string? signature)
    {
        if (signature==null || seen.GetValueOrDefault(page)!=signature) manual.Remove(page);
        if (signature==null) seen.Remove(page);
        else seen[page]=signature;
    }
    internal void Confirm(int page)
    {
        if (seen.TryGetValue(page,out var signature)) manual[page]=signature;
    }
    internal string? Evidence(int page,bool tracked,bool automatic)=>
        !seen.ContainsKey(page)?null:manual.ContainsKey(page)?"manual":automatic && tracked?"items":null;
}
internal sealed record StockCommand(string Action,ulong Fc,int Revision,object Data);
internal sealed class Stock
{
    public int Revision {get;set;}
    public long At {get;set;}
    public int PageCount {get;set;}=5;
    public int ManualPages {get;set;}
    public int DetectedPages {get;set;}
    public TeamLayout? TeamLayout {get;set;}
    public int LayoutVersion {get;set;}
    public int[]? TeamPages {get;set;}
    internal int[]? Scope(DepositRules? rules)=>TeamLayout!=null ? (TeamPages??[]) : rules!=null?rules.BillingPages(PageCount):
        PageCount==5?null:DepositRules.OpenPages(PageCount);
    internal bool MaterialsConfirmed(long now)
    {
        if (PageCount==5) return Confirmed(now);
        if (PageCount is not (1 or 3 or 4) || At<=0 || now-At is <-5 or >86400 ||
            !Pages.TryGetValue(1,out var first) || string.IsNullOrEmpty(first?.Member) ||
            first.Revision<=0 || first.Revision>Revision) return false;
        for(int i=1;i<=PageCount;i++)
            if (!Pages.TryGetValue(i,out var p) || p?.Items==null || p.At!=At ||
                p.Member!=first.Member || p.Revision!=first.Revision) return false;
        return true;
    }
    public bool Complete {get;set;}
    public Stock? LastFull {get;set;}
    internal Stock? DisplayStock(long now)
    {
        if (PageCount!=5) return At<=now+5 && MaterialsConfirmed(At)?this:null;
        var candidate=Complete?this:LastFull;
        return candidate!=null && candidate.At<=now+5 && candidate.Confirmed(candidate.At)?candidate:null;
    }
    public Dictionary<int,StockPage> Pages {get;set;}=new();
    public Dictionary<uint,int> Limits {get;set;}=new();

    internal bool Confirmed(long now)
    {
        if (!Complete || At<=0 || now-At is <-5 or >86400 || Pages.Count!=5 ||
            !Pages.TryGetValue(1,out var first) || first.At!=At || string.IsNullOrEmpty(first.Member) || first.Revision<=0) return false;
        for (int i=2;i<=5;i++)
            if (!Pages.TryGetValue(i,out var p) || p.At!=At || p.Revision!=first.Revision || p.Member!=first.Member) return false;
        return true;
    }
    internal int Count(uint id,bool hq=false,int[]? scope=null)
    {
        var key=Catalog.Key(id,hq);
        int total=0;
        if (scope!=null)
        {
            foreach (int i in scope) total=checked(total+Pages[i].Items.GetValueOrDefault(key));
            return total;
        }
        foreach (var page in Pages.Values) total=checked(total+page.Items.GetValueOrDefault(key));
        return total;
    }
    internal int Material(uint id)
    {
        int total=0;
        for(int i=1;i<=PageCount;i++)
            if(Pages.TryGetValue(i,out var page)) total+=page.Items.GetValueOrDefault(Catalog.Key(id))+page.Items.GetValueOrDefault(Catalog.Key(id,true));
        return total;
    }
    internal bool Low(uint id,long now)=>Limits.TryGetValue(id,out var minimum) && minimum>0 && MaterialsConfirmed(now) && Material(id)<minimum;
    // A missing rule uses the original joint capture. An empty selection has no known value.
    internal (long Oldest,long? Value) Sale(int[]? scope,long now,Func<uint,int?> price)
    {
        if (scope==null) return Confirmed(now)?(At,Value(now,price)):default;
        if (scope.Length is <1 or >5) return default;
        long oldest=long.MaxValue;
        int previous=0;
        bool verified=true;
        Span<int> counts=stackalloc int[8];
        counts.Clear();
        foreach (int tab in scope)
        {
            if (tab<=previous || tab>5 || !Pages.TryGetValue(tab,out var page) || page?.Items==null ||
                page.At<=0 || page.At<now-86400 || page.At>now+5 || page.Revision<=0 ||
                page.Revision>Revision || string.IsNullOrEmpty(page.Member)) return default;
            previous=tab;
            oldest=Math.Min(oldest,page.At);
            foreach (uint id in Catalog.Prices.Keys)
            {
                int n=page.Items.GetValueOrDefault(Catalog.Key(id));
                int hq=page.Items.GetValueOrDefault(Catalog.Key(id,true));
                if (n is <0 or >49950 || hq is <0 or >49950) return default;
                if (hq!=0) verified=false;
                counts[(int)id-22500]+=n;
            }
        }
        long total=0;
        foreach (var (id,unit) in Catalog.Prices)
        {
            int n=counts[(int)id-22500];
            if (n>0 && price(id)!=unit) verified=false;
            total+=(long)n*unit;
        }
        return (oldest,verified?total:null);
    }
    internal long? Value(long now,Func<uint,int?> price)
    {
        if (!Confirmed(now)) return null;
        long total=0;
        foreach (var id in Catalog.Prices.Keys)
        {
            if (Count(id,true)>0) return null;
            var count=Count(id);
            if (count==0) continue;
            if (price(id) is not int unit || unit!=Catalog.Prices[id]) return null;
            total+=(long)count*unit;
        }
        return total;
    }
}

internal sealed class MaterialAlerts
{
    private readonly Dictionary<(ulong,uint),bool> low=new();
    internal void Reset()=>low.Clear();
    internal List<(ulong Fc,uint Id)> Update(Dictionary<ulong,Stock> stocks,long now)
    {
        List<(ulong,uint)> alerts=new();
        foreach (var key in low.Keys.Where(k=>!stocks.ContainsKey(k.Item1)).ToArray()) low.Remove(key);
        foreach (var (fc,stock) in stocks)
        foreach (var id in Catalog.Materials)
        {
            var key=(fc,id);
            if (stock.Limits.GetValueOrDefault(id)==0) { low[key]=false; continue; }
            if (!stock.MaterialsConfirmed(now)) continue;
            var below=stock.Material(id)<stock.Limits[id];
            if (below && low.TryGetValue(key,out var before) && !before) alerts.Add(key);
            low[key]=below;
        }
        return alerts;
    }
}
