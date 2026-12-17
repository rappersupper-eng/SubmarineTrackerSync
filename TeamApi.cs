using System.Net.Http.Json;

namespace SubmarineTrackerSync;

internal sealed class TeamApi(string project,string key,string code) : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(12) };
    internal async Task<Reply> Send(string action, ulong id=0, Group? group=null,string? name=null,object? payload=null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://{project}.supabase.co/rest/v1/rpc/stracker_sync");
        req.Headers.Add("apikey",key);
        req.Content=JsonContent.Create(new { secret=code,action,fc=name??id.ToString(),rev=group?.Rev??0,
            boats=payload??(action=="labels"?(object?)group?.Labels:group?.Boats) }, options:new System.Text.Json.JsonSerializerOptions());
        using var res=await client.SendAsync(req).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadFromJsonAsync<Reply>().ConfigureAwait(false) ?? throw new InvalidDataException();
    }
    public void Dispose()=>client.Dispose();
}
