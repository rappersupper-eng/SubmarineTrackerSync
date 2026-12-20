using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;


namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private sealed class Transfer(DepositRules rules)
    {
        internal readonly DepositRules Rules=rules;
        internal readonly Cell[] Bags=new Cell[140], Scratch=new Cell[50];
        internal readonly SortedDictionary<int,Cell[]> Pages=new();
        internal readonly Dictionary<uint,int> Limits=new();
        internal int Scan=1,Requested,Total;
        internal long WaitUntil,Timeout;
        internal bool Opened,Settling,Closing,Seen;
        internal DepositReceipt? Pending;
        internal int LastPage;
        internal ushort Addon,OpenedNumeric,BoundNumeric;
        internal long SentAt;
        internal int Selected;
        internal bool WaitingForInventory;
        internal readonly BagGuard Guard=new();
        internal string? Blocked;
        internal LootGuard? Loot;
        internal bool HasLoot(int page=0)
        {
            foreach(var item in Bags)
                if(DepositPlan.Wanted(item,Rules) && (Loot==null || Loot.Available(item)>0) &&
                   (page==0 || Rules.Allows(item.Id,page))) return true;
            return false;
        }
    }

    private static InventoryType ChestTab(int page)=>page switch
    {
        1=>InventoryType.FreeCompanyPage1,2=>InventoryType.FreeCompanyPage2,3=>InventoryType.FreeCompanyPage3,
        4=>InventoryType.FreeCompanyPage4,5=>InventoryType.FreeCompanyPage5,
        _=>throw new InvalidOperationException("Ungültiges Truhenfach.")
    };

    private static unsafe bool ReadCells(InventoryType type,Span<Cell> cells)
    {
        var inv=InventoryManager.Instance();
        if(inv==null) return false;
        var bag=inv->GetInventoryContainer(type);
        if(bag==null || !bag->IsLoaded || bag->Items==null || bag->Size!=cells.Length || bag->Type!=type) return false;
        for(int i=0;i<cells.Length;i++)
        {
            var item=bag->GetInventorySlot(i);
            if(item==null) return false;
            if(item->ItemId==0 && item->Quantity==0) { cells[i]=default; continue; }
            if(item->Container!=type || item->Slot!=i || item->Quantity<=0 || item->ItemId==0 || item->IsSymbolic) return false;
            uint id=item->GetBaseItemId();
            if(id==0) return false;
            if(Catalog.Prices.ContainsKey(id) &&
               item->Flags is not (InventoryItem.ItemFlags.None or InventoryItem.ItemFlags.HighQuality))
                throw new InvalidOperationException("Unbekannte Item-Eigenschaften. Einlagerung gestoppt.");
            cells[i]=new(id,item->Quantity,(item->Flags & InventoryItem.ItemFlags.HighQuality)!=0);
        }
        return true;
    }

    private static bool ReadBags(Transfer t)=>ReadInventory(t.Bags);
    private static bool ReadInventory(Cell[] bags)
    {
        for(int i=0;i<4;i++)
            if(!ReadCells((InventoryType)i,bags.AsSpan(i*35,35))) return false;
        return true;
    }

    private static unsafe AtkComponentRadioButton* ChestButton(AtkUnitBase* addon,int page)
    {
        var node=addon->GetComponentNodeById((uint)(9+page));
        if(node==null || !node->AtkResNode.IsVisible()) return null;
        var radio=node->AtkResNode.GetAsAtkComponentRadioButton();
        return radio!=null && radio->OwnerNode==node && radio->IsEnabled ? radio : null;
    }

    private unsafe bool SelectPage(Transfer t,AtkUnitBase* addon,int page,long now)
    {
        var button=ChestButton(addon,page);
        if(button==null) throw new InvalidOperationException($"Fach {page} nicht zugänglich.");
        if(button->IsSelected)
        {
            t.Selected=page;
            t.Requested=0;
            return true;
        }
        if(t.Requested!=0) return false;
        var evt=button->OwnerNode->AtkResNode.AtkEventManager.Event;
        if(evt==null || evt->Listener!=(AtkEventListener*)addon)
            throw new InvalidOperationException("Fachauswahl nicht bestätigt.");
        if(!Permit(AutomationAction.Fachwechsel)) return false;
        t.Requested=page;
        t.WaitUntil=now+800;
        addon->ReceiveEvent(evt->State.EventType,(int)evt->Param,evt);
        return false;
    }

    private static unsafe bool InventoryBusy()
    {
        var inv=InventoryManager.Instance();
        if(inv==null || inv->TradeIsSyncPending) return true;
        foreach(var operation in inv->PendingOperations)
            if(!operation.IsEmpty) return true;
        return false;
    }

    internal static unsafe int VisibleChestPage(AgentFreeCompanyChest* agent)
    {
        if(InventoryBusy()) return 0;
        var ui=RaptureAtkUnitManager.Instance();
        if(ui==null) return 0;
        var addon=ui->GetAddonByName("FreeCompanyChest");
        if(addon==null || !addon->IsVisible || !addon->IsReady || addon->Id==0 ||
           addon->Id!=agent->GetAddonId() || addon->AtkValues==null || addon->AtkValuesCount<=10 ||
           addon->AtkValues[10].UInt!=0) return 0;
        int selected=0;
        for(int page=1;page<=5;page++)
        {
            var button=ChestButton(addon,page);
            if(button==null || !button->IsSelected) continue;
            if(selected!=0) return 0;
            selected=page;
        }
        return selected;
    }

    private static unsafe bool ChestShown()
    {
        var agent=AgentFreeCompanyChest.Instance();
        return agent!=null && agent->IsAgentActive() && agent->IsAddonShown();
    }

    // The quantity modal may block normal inventory polling. Handle it before InventoryBusy.
    private unsafe bool QuantityDialog(long now,PanelRun run,Transfer t)
    {
        var manager=RaptureAtkUnitManager.Instance();
        if(manager==null) return true;
        var dialog=manager->GetAddonByName("InputNumeric");
        if(dialog==null || !dialog->IsVisible)
        {
            if(t.Pending is { AmountSent:false } && t.BoundNumeric!=0)
            { EndPanel("Mengendialog vor Bestätigung geschlossen. Bestände kontrollieren."); return true; }
            return false;
        }
        if(t.Pending is not {} receipt)
        { EndPanel("Offener Mengendialog vor der Einlagerung. Keine Bestätigung."); return true; }
        if(receipt.AmountSent) return true;
        if(!dialog->IsReady || dialog->Id==0) return true;
        var chest=manager->GetAddonByName("FreeCompanyChest");
        var agent=AgentFreeCompanyChest.Instance();
        var move=receipt.Move;
        if(chest==null || !chest->IsVisible || chest->Id!=t.Addon || agent==null ||
           agent->GetAddonId()!=t.Addon || t.Selected!=move.Page || t.Requested!=0 ||
           (t.BoundNumeric!=0 && t.BoundNumeric!=dialog->Id) ||
           (t.BoundNumeric==0 && now-t.SentAt>4000) ||
           !DepositReceipt.OwnedDialog(t.Addon,dialog->ParentId,dialog->HostId,dialog->BlockedParentId,t.OpenedNumeric==dialog->Id))
        { EndPanel("Mengendialog nicht eindeutig der Truhe zugeordnet. Keine Bestätigung."); return true; }
        t.BoundNumeric=dialog->Id;
        var input=(AddonInputNumeric*)dialog;
        if(input->OkButton==null || !input->OkButton->IsEnabled || input->NumericInput==null ||
           dialog->AtkValues==null || dialog->AtkValuesCount<5) return true;
        var tab=chest->GetComponentNodeById((uint)(9+move.Page));
        var radio=tab==null?null:tab->AtkResNode.GetAsAtkComponentRadioButton();
        if(radio==null || radio->OwnerNode!=tab || !radio->IsSelected || !ReadBags(t) || !ReadCells(ChestTab(move.Page),t.Scratch)) return true;
        var values=dialog->AtkValues;
        if(!t.Guard.Matches(t.Bags) || !t.Scratch.AsSpan().SequenceEqual(t.Pages[move.Page]) ||
           !receipt.AllowsAmount(values[2].UInt,values[3].UInt,values[4].UInt,input->NumericInput->Value,
               t.Bags[move.BagIndex],t.Scratch[move.Slot]) ||
           DepositPlan.Next(t.Bags,t.Pages,t.Rules,t.Limits,t.Loot)!=move)
        { EndPanel("Mengendialog • Menge, Fach oder Bestand geändert. Keine Bestätigung."); return true; }
        run.Status=$"Gildentruhe • {move.Quantity} Stück bestätigen";
        if(!Permit(AutomationAction.MengeBestätigen)) return true;
        receipt.MarkAmountSent();
        t.Timeout=now+12000;
        t.WaitUntil=now+500;
        safety.Note($"Fach {move.Page} • {move.Quantity} Stück angefordert • warte auf beide Bestände");
        dialog->FireCallbackInt(move.Quantity);
        return true;
    }

    private unsafe void TransferTick(long now,WorkshopTrip route,PanelRun run,Transfer t)
    {
        if(now>t.Timeout) { EndPanel("Zeitlimit bei der Einlagerung. Fachrechte und Bestände kontrollieren."); return; }
        if(now<t.WaitUntil) return;
        if(t.Closing)
        {
            if(ChestShown() || CharacterOccupied()) return;
            if(t.Blocked!=null) EndPanel(t.Blocked);
            else StorageComplete(route,t.Total);
            return;
        }
        if(!ChestShown())
        {
            if(t.Seen) EndPanel("Truhe vorzeitig geschlossen.");
            return;
        }
        t.Seen=true;
        if(QuantityDialog(now,run,t)) return;
        if(InventoryBusy())
        {
            if(!t.WaitingForInventory) safety.Note("Offene Inventaraktion • warten");
            t.WaitingForInventory=true;
            run.Status="Warte auf Abschluss der Inventaraktion";
            return;
        }
        if(t.WaitingForInventory)
        {
            t.WaitingForInventory=false;
            safety.Note("Inventar wieder frei");
        }
        var agent=AgentFreeCompanyChest.Instance();
        var ui=RaptureAtkUnitManager.Instance();
        if(agent==null || ui==null || !agent->IsAddonReady()) return;
        var addon=ui->GetAddonByName("FreeCompanyChest");
        if(addon==null || !addon->IsVisible || !addon->IsReady || addon->Id==0 ||
            addon->Id!=agent->GetAddonId() || addon->AtkValues==null || addon->AtkValuesCount<=10 ||
            addon->AtkValues[10].UInt!=0) return;
        if(t.Addon!=0 && t.Addon!=addon->Id) { EndPanel("Truhensitzung geändert."); return; }
        t.Addon=addon->Id;
        if(t.Selected!=0 && t.Requested==0)
        {
            var selected=ChestButton(addon,t.Selected);
            if(selected==null || !selected->IsSelected)
            { EndPanel("Fach manuell gewechselt oder Zugriff verloren."); return; }
        }
        if(t.Settling)
        {
            if(!ReadBags(t)) return;
            if(t.Blocked==null && t.HasLoot())
            { EndPanel("Verkaufsartikel wieder im Inventar. Bestände prüfen."); return; }
            if(t.LastPage!=0)
            {
                if(!ReadCells(ChestTab(t.LastPage),t.Scratch)) return;
                if(!t.Scratch.AsSpan().SequenceEqual(t.Pages[t.LastPage]))
                { EndPanel("Zielfach nach Transfer geändert. Einlagerung prüfen."); return; }
            }
            if(!t.Guard.Matches(t.Bags)) { EndPanel("Inventar vor Abschluss geändert."); return; }
            if(!Permit(AutomationAction.TruheSchließen)) return;
            t.Closing=true;
            addon->Close(true);
            return;
        }
        if(t.Pending is {} receipt)
        {
            var move=receipt.Move;
            var button=ChestButton(addon,move.Page);
            if(button==null || !button->IsSelected) { EndPanel("Aktives Fach geändert. Transfer prüfen."); return; }
            if(!ReadBags(t) || !ReadCells(ChestTab(move.Page),t.Scratch)) return;
            if(!t.Guard.Matches(t.Bags,move.BagIndex))
            { EndPanel("Andere Inventarplätze während der Verschiebung verändert."); return; }
            var result=receipt.Observe(now,t.Bags[move.BagIndex],t.Scratch[move.Slot]);
            if(result==ReceiptState.Waiting) return;
            if(result==ReceiptState.Reverted)
            { EndPanel("Transferbestätigung zurückgenommen. Bestände kontrollieren."); return; }
            for(int i=0;i<t.Scratch.Length;i++)
                if(i!=move.Slot && t.Scratch[i]!=t.Pages[move.Page][i])
                { EndPanel("Parallele Änderung im Zielfach. Beide Bestände prüfen."); return; }
            if(t.Loot!=null && !t.Loot.Confirm(move))
            { EndPanel("Beutemenge widersprüchlich."); return; }
            t.Scratch.CopyTo(t.Pages[move.Page],0);
            t.LastPage=move.Page;
            t.Total+=move.Quantity;
            roundItems+=move.Quantity;
            DepositLog($"{route.Target.Name} • {move.Quantity} × {ItemName(move.Source.Id)} → Fach {move.Page}, Zeile {move.Slot/5+1}, Spalte {move.Slot%5+1}");
            RememberTransfer(route,move);
            t.Guard.Confirm(move.BagIndex,t.Bags[move.BagIndex]);
            safety.TransferConfirmed(now);
            safety.Note("Einlagerung beidseitig bestätigt");
            t.Pending=null;
            t.Timeout=now+15000;
            return;
        }
        if(!ReadBags(t)) return;
        if(!t.Guard.Matches(t.Bags)) { EndPanel("Inventar während des Auftrags geändert."); return; }
        if(t.Scan<=5)
        {
            int page=t.Scan;
            if(!t.HasLoot(page) ||
                ChestButton(addon,page)==null)
            {
                if(t.Requested!=0) { EndPanel("Fachwechsel nicht bestätigt."); return; }
                t.Scan++;
                return;
            }
            run.Status=$"Gildentruhe • Fach {page} prüfen";
            if(!SelectPage(t,addon,page,now) || !ReadCells(ChestTab(page),t.Scratch)) return;
            if(!t.Pages.TryGetValue(page,out var saved))
            {
                t.Pages.Add(page,(Cell[])t.Scratch.Clone());
                t.WaitUntil=now+450;
                return;
            }
            if(!saved.AsSpan().SequenceEqual(t.Scratch)) { t.Scratch.CopyTo(saved,0); return; }
            t.Scan++;
            t.Timeout=now+15000;
            return;
        }
        var plan=DepositPlan.Next(t.Bags,t.Pages,t.Rules,t.Limits,t.Loot);
        if(plan is not {} next)
        {
            if(t.HasLoot())
                t.Blocked=t.Loot!=null ? $"{t.Total} Stück bestätigt. Rest im Inventar. Mischstapel, Zielplatz und Rechte prüfen." : t.Rules.UseRows
                    ? $"{t.Total} Stück bestätigt. Rest im Inventar • Platz im zugewiesenen Zeilenbereich und Fachrechte prüfen."
                    : $"{t.Total} Stück bestätigt. Rest im Inventar • Platz, Fach oder Freigabe prüfen.";

            t.Timeout=now+15000;
            run.Status="Lagerbestand aktualisieren und Truhe schließen";
            // Give the existing chest reader time to capture the settled inventory.
            t.WaitUntil=now+3000;
            t.Settling=true;
            return;
        }
        run.Status=$"Einlagern • {next.Quantity} × {ItemName(next.Source.Id)} → Fach {next.Page}, Zeile {next.Slot/5+1}, Spalte {next.Slot%5+1}";
        if(t.Requested!=0 && t.Requested!=next.Page)
        { EndPanel("Ziel während des Fachwechsels geändert."); return; }
        if(!SelectPage(t,addon,next.Page,now) || !ReadCells(ChestTab(next.Page),t.Scratch)) return;
        if(!t.Scratch.AsSpan().SequenceEqual(t.Pages[next.Page]))
        { EndPanel("Truheninhalt zwischenzeitlich geändert. Rest im Inventar."); return; }
        if(health.State(now,config.PollSeconds)!=SyncState.Connected || arrivals.Pending) return;
        if(!Permit(AutomationAction.Einlagerung)) return;
        t.Pending=new(next);
        t.SentAt=now;
        t.OpenedNumeric=t.BoundNumeric=0;
        t.Timeout=now+18000;
        t.WaitUntil=now+500;
        agent->MoveItemInChest((InventoryType)(next.BagIndex/35),(uint)(next.BagIndex%35),
            ChestTab(next.Page),(uint)next.Slot);
        var numeric=ui->GetAddonByName("InputNumeric");
        if(numeric!=null && numeric->IsVisible) t.OpenedNumeric=numeric->Id;
    }
}
