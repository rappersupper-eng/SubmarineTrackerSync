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
    internal static string Key(uint id,bool hq=false)=>id.ToString(CultureInfo.InvariantCulture)+(hq?":HQ":"");
    internal static string Label(uint id,string? name)=>string.IsNullOrWhiteSpace(name)?$"Item #{id}":name;
}

internal sealed record StockPage(Dictionary<string,int> Items,long At,string Member,int Revision);
internal sealed record Capture(long At,Dictionary<int,Dictionary<string,int>> Pages);
internal sealed record StockCommand(string Action,ulong Fc,int Revision,object Data);
internal sealed class Stock
{
    public int Revision {get;set;}
    public long At {get;set;}
    public bool Complete {get;set;}
    public Dictionary<int,StockPage> Pages {get;set;}=new();
    public Dictionary<uint,int> Limits {get;set;}=new();

    internal bool Confirmed(long now)=>Complete && At>0 && now-At is >=-5 and <=86400 &&
        Pages.Count==5 && Enumerable.Range(1,5).All(i=>Pages.TryGetValue(i,out var p) && p.At==At &&
        p.Revision==Pages[1].Revision && p.Member==Pages[1].Member);
    internal int Count(uint id,bool hq=false)=>Pages.Values.Sum(p=>p.Items.GetValueOrDefault(Catalog.Key(id,hq)));
    internal int Material(uint id)=>Count(id)+Count(id,true);
    internal bool Low(uint id,long now)=>Confirmed(now) && Material(id)<Limits.GetValueOrDefault(id);
    internal long? Value(long now,Func<uint,int?> price)
    {
        if (!Confirmed(now)) return null;
        long total=0;
        foreach (var id in Catalog.Prices.Keys)
        {
            if (Count(id,true)>0) return null;
            if (Count(id)==0) continue;
            if (price(id) is not int unit || unit!=Catalog.Prices[id]) return null;
            total+=(long)Count(id)*unit;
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
            if (!stock.Confirmed(now)) continue;
            var below=stock.Low(id,now);
            if (below && low.TryGetValue(key,out var before) && !before) alerts.Add(key);
            low[key]=below;
        }
        return alerts;
    }
}
