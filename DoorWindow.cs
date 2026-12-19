using Dalamud.Game.ClientState.Objects.Types;
using Lumina.Excel.Sheets;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private void DoorState(PanelRun run,string message)
    {
        run.Status=message;
        if(run.DoorNote==message) return;
        run.DoorNote=message;
        safety.Note(message);
    }

    private IGameObject? FindEntrance(PanelRun run)
    {
        bool outside=run.Exterior!=null;
        run.Name??=DoorGuide.Name(data.GetExcelSheet<EObjName>().GetRow(outside?2002737u:2004353u).Singular.ExtractText());
        run.SecondName??=outside?DoorGuide.Name(data.GetExcelSheet<EObjName>().GetRow(2002739).Singular.ExtractText()):"";
        IGameObject? result=null;
        foreach(var obj in objects)
        {
            // Event NPC, event object, area object, housing and reaction objects. Never players or retainers.
            if((byte)obj.ObjectKind is not (3 or 7 or 11 or 12 or 14) || obj.Address==0) continue;
            if(run.Exterior is {} plot && !plot.IsDoor(obj.Position) && run.RawPlot?.IsDoor(obj.Position)!=true) continue;
            if(!DoorGuide.Matches(outside,obj.BaseId,obj.Name.TextValue,run.Name,run.SecondName)) continue;
            if(result!=null && result.Address!=obj.Address)
                throw new InvalidOperationException("Mehrere passende Eingänge • keine automatische Auswahl.");
            result=obj;
        }
        return result;
    }

    private bool TryIndoorPath(long now,PanelRun run)
    {
        if(run.Exterior!=null || run.Path!=null || run.Walking || run.Targeted || run.IndoorTried ||
           now<run.IndoorCheck) return false;
        var available=pi.GetIpcSubscriber<bool>("Lifestream.CanMoveToWorkshop");
        run.IndoorTried=true;
        if(!available.HasFunction || !available.InvokeFunc() ||
           !pi.GetIpcSubscriber<object>("Lifestream.MoveToWorkshop").HasAction ||
           !pi.GetIpcSubscriber<object>("Lifestream.Abort").HasAction)
        {
            safety.Note("Kein passender Innenweg in Lifestream • weiter nach Werkstatteingang suchen");
            return false;
        }
        if(!Permit(AutomationAction.Bewegung)) { run.IndoorTried=false; return true; }
        DoorState(run,"Lifestream • gespeicherter Innenweg zum Werkstatteingang");
        pi.GetIpcSubscriber<object>("Lifestream.MoveToWorkshop").InvokeAction();
        run.StreamMoving=IsTravelBusy();
        return true;
    }
}
