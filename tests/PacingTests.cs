using SubmarineTrackerSync;

internal static class PacingTests
{
    private static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidOperationException(reason);
    }
    internal static void Run()
    {
        Check(ServerPacing.Fixed(true,-1)==30 && ServerPacing.Fixed(true,401)==400,"Clamp");
        Check(ServerPacing.Fixed(false,100)==0,"Disabled");
        for(int ms=30;ms<=400;ms++)
        {
            var run=new AutomationSafety();
            Check(run.Begin(0,2,300,true,ms),"Start");
            Check(run.Reserve(ms-1,AutomationAction.Wechsel,true)==SafetyDecision.Wait,"Early");
            Check(run.Reserve(ms,AutomationAction.Wechsel,true)==SafetyDecision.Allow,"Ready");
            Check(run.Delay(ms)==2000+ms,"Interval");
            run.Lock("Notstopp");
            Check(run.Reserve(ms+1,AutomationAction.Bewegung,true)==SafetyDecision.Block,"Stop");
        }
        Check(AutomationSafety.IntervalMs(7,true,0)==7000 && AutomationSafety.IntervalMs(7,false,250)==7000 &&
            AutomationSafety.IntervalMs(2,true,12000)==10000,"Legacy interval, toggle and maximum");
        foreach(int configured in new[]{1,250,375,500,999,1000,2000,10000})
        {
            var fast=new AutomationSafety();
            int gap=Math.Max(250,configured)+100;
            Check(fast.Begin(0,2,300,true,100,configured) &&
                  fast.Reserve(100,AutomationAction.Eingang,true)==SafetyDecision.Allow &&
                  fast.Delay(100)==gap &&
                  fast.Reserve(99+gap,AutomationAction.HausBetreten,true)==SafetyDecision.Wait &&
                  fast.Reserve(100+gap,AutomationAction.HausBetreten,true)==SafetyDecision.Allow,"Door ms boundary");
        }
        Console.WriteLine("Gentle interval OK: legacy, toggle, 250 ms minimum and fixed delay");
        var s=new AutomationSafety();
        s.Begin(0,2,300,true,100);
        Check(s.Reserve(100,AutomationAction.Einlagerung,true)==SafetyDecision.Allow,"Transfer");
        s.TransferConfirmed(3600);
        Check(s.ExtraMs==1000 && s.Delay(3600)==1100,"Slow receipt");
        s.TransferConfirmed(3700);
        Check(s.ExtraMs==1000,"Duplicate receipt");
        Check(s.Reserve(4700,AutomationAction.Einlagerung,true)==SafetyDecision.Allow,"Next");
        s.TransferConfirmed(5700);
        Check(s.ExtraMs==500 && s.Delay(5700)==2100,"Preserve reserved gap");
        var t=new TeamPacing();
        t.Configure(true,100);
        t.Observe(1750);
        Check(t.DelayMs==600,"Slow HTTP");
        t.Observe(750);
        Check(t.DelayMs==350,"Recovery");
        t.Failure(1000,429,TimeSpan.FromSeconds(15));
        t.Failure(1500,503);
        Check(t.BlockedFor(2000)==14000 && t.BlockedFor(16000)==0,"Retry-After");
        t.Failure(20000,503);
        Check(t.BlockedFor(20000)==10000 && t.ExtraMs==2000,"Fallback");
        t.Failure(30000,0);
        Check(t.DelayMs==2100,"Error cap");
        t.Configure(false,400);
        t.Failure(40000,429,TimeSpan.FromSeconds(5));
        Check(t.DelayMs==0 && t.BlockedFor(40000)==5000,"Server hold when disabled");
        var worker=new TeamPacing();
        worker.Configure(true,400);
        using var cancel=new CancellationTokenSource();
        var pending=worker.WaitAsync(cancel.Token);
        cancel.Cancel();
        try { pending.GetAwaiter().GetResult(); throw new InvalidOperationException("Cancellation"); }
        catch(OperationCanceledException) {}
        worker.Failure(Environment.TickCount64,429,TimeSpan.FromSeconds(30));
        try { worker.WaitAsync(CancellationToken.None).GetAwaiter().GetResult(); throw new InvalidOperationException("Cooldown"); }
        catch(HttpRequestException) {}
        Console.WriteLine("Server pacing OK: 371 settings, delay recovery, cancellation and server holds");
        var gate=new AutomationSafety();
        gate.Begin(0,2,300,true,400);
        var http=new TeamPacing();
        http.Configure(true,100);
        for(int pass=0;pass<4;pass++)
        {
            const int count=500000;
            int blocked=0;
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<count;i++)
            {
                http.Observe((i&1)==0?1750:500);
                if(gate.Reserve(i%400,AutomationAction.Wechsel,true)==SafetyDecision.Wait &&
                    http.BlockedFor(i)==0 && http.DelayMs==((i&1)==0?600:350)) blocked++;
            }
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            double ns=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalNanoseconds/count;
            Check(blocked==count && gate.Count==0,"No early dispatch under load");
            if(pass==0) continue;
            Console.WriteLine($"Pacing pass {pass}: {ns:F2} ns/check, {bytes} bytes for {count} checks");
            Check(bytes==0,"Pacing wait path allocated");
        }
    }
}
