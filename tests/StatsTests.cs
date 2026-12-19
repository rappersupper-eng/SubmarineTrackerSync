using SubmarineTrackerSync;
internal static class StatsTests
{
    internal static void Run()
    {
        var now=new DateTimeOffset(2026,1,1,12,0,0,TimeSpan.Zero);
        Settlement Row(int days)=>new(){ClosedAt=now.AddDays(days).ToUnixTimeSeconds(),Gross=150,Net=100,Cost=50};
        var result=FleetProfit.Calculate([Row(-4),Row(-3),Row(-1),Row(0),Row(1)],now,TimeZoneInfo.Utc);
        if(result!=new FleetProfit(100,300,100,1)) throw new Exception("profit calendar boundary");
        if(FleetProfit.Trips(99,10)!=9 || FleetProfit.Trips(99,0)!=null) throw new Exception("range");
        RouteEntry Entry(int duration,long gil)=>new(){Name="A",Company=1,Minutes=duration,Gil=gil};
        if(FleetProfit.Hourly([Entry(60,300),Entry(120,600),Entry(0,1000),Entry(120,0)])!=180)
            throw new Exception("weighted route yield");
        Console.WriteLine("Fleet stats OK: calendar, net, range, weighted yield");
    }
}
