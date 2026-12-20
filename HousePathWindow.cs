using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private Vector3 OutdoorGoal(PanelRun run,Vector3 player,Vector3 door)
    {
        var candidate=HouseApproach.Candidate(player,door,run.SearchCount);
        Vector3? floor=null;
        try
        {
            var query=pi.GetIpcSubscriber<Vector3,float,float,Vector3?>("vnavmesh.Query.Mesh.NearestPointReachable");
            if(query.HasFunction) floor=query.InvokeFunc(candidate,2.5f,4f);
        }
        catch(Exception) { safety.Note("Bodenabfrage nicht verfügbar • Wegpunkt vor der Tür prüfen"); }
        var goal=HouseApproach.Choose(candidate,floor,door);
        run.SearchCount++;
        safety.Note($"Haustür • Weg {run.SearchCount}/{HouseApproach.MaxQueries} • Abstand {Vector3.Distance(player,door):F1} m • Höhe {door.Y-player.Y:F1} m • Punkt {Vector3.Distance(goal,door):F1} m vor Ziel");
        return goal;
    }

    private void RejectPath(PanelRun run,string reason,bool canRetry)
    {
        run.Cancel?.Dispose();
        run.Cancel=null;
        run.Path=null;
        if(HouseApproach.Retry(run.Exterior!=null,run.SearchCount,canRetry))
        {
            safety.Note(reason+" • alternativen Zugang nach Sicherheitspause prüfen");
            run.Approach=null;
            run.Status="Haustür • alternativen Weg prüfen";
            return;
        }
        if(run.Exterior is {} door && canRetry && !run.SavedTried)
        {
            safety.Note(reason);
            run.SavedTried=true;
            run.SavedPath=ReadSavedPath(door);
            if(run.SavedPath!=null) return;
            safety.Note("Kein gespeicherter FC-Hausweg • lokale Strecke prüfen");
        }
        if(run.Exterior!=null && canRetry && !run.GardenUsed && run.SearchCount==HouseApproach.MaxQueries)
        {
            run.GardenPending=true;
            run.Status="Gartenweg prüfen";
            return;
        }
        EndPanel(reason);
    }

    private EstatePath? ReadSavedPath(EstateDoor door)
    {
        try
        {
            var read=pi.GetIpcSubscriber<ulong,(EstatePath? Private,EstatePath? FC)>("Lifestream.GetHousePathData");
            if(!read.HasFunction || objects.LocalPlayer is not {} player) return null;
            var cid=automationPlayer.ContentId;
            var path=read.InvokeFunc(cid).FC;
            if(path==null || !path.Fits(cid,client.TerritoryType,door,player.Position)) return null;
            return path;
        }
        catch(Exception) { safety.Note("Lifestream • Hausweg nicht lesbar"); return null; }
    }

    private void StartSavedPath(PanelRun run,EstatePath path,Vector3 player)
    {
        if(run.Exterior is not {} door || !path.Fits(automationPlayer.ContentId,client.TerritoryType,door,player) ||
           !pi.GetIpcSubscriber<List<Vector3>,object>("Lifestream.Move").HasAction ||
           !pi.GetIpcSubscriber<object>("Lifestream.Abort").HasAction)
        { EndPanel("Gespeicherter FC-Hausweg oder Stoppfunktion nicht mehr verfügbar."); return; }
        if(!Permit(AutomationAction.Bewegung)) return;
        run.SavedPath=null;
        run.Approach=null;
        run.Progress=new();
        DoorState(run,"Lifestream • geprüften FC-Hausweg gehen");
        pi.GetIpcSubscriber<List<Vector3>,object>("Lifestream.Move").InvokeAction(new(path.PathToEntrance!));
        run.StreamMoving=IsTravelBusy();
        if(!run.StreamMoving) EndPanel("Lifestream hat den FC-Hausweg nicht bestätigt.");
    }

    private static float? EntranceGround(Vector3 sample)=>
        BGCollisionModule.RaycastMaterialFilter(sample+Vector3.UnitY*2.5f,-Vector3.UnitY,out var hit,5f)
            ? hit.Point.Y : null;

    private static float? GroundHeight(Vector3 sample)=>
        BGCollisionModule.RaycastMaterialFilter(sample+Vector3.UnitY*0.8f,-Vector3.UnitY,out var hit,1.6f)
            ? hit.Point.Y : null;

    private static bool ClearLine(Vector3 from,Vector3 to)=>
        !BGCollisionModule.RaycastMaterialFilter(from,Vector3.Normalize(to-from),out _,Vector3.Distance(from,to));

    private void StartGardenRoute(long now,PanelRun run,Vector3 player,Vector3 destination)
    {
        if(safety.Delay(now)>0 || InventoryBusy() || AnimationBlocked()) return;
        if(run.Exterior is not {} plot || (!plot.IsDoor(destination) && run.RawPlot?.IsDoor(destination)!=true) || run.GardenUsed ||
           automationRead.Loaded("vnavmesh")!=true || !automationRead.Flag("vnavmesh.Nav.IsReady") ||
           !pi.GetIpcSubscriber<List<Vector3>,bool,object>("vnavmesh.Path.MoveTo").HasAction ||
           !pi.GetIpcSubscriber<object>("vnavmesh.Path.Stop").HasAction)
        { EndPanel("Gartenweg • Ziel oder vnavmesh-Steuerung nicht bestätigt."); return; }
        if(SelectVisible() || YesNoVisible() || ChestShown())
        { EndPanel("Gartenweg • offenes Menü vor Bewegung schließen."); return; }
        bool staging=HouseApproach.Horizontal(player,destination)>HouseApproach.LocalRadius;
        string reason;
        var path=staging ? GardenRoute.FirstLeg(player,destination,GroundHeight,ClearLine,out reason)
                         : GardenRoute.Plan(player,destination,GroundHeight,ClearLine,out reason);
        if(path==null) { EndPanel($"Gartenweg • {reason}. Bitte FC-Hausweg in Lifestream speichern."); return; }
        if(staging && run.LegTried) { EndPanel("Gartenweg • Zwischenpunkt bereits angefahren."); return; }
        if(!staging && HouseApproach.Check(path,destination) is {} problem)
        { EndPanel("Gartenweg • "+problem); return; }
        if(!Permit(AutomationAction.Bewegung)) return;
        run.GardenPending=false;
        run.GardenUsed=true;
        run.LegActive=staging;
        run.LegTried|=staging;
        run.Approach=staging?path[^1]:destination;
        run.Progress=new();
        run.Walking=true;
        DoorState(run,staging?"Gartenweg • geprüfter Zwischenpunkt, danach Tür neu suchen":$"Gartenweg • vnavmesh direkt • {path.Count} Wegpunkte • Zielabstand {Vector3.Distance(path[^1],destination):F1} m");
        // Use the exact collision-checked points, without requesting another mesh path or a second navigator.
        pi.GetIpcSubscriber<List<Vector3>,bool,object>("vnavmesh.Path.MoveTo").InvokeAction(path,false);
    }
}
