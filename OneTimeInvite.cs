using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SubmarineTrackerSync;

internal sealed class InviteCode
{
    internal const string Prefix="https://raw.githubusercontent.com/rappersupper-eng/SubmarineTrackerSync/main/Einladung.txt#";
    internal string Project {get;}
    internal string Key {get;}
    internal string Ticket {get;}
    internal string Code=>$"STS2:{Project}:{Key}:{Ticket}";
    internal InviteCode(string project,string key,string ticket)=>(Project,Key,Ticket)=(project,key,ticket);
    internal static bool Hex(string? value)=>value is {Length:64} && value.All(Uri.IsHexDigit);
    internal static InviteCode? Parse(string text)
    {
        if(text.Length>1024) return null;
        text=text.Trim();
        if(text.StartsWith(Prefix,StringComparison.Ordinal)) text=text[Prefix.Length..];
        var p=text.Split(':');
        if(p.Length!=4 || p[0]!="STS2" || !Regex.IsMatch(p[1],@"\A[a-z0-9]{10,40}\z") ||
            !Regex.IsMatch(p[2],@"\Asb_publishable_[A-Za-z0-9_-]{10,480}\z") || !Hex(p[3])) return null;
        return new(p[1],p[2],p[3].ToUpperInvariant());
    }
}

internal sealed class InviteEntry
{
    public Guid Id {get;set;}
    public string Alias {get;set;}="";
    public bool Officer {get;set;}
    public Dictionary<ulong,bool> Companies {get;set;}=new();
    public string Issuer {get;set;}="";
    public long Expires {get;set;}
    public long Issued {get;set;}
    public string State {get;set;}="";
}

internal sealed class InviteResult
{
    public string? Code {get;set;}
    public string? Alias {get;set;}
    public string? Ticket {get;set;}
    public Guid Id {get;set;}
    internal string? CopyCode(Guid expected,string project,string key)=>
        expected!=Guid.Empty && expected==Id && InviteCode.Hex(Ticket)
            ? new InviteCode(project,key,Ticket!).Code : null;
    public InviteEntry[] Invites {get;set;}=[];
}

internal static class InviteApi
{
    // One user action per request. Never retry a write on timeout.
    internal static async Task<InviteResult> Send(string project,string key,string secret,string credential,
        string action,object options,CancellationToken cancel)
    {
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false})
            {Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=1024*1024};
        using var request=new HttpRequestMessage(HttpMethod.Post,
            $"https://{project}.supabase.co/rest/v1/rpc/stracker_invite");
        request.Headers.Add("apikey",key);
        request.Content=JsonContent.Create(new {secret,credential,action,options},options:new JsonSerializerOptions());
        using var response=await client.SendAsync(request,cancel).ConfigureAwait(false);
        if(!response.IsSuccessStatusCode) throw new HttpRequestException("Invitation rejected",null,response.StatusCode);
        return await response.Content.ReadFromJsonAsync<InviteResult>(cancellationToken:cancel).ConfigureAwait(false)
            ?? throw new InvalidDataException();
    }
}
