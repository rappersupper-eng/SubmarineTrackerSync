using System.Numerics;
using Dalamud.Plugin;

namespace SubmarineTrackerSync;

// MTR IPC v1. Only local ground queries and caller-scoped movement are used.
internal sealed class MtrNavigation(IDalamudPluginInterface pi)
{
    internal const string Name="MappingTheRealm";
    private const string Prefix=Name+".";
    private readonly Dalamud.Plugin.Ipc.ICallGateSubscriber<int> version=pi.GetIpcSubscriber<int>(Prefix+"ApiVersion");
    private readonly Dalamud.Plugin.Ipc.ICallGateSubscriber<Vector3,Vector3,float,CancellationToken,Task<Vector3[]>> path=
        pi.GetIpcSubscriber<Vector3,Vector3,float,CancellationToken,Task<Vector3[]>>(Prefix+"CalculateWalkingPath");
    private readonly Dalamud.Plugin.Ipc.ICallGateSubscriber<Vector3[],bool,Task> move=
        pi.GetIpcSubscriber<Vector3[],bool,Task>(Prefix+"MoveAlongPath");
    private readonly Dalamud.Plugin.Ipc.ICallGateSubscriber<Task> stop=pi.GetIpcSubscriber<Task>(Prefix+"StopAsync");
    private bool Flag(string key)=>pi.GetIpcSubscriber<bool>(Prefix+key).InvokeFunc();
    internal bool Compatible()=>version.HasFunction && version.InvokeFunc()>=1 &&
        path.HasFunction && move.HasFunction && stop.HasFunction &&
        pi.GetIpcSubscriber<bool>(Prefix+"IsPathingForCaller").HasFunction;
    internal bool GroundReady(uint zone)
    {
        if(zone==0 || !Flag("IsReady")) return false;
        var mesh=pi.GetIpcSubscriber<(uint TerritoryId,bool GroundReady,bool FlightReady,bool JumpsReady,bool IsBuilding,float Progress)>(
            Prefix+"GetMeshStatus").InvokeFunc();
        return mesh.TerritoryId==zone && mesh.GroundReady;
    }
    internal bool RouteActive()=>Flag("IsPathing") || Flag("IsMoving");
    internal bool Busy()=>RouteActive() || Flag("IsPathfinding");
    internal bool OwnRoute()=>Flag("IsPathingForCaller");
    internal Vector3? Ground(Vector3 point)=>
        pi.GetIpcSubscriber<Vector3,float,float,Vector3?>(Prefix+"GetNearestPointOnMesh").InvokeFunc(point,2.5f,4f);
    internal Task<Vector3[]> Calculate(Vector3 from,Vector3 goal,CancellationToken token)=>
        path.InvokeFunc(from,goal,0f,token);
    internal Task Walk(Vector3[] points)
    {
        if(!Compatible() || Busy() || points.Length==0)
            throw new InvalidOperationException("Mapping the Realm • Bewegung nicht freigegeben.");
        return move.InvokeFunc(points,false) ?? throw new InvalidOperationException("MTR • keine Auftragsbestätigung.");
    }
    // StopAsync is scoped by MTR to the calling plugin, including queued routes.
    internal Task Stop()=>stop.InvokeFunc();
}
