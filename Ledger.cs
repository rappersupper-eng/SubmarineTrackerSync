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

    internal bool Verified(Stock stock,long utc,Func<uint,int?> price)=>
        Error==null && Fingerprint.Length==64 && Revision==stock.Revision && Captured==stock.At &&
        Gross>0 && Cost>=0 && Net>=0 && Gross==stock.Value(utc,price) && Gross-Cost==Net &&
        Shares.Count>0 && Shares.Values.All(a=>a.Amount>=0) && Shares.Values.Sum(a=>a.Amount)==Net &&
        Catalog.Prices.All(p=>Prices.GetValueOrDefault(p.Key)==p.Value && Counts.GetValueOrDefault(p.Key)==stock.Count(p.Key));
}
internal sealed record Book(CostPolicy Policy,Settlement Preview,List<Settlement> History,int? Held);
internal sealed record Ledger(Dictionary<ulong,Book> Books,List<PersonalShare> Mine)
{
    internal long Due=>Mine.Where(x=>x.Payment==null).Sum(x=>x.Amount);
    internal long Paid=>Mine.Where(x=>x.Payment!=null).Sum(x=>x.Amount);
}
