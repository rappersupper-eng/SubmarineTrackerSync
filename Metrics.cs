namespace SubmarineTrackerSync;

internal readonly record struct NetworkSample(int Requests,int Replies,int Errors,double AverageMs);
internal sealed class NetworkWindow
{
    private struct Bucket
    {
        internal long Second,Millis;
        internal int Sent,Replies,Errors;
    }
    private readonly Bucket[] slots=new Bucket[60];
    private ref Bucket At(long now)
    {
        long second=now/1000;
        ref var slot=ref slots[(int)(second%60)];
        if(slot.Second!=second) slot=new(){Second=second};
        return ref slot;
    }
    internal void Start(long now) { lock(slots) At(now).Sent++; }
    internal void Finish(long now,long elapsed,bool error,bool response=true)
    {
        lock(slots)
        {
            ref var b=ref At(now);
            if(error) b.Errors++;
            if(response) { b.Replies++; b.Millis+=Math.Max(0,elapsed); }
        }
    }
    internal NetworkSample Read(long now)
    {
        int sent=0,errors=0,replies=0;
        long ms=0;
        lock(slots)
            foreach(var b in slots)
                if(now/1000-b.Second is >=0 and <60)
                { sent+=b.Sent; replies+=b.Replies; ms+=b.Millis; errors+=b.Errors; }
        return new(sent,replies,errors,replies==0?0:ms/(double)replies);
    }
}

internal sealed class CallbackMeter
{
    private double sum,peak;
    private int count;
    internal double AverageMs {get;private set;}
    internal double MaxMs {get;private set;}
    internal void Add(double milliseconds)
    {
        count++;
        sum+=milliseconds;
        peak=Math.Max(peak,milliseconds);
    }
    internal void Close()
    {
        AverageMs=count>0?sum/count:0;
        MaxMs=peak;
        count=0;
        sum=peak=0;
    }
}

internal sealed class LoadAlarm
{
    private int consecutive;
    internal bool Active=>consecutive>=3;
    internal bool Update(double cpu,double memory,double combinedMs)
    {
        bool before=Active;
        consecutive=cpu>=85 || memory>=90 || combinedMs>=4 ? Math.Min(3,consecutive+1):0;
        return !before && Active;
    }
}
