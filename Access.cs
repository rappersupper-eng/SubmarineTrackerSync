namespace SubmarineTrackerSync;

internal sealed record AdminCommand(string Action,string Target="",ulong Fc=0,string Confirm="");

internal sealed class TeamAccess
{
    public string Me {get;set;}="";
    public string? Leader {get;set;}
    public bool Secured {get;set;}
    public Dictionary<string,bool> Officers {get;set;}=new();
    public Dictionary<ulong,string> Catalog {get;set;}=new();
    public Dictionary<string,string> Requests {get;set;}=new();
    public Dictionary<string,Dictionary<ulong,bool>> Assignments {get;set;}=new();
    public bool Boss => Me!="" && Me==Leader;
    public bool Admin => Boss || Officers.ContainsKey(Me);
    public string Role(string id)=>id==Leader?"Leitung":Officers.ContainsKey(id)?"Offizier":"Mitglied";
    public bool CanAssign(string id,ulong fc)=>Catalog.ContainsKey(fc) && (Boss || (Admin && id!=Me));
    public bool Assigned(string id,ulong fc)=>Assignments.GetValueOrDefault(id)?.ContainsKey(fc)==true;
}

internal sealed class AccessDeniedException : Exception {}
