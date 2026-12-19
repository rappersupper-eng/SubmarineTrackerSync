using SubmarineTrackerSync;
internal static class MetricTests
{
    internal static void Run()
    {
        var meter=new CallbackMeter();
        meter.Add(1); meter.Add(3); meter.Close();
        if(meter.AverageMs!=2 || meter.MaxMs!=3) throw new Exception("timings");
        var alarm=new LoadAlarm();
        if(alarm.Update(89,0,0) || alarm.Update(0,95,0) || !alarm.Update(0,0,5) ||
            alarm.Update(90,99,10) || alarm.Update(0,0,1) || alarm.Active) throw new Exception("alarm");
        var n=new NetworkWindow();
        n.Start(0); n.Finish(200,200,false);
        n.Start(2000); n.Finish(2300,300,true);
        n.Start(3000); n.Finish(3100,100,true,false);
        if(n.Read(59999)!=new NetworkSample(3,2,2,250) || n.Read(60000)!=new NetworkSample(2,1,2,300) ||
            n.Read(64000)!=default) throw new Exception("rolling counters");
        Parallel.For(0,10000,i=>{n.Start(65000); n.Finish(65100,100,false);});
        if(n.Read(65500)!=new NetworkSample(10000,10000,0,100)) throw new Exception("parallel counters");
        var guard=new AutomationSafety();
        int calls=0;
        guard.OnFault=_=>calls++;
        guard.Begin(0,2,300); guard.Fail(SafetyFault.Verbindung); guard.Fail(SafetyFault.Truhe);
        if(calls!=1) throw new Exception("duplicate fault");
        for(int pass=0;pass<4;pass++)
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<500000;i++) { meter.Add(0.1); meter.Add(0.3); if(i%120==0) meter.Close(); }
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            double ns=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalNanoseconds/500000;
            if(pass==0) continue;
            Console.WriteLine($"Diagnostics sample {pass}: {ns:F2} ns/pair, {bytes} bytes");
            if(bytes!=0) throw new Exception("meter allocations");
        }
        Console.WriteLine("Diagnostics OK: windows, parallel access, faults, load alarm");
    }
}
