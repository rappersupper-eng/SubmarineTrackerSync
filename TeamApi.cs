using System.Net.Http.Json;

namespace SubmarineTrackerSync;

internal sealed class TeamApi(string project,string key,string code,string token) : IDisposable
{
    private static readonly System.Text.Json.JsonSerializerOptions WireOptions=new();
    internal TeamPacing Pacing {get;}=new();
    private readonly CancellationTokenSource stop=new();
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(12) };
    private readonly SemaphoreSlim serial=new(1,1);
    internal async Task<Reply> Send(string action,ulong id=0,Group? group=null,string? name=null,object? payload=null,int? revision=null)
    {
        await serial.WaitAsync(stop.Token).ConfigureAwait(false);
        try { return await Dispatch<Reply>(action,id,group,name,payload,revision).ConfigureAwait(false); }
        finally { serial.Release(); }
    }
    internal async Task<BuffReply> Buffs(ulong id,object? payload=null,int rev=0)
    {
        await serial.WaitAsync(stop.Token).ConfigureAwait(false);
        try { return await Dispatch<BuffReply>(payload==null?"buff_read":"buff_capture",id,payload:payload,revision:rev).ConfigureAwait(false); }
        finally { serial.Release(); }
    }
    private async Task<T> Dispatch<T>(string action, ulong id=0, Group? group=null,string? name=null,object? payload=null,int? revision=null) where T:class
    {
        var endpoint=action is "buff_read" or "buff_capture"?"stracker_buffs":action.StartsWith("pay_",StringComparison.Ordinal)?"stracker_pay":action is "layout" or "capacity" or "limits" or "inventory" or "capture_checked" ? "stracker_chest" : action=="condition"?"stracker_condition":"stracker_v2";
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://{project}.supabase.co/rest/v1/rpc/{endpoint}");
        req.Headers.Add("apikey",key);
        req.Content=JsonContent.Create(new { secret=code,credential=token,action,fc=name??id.ToString(),rev=revision??group?.Rev??0,
            boats=payload??(action=="labels"?(object?)group?.Labels:group?.Boats) }, options:WireOptions);
        var cancellation=stop.Token;
        await Pacing.WaitAsync(cancellation).ConfigureAwait(false);
        var start=Environment.TickCount64;
        Pacing.Network.Start(start);
        HttpResponseMessage response;
        try { response=await client.SendAsync(req,cancellation).ConfigureAwait(false); }
        catch(HttpRequestException)
        {
            Pacing.Network.Finish(Environment.TickCount64,0,true,false);
            Pacing.Failure(Environment.TickCount64,0);
            throw;
        }
        catch(OperationCanceledException) when(!cancellation.IsCancellationRequested)
        {
            Pacing.Network.Finish(Environment.TickCount64,0,true,false);
            Pacing.Failure(Environment.TickCount64,0);
            throw;
        }
        using var res=response;
        long end=Environment.TickCount64;
        Pacing.Network.Finish(end,end-start,!res.IsSuccessStatusCode);
        if(!res.IsSuccessStatusCode)
        {
            var retry=res.Headers.RetryAfter;
            TimeSpan? pause=retry?.Delta;
            if(pause==null && retry?.Date is DateTimeOffset until) pause=until-DateTimeOffset.UtcNow;
            Pacing.Failure(Environment.TickCount64,(int)res.StatusCode,pause);
            if ((int)res.StatusCode is 400 or 401 or 403) throw new AccessDeniedException();
            res.EnsureSuccessStatusCode();
        }
        Pacing.Observe(Environment.TickCount64-start);
        return await res.Content.ReadFromJsonAsync<T>(cancellationToken:cancellation).ConfigureAwait(false) ?? throw new InvalidDataException();
    }
    public void Dispose()
    {
        stop.Cancel();
        client.Dispose();
        stop.Dispose();
    }
}
