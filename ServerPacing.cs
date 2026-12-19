namespace SubmarineTrackerSync;

// Deterministic feedback. A new measurement cannot reduce an already reserved pause.
internal static class ServerPacing
{
    internal const int MinMs=30,MaxMs=400,DefaultMs=100,MaxExtraMs=2000;
    internal static int Fixed(bool enabled,int ms)=>enabled?Math.Clamp(ms,MinMs,MaxMs):0;

    internal static int Adjust(int previous,long elapsed,int threshold)
    {
        if(elapsed>threshold)
            return Math.Max(previous,(int)Math.Min(MaxExtraMs,(elapsed-threshold+1)/2));
        return previous/2;
    }
}

// All HTTP responses are serialized. Settings may be updated from the framework thread.
internal sealed class TeamPacing
{
    internal NetworkWindow Network {get;}=new();
    private volatile int extra,last;
    private long blockedUntil;
    private volatile int fixedMs;
    internal int FixedMs=>fixedMs;
    internal int ExtraMs=>extra;
    internal int LastMs=>last;
    internal long BlockedFor(long now)=>Math.Max(0,Interlocked.Read(ref blockedUntil)-now);

    internal void Configure(bool enabled,int ms)
    {
        fixedMs=ServerPacing.Fixed(enabled,ms);
        if(!enabled) extra=0;
    }
    internal int DelayMs=>FixedMs==0?0:FixedMs+extra;
    internal void Observe(long elapsed)
    {
        last=(int)Math.Clamp(elapsed,0L,int.MaxValue);
        if(FixedMs!=0) extra=ServerPacing.Adjust(extra,last,750);
    }
    internal void Failure(long now,int status,TimeSpan? retryAfter=null)
    {
        if(status!=0 && status!=429 && status<500) return;
        if(FixedMs!=0) extra=Math.Min(ServerPacing.MaxExtraMs,Math.Max(500,2*extra));
        if(status is not (429 or 503)) return;
        long wait=Math.Max(0,(long)Math.Ceiling(retryAfter?.TotalMilliseconds??0));
        if(wait==0 && FixedMs!=0) wait=10000;
        if(wait>0) Interlocked.Exchange(ref blockedUntil,Math.Max(Interlocked.Read(ref blockedUntil),now+wait));
    }
    internal async Task WaitAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Never queue a user-initiated write across a server-imposed cooldown.
        if(BlockedFor(Environment.TickCount64)>0)
            throw new HttpRequestException("Teamserver fordert eine Pause an.");
        int delay=DelayMs;
        if(delay>0) await Task.Delay(delay,token).ConfigureAwait(false);
    }
}
