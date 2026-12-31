using Dalamud.Bindings.ImGui;
using Dalamud.Memory;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private void VerifyVisit()
    {
        if(!WorkshopVisit.Safe(automationRead.Flag("AutoRetainer.GetConfig.SubsAutoResend2"),
            automationRead.Flag("AutoRetainer.PluginState.IsBusy"),
            automationRead.Flag("AutoRetainer.PluginState.GetMultiModeStatus")))
            throw new InvalidOperationException("Wegtest gesperrt • In AutoRetainer Pult-Autostart (SubsAutoResend2) und MultiMode ausschalten. Laufende Aufgaben abwarten.");
    }

    private bool VisitReady()
    {
        try
        {
            automationRead.Refresh();
            VerifyVisit();
            if(automationRead.Loaded(MtrNavigation.Name)!=true || automationRead.Loaded("Lifestream")!=true)
            { travelNotice="Wegtest benötigt Mapping the Realm und Lifestream."; return false; }
            if(ChestShown() || SelectVisible() || CharacterOccupied())
            { travelNotice="Bitte offene Menüs schließen und Aktionen abwarten."; return false; }
            return true;
        }
        catch(InvalidOperationException ex) { travelNotice=ex.Message; }
        catch { travelNotice="Wegtest gesperrt • AutoRetainer-Status nicht lesbar."; }
        return false;
    }

    private void DrawVisit(ulong fc)
    {
        if(AutomationRunning || safety.Running || safety.Locked) return;
        var cid=config.AutomationCharacters.GetValueOrDefault(fc);
        if(cid==0) { Hint("Für den Wegtest unter /sauto einen Charakter zuordnen."); return; }
        if(!client.IsLoggedIn || !automationPlayer.IsLoaded || automationPlayer.ContentId==0 ||
           InDuty || preLoginJob || arrivals.Pending || !RouteAllowed(fc,cid,true) ||
           health.State(Environment.TickCount64,config.PollSeconds)!=SyncState.Connected)
        { Hint("Wegtest • Anmeldung und Teamabgleich prüfen."); return; }
        if(cid!=automationPlayer.ContentId) Hint("Mit echtem Charakterwechsel");
        if(PrimaryButton($"Wegtest starten##visit-{fc}-{cid}"))
        {
            preview.Clear();
            BeginTrip(new OverlayOrder(fc,cid,false,false),test:true);
        }
    }

    private static unsafe bool SelectVisible()
    {
        var ui=RaptureAtkUnitManager.Instance();
        var menu=ui==null?null:ui->GetAddonByName("SelectString");
        return menu!=null && menu->IsVisible;
    }

    // Only the verified management entry and Back (-1) may be sent. Never use a vessel index.
    private unsafe void VisitMenu(long now,WorkshopTrip route,PanelRun run,WorkshopVisit visit)
    {
        if(now<visit.After) return;
        VerifyVisit();
        if(visit.Stage==VisitStage.Chest)
        {
            if(!ChestShown()) return;
            var manager=RaptureAtkUnitManager.Instance();
            if(manager==null) return;
            var box=manager->GetAddonByName("FreeCompanyChest");
            if(box==null || !box->IsReady || !box->IsVisible) return;
            visit.Advance(VisitStage.Finished,now);
            EndPanel("");
            travelNotice="Wegtest beendet • Bootsliste und Truhe geöffnet. Truhe bitte selbst schließen.";
            safety.Note(travelNotice);
            return;
        }
        if(ChestShown()) { EndPanel("Unerwartete Truhe am Werkstattpult."); return; }
        if(visit.Stage==VisitStage.Leaving)
        {
            if(SelectVisible() || CharacterOccupied() || InventoryBusy()) return;
            visit.Advance(VisitStage.ToChest,now);
            run.Cancel?.Cancel();
            run.Cancel?.Dispose();
            panelRun=new(now){Status="Wegtest • Gildentruhe suchen"};
            return;
        }
        if(targets.Target?.Address!=run.Panel)
        { EndPanel("Wegtest • Pultziel geändert."); return; }
        if(safety.Delay(now)>0 || InventoryBusy()) return;
        var ui=RaptureAtkUnitManager.Instance();
        if(ui==null) return;
        var menu=ui->GetAddonByName("SelectString");
        if(menu==null || !menu->IsVisible || !menu->IsReady)
        {
            if(visit.Stage==VisitStage.Back && !CharacterOccupied())
                visit.Advance(VisitStage.Leaving,now);
            return;
        }
        var popup=((AddonSelectString*)menu)->PopupMenu.PopupMenu;
        if(popup.EntryNames==null || popup.EntryCount is <2 or >16) return;
        string[] entries=new string[popup.EntryCount];
        for(int i=0;i<entries.Length;i++)
        {
            if(popup.EntryNames[i].Value==null) return;
            entries[i]=MemoryHelper.ReadSeStringNullTerminated((nint)popup.EntryNames[i].Value).TextValue.Trim();
        }
        string label=data.GetExcelSheet<CustomTalk>().GetRow(721343).MainOption.ExtractText().Trim();
        string cancel=data.GetExcelSheet<Lumina.Excel.Sheets.Addon>().GetRow(2).Text.ExtractText().Trim();
        int index=-1;
        VisitStage next;
        switch(visit.Stage)
        {
            case VisitStage.MainMenu:
                index=WorkshopVisit.Management(entries,label,cancel);
                if(index<0) { EndPanel("U-Boot-Verwaltung nicht eindeutig erkannt."); return; }
                next=VisitStage.List;
                run.Status="Wegtest • U-Boot-Übersicht prüfen";
                break;
            case VisitStage.List:
                var names=Snapshot(route).OfflineSubmarineData?.Select(b=>b.Name).ToArray()??[];
                if(!WorkshopVisit.IsList(entries,label,names))
                { EndPanel("Bootsliste nicht bestätigt. Menü bitte selbst schließen."); return; }
                next=VisitStage.Back;
                run.Status="Wegtest • Bootsliste bestätigt, zurück zum Pult";
                break;
            case VisitStage.Back:
                if(WorkshopVisit.Management(entries,label,cancel)<0)
                { EndPanel("Pultmenü nicht bestätigt. Bitte selbst schließen."); return; }
                next=VisitStage.Leaving;
                run.Status="Wegtest • Pult schließen";
                break;
            default: EndPanel("Unerwartetes Menü beim Wegtest."); return;
        }
        if(!Permit(index<0?AutomationAction.Zurück:AutomationAction.Bootsliste)) return;
        visit.Advance(next,now);
        run.Deadline=now+20000;
        AtkValue value=default;
        value.SetInt(index);
        menu->FireCallback(1,&value,true);
    }
}
