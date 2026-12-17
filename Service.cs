using System.Net.Http.Json;
namespace SubmarineTrackerSync;

internal sealed class Service(string path, string project, string key, string code) : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(12) };
    private Dictionary<ulong,Boat[]>? last;
    private readonly Dictionary<ulong,Group> pending = new();
    private Dictionary<ulong,Group> fleet = new();
    private async Task<Reply> Rpc(string action, ulong id=0, Group? group=null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://{project}.supabase.co/rest/v1/rpc/stracker_sync");
        req.Headers.Add("apikey",key);
        req.Content=JsonContent.Create(new { secret=code,action,fc=id.ToString(),rev=group?.Rev??0,
            boats=group?.Boats }, options:new System.Text.Json.JsonSerializerOptions());
        using var res=await client.SendAsync(req).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<Reply>().ConfigureAwait(false) ?? throw new InvalidDataException();
    }

    internal record Snapshot(Dictionary<ulong,Boat[]> Local, Dictionary<ulong,Group> Team, string Warning);

    // One background operation at a time. Never publish a startup snapshot automatically.
    internal async Task<Snapshot> Poll(bool create, ulong share)
    {
        var local=TrackerReader.Read(path);
        if (last == null)
        {
            fleet=(await Rpc(create?"create":"read")).Fleet;
            last=local;
            return new(local,fleet,"");
        }
        foreach (var (id,boats) in local)
        {
            if (id==share && !fleet.ContainsKey(id)) pending[id]=new(0,boats);
            if (!last.TryGetValue(id,out var before) || !fleet.TryGetValue(id,out var cloud)
                || boats.SequenceEqual(before)) continue;
            var basis=pending.GetValueOrDefault(id)??cloud;
            // Keep the team's values for every boat unchanged in this local interval.
            var merged=boats.Select(b=>before.Contains(b)
                ? basis.Boats.FirstOrDefault(x=>x.Id==b.Id)??b : b).ToArray();
            pending[id]=new(basis.Rev,merged);
        }
        last=local;
        var warning="";
        if (pending.Count==0) fleet=(await Rpc("read")).Fleet;
        foreach (var (id,group) in pending.ToArray())
        {
            var reply=await Rpc("write",id,group);
            fleet=reply.Fleet;
            pending.Remove(id);
            if (reply.Status=="full") warning="Team voll (10 FCs).";
            if (reply.Status=="conflict" && !fleet[id].Boats.SequenceEqual(group.Boats))
                warning=$"FC {id} wurde gleichzeitig aktualisiert. Teamstand beibehalten.";
        }
        return new(local,fleet,warning);
    }
    public void Dispose()=>client.Dispose();
}
