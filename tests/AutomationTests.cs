using SubmarineTrackerSync;

internal sealed class AutomationTests : IAutomationRead
{
    private readonly Dictionary<string,bool?> loaded=new();
    private readonly HashSet<string> flags=new(){"MappingTheRealm.IsReady"};
    private string? broken;
    private int calls;
    public bool? Loaded(string plugin)
    {
        if (broken==plugin) throw new InvalidOperationException();
        return loaded.TryGetValue(plugin,out var value)?value:true;
    }
    public bool Flag(string channel)
    {
        calls++;
        if (broken==channel) throw new InvalidOperationException();
        return flags.Contains(channel);
    }
    private bool compatible=true;
    public bool NavigationAvailable() { calls++; return compatible; }
    public bool GroundReady()=>Flag("MappingTheRealm.IsReady");
    public List<ulong> RegisteredCharacters()
    {
        calls++;
        if (broken==AutomationChecks.Characters) throw new InvalidOperationException();
        return [234];
    }
    internal static void Run()
    {
        static void Assert(bool value,string name)
        {
            if (!value) throw new Exception("Automation: "+name);
        }
        var mock=new AutomationTests();
        AutomationReport Read(ulong character=234)=>AutomationChecks.Read(mock,character);
        Assert(!Read(0).Ready && mock.calls==0,"no IPC while logged out");
        var only=AutomationChecks.Read(mock,234,false);
        Assert(mock.calls==0 && !only.Ready && only.Links.All(l=>l.State==LinkState.Installed),"inventory without IPC");
        Assert(only.Links.Select(l=>l.Name).SequenceEqual(PluginSource.All.Select(x=>x.Name)),"plugin names");
        Assert(PluginSource.All.Length==4 && PluginSource.All[0] is { Name:"SubmarineTracker", SearchName:"Submarine Tracker", Repository:null },"official tracker");
        Assert(PluginSource.All.Skip(1).All(x=>x.Repository is {} url && new Uri(url).Scheme=="https"),"repository addresses");
        foreach (var target in PluginSource.All)
        {
            LinkState Status()=>AutomationChecks.Read(mock,0,false).Links.Single(x=>x.Name==target.Name).State;
            mock.loaded[target.Name]=null;
            Assert(PluginSource.Shortcut(Status())==PluginShortcut.Install,"offer installation");
            mock.loaded[target.Name]=false;
            Assert(PluginSource.Shortcut(Status())==PluginShortcut.Manage,"manage installed");
            mock.loaded[target.Name]=true;
            Assert(PluginSource.Shortcut(Status())==PluginShortcut.None,"hide after install");
            mock.broken=target.Name;
            Assert(Status()==LinkState.Unknown && PluginSource.Shortcut(Status())==PluginShortcut.None,"unknown is not missing");
            mock.broken=null;
            mock.loaded.Clear();
        }
        Assert(mock.calls==0,"installation scan must not call IPC");
        Assert(PluginSource.Shortcut(LinkState.Unavailable)==PluginShortcut.Manage,"broken IPC is not missing");
        var good=Read();
        Assert(good.Ready && good.Registered && mock.calls==9,"all channels available");
        Assert(!Read(567).Registered,"unknown character");
        foreach (var link in good.Links)
        {
            mock.loaded[link.Name]=null;
            Assert(Read().Links.Single(l=>l.Name==link.Name).State==LinkState.Missing,"missing");
            mock.loaded[link.Name]=false;
            Assert(Read().Links.Single(l=>l.Name==link.Name).State==LinkState.Disabled,"disabled");
            mock.loaded.Clear();
        }
        foreach (var channel in new[]{"AutoRetainer.PluginState.IsBusy","AutoRetainer.PluginState.GetMultiModeStatus",
            "Lifestream.IsBusy","MappingTheRealm.IsPathing","MappingTheRealm.IsMoving","MappingTheRealm.IsPathfinding"})
        {
            mock.flags.Add(channel);
            Assert(!Read().Ready,channel);
            mock.flags.Remove(channel);
            mock.broken=channel;
            var result=Read();
            Assert(!result.Ready && result.Links.Count(x=>x.State==LinkState.Ready)==3,"isolated failure");
            mock.broken=null;
        }
        mock.broken=AutomationChecks.Characters;
        Assert(!Read().Registered,"lost character channel");
        mock.broken="MappingTheRealm.IsReady";
        Assert(!Read().Ready,"lost nav channel");
        mock.broken=null;
        mock.flags.Clear();
        Assert(!Read().Ready,"nav not loaded");
        mock.flags.Add("MappingTheRealm.IsReady");
        Assert(Read().Ready,"recovery");
        string? Check(ulong fc=2,ulong member=234,bool online=true,bool duty=false,bool fresh=true,bool visible=true,int ready=1)=>
            AutomationChecks.Blocker(good,234,fc,member,online,duty,fresh,visible,ready);
        Assert(Check()==null,"success");
        Assert(Check(fc:0)!=null && Check(member:0)!=null && Check(member:12)!=null,"FC and binding");
        Assert(Check(online:false)!=null && Check(duty:true)!=null && Check(fresh:false)!=null,"context");
        Assert(Check(visible:false)!=null && Check(ready:0)!=null,"rights and returns");
        Assert(PluginSource.All[3] is { Name:"MappingTheRealm", Repository:"https://love.puni.sh/ment.json" },"MTR installation");
        mock.compatible=false;
        Assert(Read().Links[3].State==LinkState.Unavailable,"unsupported MTR");
        var pending=new TaskCompletionSource<bool>().Task;
        var done=Task.CompletedTask;
        var cancelled=Task.FromCanceled(new CancellationToken(true));
        var failed=Task.FromException(new InvalidOperationException());
        Assert(MtrWalk.Evaluate(pending,null,false,false,false)==WalkDecision.Wait,"queued movement");
        Assert(MtrWalk.Evaluate(pending,null,true,false,true)==WalkDecision.Foreign,"never take foreign route");
        Assert(MtrWalk.Evaluate(pending,null,true,true,false)==WalkDecision.Wait,"walk");
        Assert(MtrWalk.Evaluate(pending,null,true,true,true)==WalkDecision.Stop,"stop in range");
        Assert(MtrWalk.Evaluate(pending,pending,true,true,true)==WalkDecision.Wait,"no duplicate stop");
        Assert(MtrWalk.Evaluate(cancelled,pending,false,false,true)==WalkDecision.Wait,"wait for stop");
        Assert(MtrWalk.Evaluate(cancelled,done,false,false,true)==WalkDecision.Arrived,"own stop complete");
        Assert(MtrWalk.Evaluate(done,null,false,false,true)==WalkDecision.Arrived,"finished");
        Assert(MtrWalk.Evaluate(cancelled,null,false,false,true)==WalkDecision.Failed,"manual cancellation");
        Assert(MtrWalk.Evaluate(failed,null,false,false,false)==WalkDecision.Failed,"faulted walk");
        Assert(MtrWalk.Evaluate(done,failed,false,false,true)==WalkDecision.Failed,"failed stop");
        _=failed.Exception;
        Console.WriteLine("Native MTR OK: setup, busy, pending movement, ownership, stop, cancellation, failure");
        Console.WriteLine("Automation checks OK");
    }
}
