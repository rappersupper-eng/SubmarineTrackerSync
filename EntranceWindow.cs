using Dalamud.Memory;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private static unsafe bool InsideHousing()
    {
        var housing=HousingManager.Instance();
        return housing!=null && housing->IsInside();
    }

    private static bool OwnCompanyHouse()=>OwnCompanyHouse(out _,out _);
    private static unsafe bool OwnCompanyHouse(out string reason,out bool loading)
    {
        var housing=HousingManager.Instance();
        reason="Innenbereich noch nicht geladen";
        loading=true;
        if(housing==null || !housing->IsInside()) return false;
        if(housing->IsInWorkshop()) { loading=false; reason="Bereits in der Werkstatt"; return false; }
        var current=housing->GetCurrentIndoorHouseId();
        var owned=HousingManager.GetOwnedHouseId(EstateType.FreeCompanyEstate);
        if(current.Id is 0 or ulong.MaxValue) { reason="Aktuelle Haus-ID fehlt"; return false; }
        if(owned.Id is 0 or ulong.MaxValue) { reason="Haus-ID der FC fehlt"; return false; }
        loading=false;
        if(current.IsApartment || current.RoomNumber!=0) { reason="Wohnung oder Privatzimmer statt Haupthaus"; return false; }
        reason="Aktuelles Haus gehört nicht zur ausgewählten FC";
        return WorkshopEntrance.Matches(current.Id,owned.Id);
    }

    private unsafe void EnterWorkshop(long now,PanelRun run)
    {
        if(safety.Delay(now)>0 || InventoryBusy()) return;
        if(automationRead.Flag("AutoRetainer.PluginState.IsBusy") || targets.Target?.Address!=run.Panel)
        { EndPanel("Eingang oder aktiver Auftrag geändert."); return; }
        var ui=RaptureAtkUnitManager.Instance();
        if(ui==null) return;
        var menu=ui->GetAddonByName("SelectString");
        if(menu==null || !menu->IsVisible || !menu->IsReady) return;
        var entries=((AddonSelectString*)menu)->PopupMenu.PopupMenu;
        if(entries.EntryNames==null || entries.EntryCount is <1 or >16) return;
        string label=data.GetExcelSheet<Lumina.Excel.RawRow>(name:"custom/001/CmnDefHousingPersonalRoomEntrance_00178")
            .GetRow(11).ReadString(4).ExtractText().Trim();
        var choices=new string[entries.EntryCount];
        for(int i=0;i<choices.Length;i++)
        {
            if(entries.EntryNames[i].Value==null) return;
            choices[i]=MemoryHelper.ReadSeStringNullTerminated((nint)entries.EntryNames[i].Value).TextValue.Trim();
        }
        int index=WorkshopEntrance.Find(choices,label);
        if(index<0) { EndPanel("Werkstatteintrag nicht eindeutig erkannt. Menü prüfen."); return; }
        if(!Permit(AutomationAction.WerkstattBetreten)) return;
        AtkValue value=default;
        value.SetInt(index);
        menu->FireCallback(1,&value,true);
        run.Cancel?.Cancel();
        run.Cancel?.Dispose();
        panelRun=null;
        safety.Note("Werkstatt gewählt • warte auf Gebietswechsel");
    }
}
