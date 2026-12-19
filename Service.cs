namespace SubmarineTrackerSync;

internal sealed class Service(string path, string project, string key, string code,string token) : IDisposable
{
    private readonly TeamApi api=new(project,key,code,token);
    internal TeamPacing Pacing=>api.Pacing;
    internal async Task<string> Lease(string action,ulong fc,string ticket)
    {
        try { return (await api.Send(action,fc,payload:new {Ticket=ticket}).ConfigureAwait(false)).Status; }
        catch(Exception) { return "failed"; }
    }
    private TeamAccess access=new();
    private Dictionary<ulong,Group>? last;
    private Dictionary<string,string> members=new();
    private Dictionary<string,string> notes=new();
    private long? cursor;
    private readonly long since=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-2;
    private string title="";
    private Dictionary<ulong,Group> fleet = new();
    private async Task<Reply> Rpc(string action, ulong id=0, Group? group=null,string? name=null,object? payload=null)
    {
        var reply=await api.Send(action,id,group,name,payload).ConfigureAwait(false);
        access=reply.Access??new();
        if (reply.Status=="pending") access.Me=MemberId(code,token);
        notes=reply.Notes??new();
        members=reply.Members??new();
        title=reply.TeamName??"";
        return reply;
    }

    internal record Snapshot(Dictionary<ulong,Group> Local, Dictionary<ulong,Group> Team, string Warning, string Title, Dictionary<string,string> Members,Dictionary<string,string> Notes,bool Incomplete=false,TeamAccess? Rights=null,bool Pending=false,Dictionary<ulong,Stock>? Inventory=null,Ledger? Ledger=null,string PayStatus="",bool CheckedPages=false);

    // One background operation at a time. Only merge already shared FCs unless the user explicitly shares one.
    internal async Task<Snapshot> Poll(bool create,ulong share,string? name,string alias,bool leave,string? note,bool refreshTeam,bool join,AdminCommand? command,StockCommand? stock,bool accounting,Dictionary<ulong,int[]>? billing)
    {
        Snapshot snapshot;
        if (stock!=null)
            snapshot=new(last??new(),fleet,"",title,members,notes,false,access);
        else
            snapshot=await SyncTeam(create,share,name,alias,leave,note,refreshTeam,join,command);
        if (snapshot.Rights?.Secured!=true || snapshot.Pending || (snapshot.Team.Count==0 && !accounting)) return snapshot;
        var request=stock?.Action??(accounting?"pay_read":"inventory");
        object? data=stock?.Data;
        if(request.StartsWith("pay_",StringComparison.Ordinal) && billing!=null)
        {
            var args=System.Text.Json.JsonSerializer.SerializeToNode(data??new {})!.AsObject();
            args["LootPages"]=System.Text.Json.JsonSerializer.SerializeToNode(billing);
            data=args;
        }
        var response=await api.Send(request,stock?.Fc??0,payload:data,revision:stock?.Revision);
        var operationStatus=response.Status;
        if (accounting && response.Ledger==null && response.Access?.Secured==true)
            response=await api.Send("pay_read",payload:new { LootPages=billing });
        fleet=response.Fleet;
        access=response.Access??throw new AccessDeniedException();
        members=response.Members??new();
        notes=response.Notes??new();
        title=response.TeamName;
        var local=snapshot.Local.Where(p=>fleet.ContainsKey(p.Key) || (access.Boss && !access.Catalog.ContainsKey(p.Key))).ToDictionary();
        var message=operationStatus switch
        {
            "conflict"=>"Lager wurde zwischenzeitlich geändert. Aktueller Stand geladen. Erneut prüfen.",
            "stale"=>"Veraltete Erfassung verworfen. Truhe erneut öffnen und Systemzeit prüfen.",
            _=>snapshot.Warning
        };
        return new(local,fleet,message,title,members,notes,snapshot.Incomplete,access,false,response.Stock,response.Ledger,request.StartsWith("pay_",StringComparison.Ordinal)?operationStatus:"",response.CheckedPages);
    }

    private async Task<Snapshot> SyncTeam(bool create, ulong share,string? name,string alias,bool leave,string? note,bool refreshTeam,bool join,AdminCommand? command)
    {
        if (leave)
        {
            await Rpc("leave",payload:new { Token=token });
            return new(new(),new(),"","",new(),new());
        }
        if (command!=null)
        {
            var result=await Rpc(command.Action,command.Fc,payload:new {command.Target,command.Confirm});
            fleet=result.Fleet;
            last=null;
            var candidates=access.Boss && command.Action is not ("move" or "delete") ? TrackerReader.Read(path).Where(p=>fleet.ContainsKey(p.Key) || !access.Catalog.ContainsKey(p.Key)).ToDictionary() : new Dictionary<ulong,Group>();
            return new(candidates,fleet,"",title,members,notes,false,access);
        }
        // Establish the baseline before network calls so pickups arriving during login survive.
        if (cursor==null)
        {
            try { cursor=TrackerReader.ReportsAfter(path,null).Cursor; }
            catch (System.Data.SQLite.SQLiteException) { /* WithReports retries and reports errors. */ }
        }
        var local=TrackerReader.Read(path);
        if (create || join) fleet=(await Rpc(create?"create":"join",name:name??"",payload:new {Alias=alias})).Fleet;
        else if (note!=null) fleet=(await Rpc("note",name:note,payload:new {Token=token})).Fleet;
        else if (name!=null) fleet=(await Rpc("rename",name:name)).Fleet;
        else fleet=(await Rpc("read")).Fleet;

        if (!members.ContainsKey(access.Me))
            return new(new(),new(),"Freigabe durch Leitung oder Offizier ausstehend.","",new(),new(),false,access,true);
        var warning="";
        if (share!=0 && !fleet.ContainsKey(share) && local.TryGetValue(share,out var entry))
        {
            var reply=await Rpc("share",share,entry);
            fleet=reply.Fleet;
            if (reply.Status=="full") warning="Team voll (10 FCs).";
        }
        var conflicts=await MergeShared(local);
        if (conflicts!="") warning=conflicts;
        // Secured polls finish with inventory/pay_read, both include a fresh team snapshot.
        if (refreshTeam && (!access.Secured || fleet.Count==0)) fleet=(await Rpc("read")).Fleet;
        await SyncNames(local);
        foreach (var (fc,sourceGroup) in local)
        {
            if (sourceGroup.Condition==null || !fleet.TryGetValue(fc,out var cloud)) continue;
            var updates=new Dictionary<uint,int>();
            foreach (var (id,value) in sourceGroup.Condition)
            {
                if (!cloud.Boats.Any(b=>b.Id==id)) continue;
                var prior=Reading(last?.GetValueOrDefault(fc),id);
                var remote=Reading(cloud,id);
                if (Durability.Changed(prior,value,remote)) updates[id]=value;
            }
            if (updates.Count>0)
            {
                var response=await Rpc("condition",fc,cloud,payload:updates);
                fleet=response.Fleet;
                if (response.Status=="conflict") warning="Zustand wurde zeitgleich aktualisiert. Teamwert übernommen.";
            }
        }
        last=local.Where(pair=>fleet.ContainsKey(pair.Key)).ToDictionary();
        return await WithReports(local,alias,warning);
    }

    private static int? Reading(Group? group,uint id) =>
        group?.Condition is { } values && values.TryGetValue(id,out var value) ? value : null;

    private async Task<string> MergeShared(Dictionary<ulong,Group> local)
    {
        var warnings=new List<string>();
        foreach (var (id,entry) in local)
        {
            if (!fleet.ContainsKey(id)) continue;
            for (var attempt=0;attempt<3;attempt++)
            {
                // A conflict can also mean the caller lost this FC while writing.
                if (!fleet.TryGetValue(id,out var current)) break;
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
        var incomplete=false;
        try
        {
            var id=access.Me;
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
        catch (AccessDeniedException) { throw; }
        catch (Exception)
        {
            incomplete=true;
            warning="Mitglieder oder Abholmeldungen nicht synchronisiert. Datenbankversion prüfen.";
        }
        var allowed=local.Where(p=>fleet.ContainsKey(p.Key) || (access.Boss && !access.Catalog.ContainsKey(p.Key))).ToDictionary();
        return new(allowed,fleet,warning,title,members,notes,incomplete,access);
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
    public void Dispose()=>api.Dispose();
}
