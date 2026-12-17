using System.Net.Http.Json;
namespace SubmarineTrackerSync;

internal sealed class Service(string path, string project, string key, string code,string token) : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(12) };
    private Dictionary<ulong,Group>? last;
    private Dictionary<string,string> members=new();
    private Dictionary<string,string> notes=new();
    private long? cursor;
    private readonly long since=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-2;
    private string title="";
    private Dictionary<ulong,Group> fleet = new();
    private async Task<Reply> Rpc(string action, ulong id=0, Group? group=null,string? name=null,object? payload=null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://{project}.supabase.co/rest/v1/rpc/stracker_sync");
        req.Headers.Add("apikey",key);
        req.Content=JsonContent.Create(new { secret=code,action,fc=name??id.ToString(),rev=group?.Rev??0,
            boats=payload??(action=="labels"?(object?)group?.Labels:group?.Boats) }, options:new System.Text.Json.JsonSerializerOptions());
        using var res=await client.SendAsync(req).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        var reply=await res.Content.ReadFromJsonAsync<Reply>().ConfigureAwait(false) ?? throw new InvalidDataException();
        notes=reply.Notes??new();
        members=reply.Members??new();
        title=reply.TeamName??"";
        return reply;
    }

    internal record Snapshot(Dictionary<ulong,Group> Local, Dictionary<ulong,Group> Team, string Warning, string Title, Dictionary<string,string> Members,Dictionary<string,string> Notes);

    // One background operation at a time. Never publish a startup snapshot automatically.
    internal async Task<Snapshot> Poll(bool create, ulong share,string? name,string alias,bool leave,string? note,bool manual)
    {
        if (leave)
        {
            await Rpc("leave",payload:new { Token=token });
            return new(new(),new(),"","",new(),new());
        }
        var local=TrackerReader.Read(path);
        if (create) fleet=(await Rpc("create",name:name??"")).Fleet;
        else if (note!=null) fleet=(await Rpc("note",name:note,payload:new {Token=token})).Fleet;
        else if (name!=null) fleet=(await Rpc("rename",name:name)).Fleet;
        else fleet=(await Rpc("read")).Fleet;

        var warning="";
        if (share!=0 && !fleet.ContainsKey(share) && local.TryGetValue(share,out var entry))
        {
            var reply=await Rpc("write",share,entry);
            fleet=reply.Fleet;
            if (reply.Status=="full") warning="Team voll (10 FCs).";
        }
        var conflicts=await MergeShared(local);
        if (conflicts!="") warning=conflicts;
        if (manual) fleet=(await Rpc("read")).Fleet;
        await SyncNames(local);
        last=local;
        return await WithReports(local,alias,warning);
    }

    private async Task<string> MergeShared(Dictionary<ulong,Group> local)
    {
        var warnings=new List<string>();
        foreach (var (id,entry) in local)
        {
            if (!fleet.ContainsKey(id)) continue;
            for (var attempt=0;attempt<3;attempt++)
            {
                var current=fleet[id];
                var merged=TimerMerge.Highest(current.Boats,entry.Boats);
                if (attempt==0 && entry.Boats.Any(b=>!merged.Any(m=>m.Id==b.Id)))
                    warnings.Add($"FC {id}: abweichende Boot-IDs, vier Teamplätze belegt.");
                if (merged.SequenceEqual(current.Boats)) break;
                var reply=await Rpc("write",id,new Group(current.Rev,merged));
                fleet=reply.Fleet;
                if (reply.Status=="ok") break;
                if (attempt==2) warnings.Add($"FC {id}: gleichzeitige Änderungen. Bitte erneut abgleichen.");
            }
        }
        return string.Join("\n",warnings);
    }

    private async Task<Snapshot> WithReports(Dictionary<ulong,Group> local,string alias,string warning)
    {
        try
        {
            var id=MemberId(code,token);
            if (members.GetValueOrDefault(id)!=alias)
                fleet=(await Rpc("member",name:alias,payload:new {Token=token})).Fleet;
            var (end,reports)=TrackerReader.ReportsAfter(path,cursor);
            foreach (var r in reports)
            {
                if (r.At<since || r.At<DateTimeOffset.UtcNow.ToUnixTimeSeconds()-86300 ||
                    !fleet.TryGetValue(r.Fc,out var g) || !g.Boats.Any(b=>b.Id==r.Boat)) continue;
                fleet=(await Rpc("pickup",r.Fc,payload:new {Token=token,r.Boat,r.At})).Fleet;
            }
            cursor=end;
        }
        catch (Exception)
        {
            warning="Mitglieder oder Abholmeldungen nicht synchronisiert. Datenbankversion prüfen.";
        }
        return new(local,fleet,warning,title,members,notes);
    }
    internal static string MemberId(string secret,string token)
    {
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(secret+token))).ToLowerInvariant();
    }
    private async Task SyncNames(Dictionary<ulong,Group> local)
    {
        foreach (var (id,entry) in local)
        {
            if (!fleet.TryGetValue(id,out var cloud) || entry.Labels==null) continue;
            var names=cloud.Labels==null?new Dictionary<uint,string>():new Dictionary<uint,string>(cloud.Labels);
            var changed=false;
            foreach (var (key,value) in entry.Labels)
            {
                if (key!=0 && !cloud.Boats.Any(b=>b.Id==key)) continue;
                if (string.IsNullOrWhiteSpace(value) || value.Length>100 || value.Contains('#') || value.Any(char.IsControl)) continue;
                var previous=last?.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(key);
                if (names.TryGetValue(key,out var existing) && (existing==value || previous==null || previous==value)) continue;
                names[key]=value;
                changed=true;
            }
            if (!changed) continue;
            foreach (var k in names.Keys.Where(k=>k!=0 && !cloud.Boats.Any(b=>b.Id==k)).ToArray()) names.Remove(k);
            fleet=(await Rpc("labels",id,cloud with { Labels=names })).Fleet;
        }
    }
    public void Dispose()=>client.Dispose();
}
