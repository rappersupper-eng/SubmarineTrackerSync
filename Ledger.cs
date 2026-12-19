using System.Globalization;
namespace SubmarineTrackerSync;

internal sealed record CostPolicy(string Mode,long Value,int Revision)
{
    internal string Description=>Mode switch
    {
        "percent"=>$"{Value/100m:0.##} % (abgerundet)",
        "fixed"=>$"{Value:N0} Gil",
        _=>"aus"
    };
    internal static bool Parse(string mode,string text,out long value)
    {
        value=0;
        if (mode=="off") return true;
        if (mode=="fixed") return long.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value)
            && value is >=0 and <=99999999999;
        if (mode!="percent" || !decimal.TryParse(text.Replace(',','.'),NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out var rate) || rate is <0 or >100 || rate*100!=decimal.Truncate(rate*100)) return false;
        value=(long)(rate*100);
        return true;
    }
}
internal sealed record Receipt(long At,string By,string Name);
internal sealed record Allocation(string Name,long Amount);
internal sealed record PersonalShare(ulong Fc,int Revision,long ClosedAt,long Amount,Receipt? Payment);
internal sealed class Settlement
{
    public string? Error {get;set;}
    public string Fingerprint {get;set;}="";
    public int Revision {get;set;}
    public long Captured {get;set;}
    public long ClosedAt {get;set;}
    public string ByName {get;set;}="";
    public long? ClearedAt {get;set;}
    public string? ClearedBy {get;set;}
    public string? Reason {get;set;}
    public CostPolicy Policy {get;set;}=new("off",0,0);
    public long Gross {get;set;}
    public long Cost {get;set;}
    public long Net {get;set;}
    public Dictionary<uint,long> Counts {get;set;}=new();
    public Dictionary<uint,int> Prices {get;set;}=new();
    public Dictionary<string,Allocation> Shares {get;set;}=new();
    public Dictionary<string,Receipt> Payments {get;set;}=new();

    public int[]? LootPages {get;set;}
    internal bool Verified(Stock stock,long utc,Func<uint,int?> price)
    {
        if(Error!=null || Fingerprint.Length!=64 || Revision!=stock.Revision || Gross<=0 ||
            Cost<0 || Net<0 || Gross-Cost!=Net || Shares.Count==0 ||
            !Shares.Values.All(a=>a.Amount>=0) || Shares.Values.Sum(a=>a.Amount)!=Net) return false;
        if(LootPages==null)
            return Captured==stock.At && Gross==stock.Value(utc,price) &&
                Catalog.Prices.All(p=>Prices.GetValueOrDefault(p.Key)==p.Value && Counts.GetValueOrDefault(p.Key)==stock.Count(p.Key));
        if(LootPages.Length is <1 or >5) return false;
        Span<long> counts=stackalloc long[8];
        counts.Clear();
        int last=0;
        long oldest=long.MaxValue,total=0;
        foreach(int tab in LootPages)
        {
            if(tab<=last || tab>5 || !stock.Pages.TryGetValue(tab,out var page) || page.At<=0 ||
                page.At<utc-86400 || page.At>utc+5 || page.Revision<=0 || page.Revision>Revision ||
                string.IsNullOrEmpty(page.Member) || page.Items==null) return false;
            last=tab;
            oldest=Math.Min(oldest,page.At);
            foreach(uint id in Catalog.Prices.Keys)
            {
                if(page.Items.GetValueOrDefault(Catalog.Key(id,true))!=0) return false;
                int count=page.Items.GetValueOrDefault(Catalog.Key(id));
                if(count is <0 or >49950) return false;
                counts[(int)id-22500]+=count;
            }
        }
        foreach(var (id,unit) in Catalog.Prices)
        {
            long n=counts[(int)id-22500];
            if(Prices.GetValueOrDefault(id)!=unit || Counts.GetValueOrDefault(id)!=n || n>0 && price(id)!=unit) return false;
            total+=n*unit;
        }
        return Captured==oldest && Gross==total;
    }
}
internal sealed record Book(CostPolicy Policy,Settlement Preview,List<Settlement> History,int? Held);
internal sealed record Ledger(Dictionary<ulong,Book> Books,List<PersonalShare> Mine)
{
    internal long Due=>Mine.Where(x=>x.Payment==null).Sum(x=>x.Amount);
    internal long Paid=>Mine.Where(x=>x.Payment!=null).Sum(x=>x.Amount);
}
