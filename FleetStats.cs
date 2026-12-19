namespace SubmarineTrackerSync;

public sealed class RouteEntry
{
    public ulong Company;
    public string Name="";
    public int Minutes;
    public long Gil;
    public long At;
    internal bool Valid=>Company!=0 && !string.IsNullOrWhiteSpace(Name) && Name.Length<=64 && Minutes is >0 and <=43200 && Gil is >=0 and <=99999999999;
}

internal readonly record struct FleetProfit(long Today,long Week,long Month,int Count)
{
    internal static FleetProfit Calculate(IEnumerable<Settlement> history,DateTimeOffset now,TimeZoneInfo zone)
    {
        var day=TimeZoneInfo.ConvertTime(now,zone).Date;
        var monday=day.AddDays(-(((int)day.DayOfWeek+6)%7));
        var first=new DateTime(day.Year,day.Month,1);
        long today=0,week=0,month=0;
        int n=0;
        foreach(var row in history)
        {
            if(row.ClosedAt<=0 || row.ClosedAt>now.ToUnixTimeSeconds() || row.Net<0 || row.Cost<0 || row.Gross-row.Cost!=row.Net) continue;
            var date=TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(row.ClosedAt),zone).Date;
            if(date==day) today+=row.Net;
            if(date>=monday) week+=row.Net;
            if(date>=first) { month+=row.Net; n++; }
        }
        return new(today,week,month,n);
    }

    internal static decimal Hourly(IEnumerable<RouteEntry> rows)
    {
        long minutes=0;
        decimal total=0;
        foreach(var row in rows)
            if(row.Valid) { minutes+=row.Minutes; total+=row.Gil; }
        return minutes==0?0:total*60/minutes;
    }

    internal static int? Trips(int stock,int consumption)=>stock>=0 && consumption>0 ? stock/consumption : null;
}
