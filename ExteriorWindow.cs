using System.Numerics;
using Dalamud.Memory;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.UI;
using Lumina.Excel.Sheets;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    // Use the FC estate's own layout marker, never the closest door in the object table.
    private unsafe PlotProximity LocatePlot(out EstateDoor door)
    {
        door=default;
        var housing=HousingManager.Instance();
        uint zone=client.TerritoryType;
        if(!WorkshopTrip.District(zone) || housing==null || !housing->IsOutside() ||
           objects.LocalPlayer is not {} player) return PlotProximity.Unknown;
        var owned=HousingManager.GetOwnedHouseId(EstateType.FreeCompanyEstate);
        if(owned.Id==0 || owned.Id==ulong.MaxValue || owned.IsApartment || owned.PlotIndex>=60)
            return PlotProximity.Unknown;
        int ward=housing->GetCurrentWard(),index=owned.PlotIndex;
        var world=LayoutWorld.Instance();
        var layout=world==null?null:world->ActiveLayout;
        var area=layout==null?null:layout->OutdoorAreaData;
        Vector3 position=area==null?default:area->Plots[index].EntrancePosition;
        float distance=position==default?float.NaN:Vector3.Distance(player.Position,position);
        door=new(owned.Id,ward,index,position);
        return EstateDoor.Locate(zone,(int)automationPlayer.CurrentWorld.RowId,ward,owned.TerritoryTypeId,
            owned.WorldId,owned.WardIndex,index,housing->GetCurrentPlot(),distance);
    }

    private ulong gateId;
    private Vector3? gatePoint;
    private long nextGateRead;

    private unsafe PlotProximity TravelDistance(bool arrived=false)
    {
        var result=LocatePlot(out var door);
        if(result==PlotProximity.Near && objects.LocalPlayer is {} local)
            return HouseApproach.TravelChoice(result,OnOwnPlot(door),arrived,HouseApproach.Horizontal(local.Position,door.Position));
        if(result!=PlotProximity.Unknown || door.Id==0 || door.Position!=default ||
            objects.LocalPlayer is not {} player) return result;
        HouseId id=door.Id;
        if(id.TerritoryTypeId!=client.TerritoryType || id.WorldId!=automationPlayer.CurrentWorld.RowId ||
           door.Ward is <0 or >=30 || id.WardIndex!=door.Ward || OnOwnPlot(door)) return result;
        long now=Environment.TickCount64;
        if(gateId!=door.Id || now>=nextGateRead)
        {
            gateId=door.Id;
            nextGateRead=now+5000;
            gatePoint=null;
            var gate=pi.GetIpcSubscriber<uint,int,Vector3?>("Lifestream.GetPlotEntrance");
            if(gate.HasFunction) gatePoint=gate.InvokeFunc(client.TerritoryType,door.Index);
        }
        if(gatePoint is not {} point || point==Vector3.Zero) return result;
        return EstateDoor.FromGate(result,true,false,Vector3.Distance(player.Position,point));
    }

    private bool SamePlot(EstateDoor door)=>LocatePlot(out var current)==PlotProximity.Near &&
        current.Id==door.Id && current.Ward==door.Ward && Vector3.DistanceSquared(current.Position,door.Position)<1;

    private static unsafe bool OnOwnPlot(EstateDoor door)
    {
        var h=HousingManager.Instance();
        return h!=null && h->IsOutside() && h->GetCurrentPlot()==door.Index && h->GetCurrentWard()==door.Ward;
    }

    private static unsafe bool YesNoVisible()
    {
        var ui=RaptureAtkUnitManager.Instance();
        var dialog=ui==null?null:ui->GetAddonByName("SelectYesno");
        return dialog!=null && dialog->IsVisible;
    }

    private unsafe void ConfirmFrontDoor(long now,PanelRun run,EstateDoor door)
    {
        if(safety.Delay(now)>0 || InventoryBusy()) return;
        if(!OnOwnPlot(door) || targets.Target?.Address!=run.Panel || automationRead.Flag("AutoRetainer.PluginState.IsBusy"))
        { EndPanel("Haustür, Grundstück oder aktiver Auftrag geändert."); return; }
        var ui=RaptureAtkUnitManager.Instance();
        if(ui==null) return;
        var menu=ui->GetAddonByName("SelectYesno");
        if(menu==null || !menu->IsVisible || !menu->IsReady) return;
        var dialog=(AddonSelectYesno*)menu;
        if(dialog->PromptText==null || dialog->YesButton==null || !dialog->YesButton->IsEnabled) return;
        var ptr=dialog->PromptText->NodeText.StringPtr.Value;
        if(ptr==null) return;
        string prompt=MemoryHelper.ReadSeStringNullTerminated((nint)ptr).TextValue;
        string expected=data.GetExcelSheet<Warp>().GetRow(131148).Question.ExtractText();
        if(!EstateDoor.Confirm(expected,prompt)) { EndPanel("Unbekannte Nachfrage • keine Bestätigung."); return; }
        if(!Permit(AutomationAction.HausBetreten)) return;
        menu->FireCallbackInt(0);
        run.Cancel?.Cancel();
        run.Cancel?.Dispose();
        panelRun=null;
        safety.Note("Gildenhaus betreten • warte auf Gebietswechsel");
    }
}
