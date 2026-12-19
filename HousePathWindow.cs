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
        safety.Note($"Haustür • Weg {run.SearchCount}/{HouseApproach.MaxQueries} • Zielabstand {Vector3.Distance(player,door):F1} m • Punkt {Vector3.Distance(goal,door):F1} m vor Ziel");
        return goal;
    }

    private void RejectPath(PanelRun run,string reason,bool canRetry)
    {
        run.Cancel?.Dispose();
        run.Cancel=null;
        run.Path=null;
        if(run.Exterior!=null && !run.Walking && !travelOwnsRequest && !run.DoorOpened)
            reservation?.Window.Settled(true);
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
            reason+=". Kein passender gespeicherter FC-Hausweg in Lifestream.";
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
}
