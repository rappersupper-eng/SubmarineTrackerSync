using System.Net.Http.Json;

namespace SubmarineTrackerSync;

internal sealed class TeamApi(string project,string key,string code,string token) : IDisposable
{
    private static readonly System.Text.Json.JsonSerializerOptions WireOptions=new();
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(12) };
    internal async Task<Reply> Send(string action, ulong id=0, Group? group=null,string? name=null,object? payload=null,int? revision=null)
    {
        var endpoint=action.StartsWith("pay_",StringComparison.Ordinal)?"stracker_pay":action is "limits" or "inventory" or "capture_checked" ? "stracker_chest" : action=="condition"?"stracker_condition":"stracker_v2";
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://{project}.supabase.co/rest/v1/rpc/{endpoint}");
        req.Headers.Add("apikey",key);
        req.Content=JsonContent.Create(new { secret=code,credential=token,action,fc=name??id.ToString(),rev=revision??group?.Rev??0,
            boats=payload??(action=="labels"?(object?)group?.Labels:group?.Boats) }, options:WireOptions);
        using var res=await client.SendAsync(req).ConfigureAwait(false);
        if ((int)res.StatusCode is 400 or 401 or 403) throw new AccessDeniedException();
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<Reply>().ConfigureAwait(false) ?? throw new InvalidDataException();
    }
    public void Dispose()=>client.Dispose();
}
