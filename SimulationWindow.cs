using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private ulong simulationFc;
    private void RunSimulation(ulong fc)
    {
        preview.Clear();
        simulationFc=fc;
        if(!simulate || AutomationRunning || safety.Running || safety.Locked || connecting || leaving ||
           !active || !config.AutomationChecksEnabled || !client.IsLoggedIn || !automationPlayer.IsLoaded ||
           state is not { Pending:false,Incomplete:false,Rights.Secured:true } ||
           !state.Team.TryGetValue(fc,out var group) || InDuty || preLoginJob || arrivals.Pending ||
           health.State(Environment.TickCount64,config.PollSeconds)!=SyncState.Connected)
        {
            preview.Add("Prüfen • Anmeldung, FC-Rechte und Teamabgleich müssen aktuell sein. Kein laufender Auftrag.");
            return;
        }

        long utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var cid=config.AutomationCharacters.GetValueOrDefault(fc);
        ulong current=automationPlayer.ContentId;
        var rules=config.ChestRules.GetValueOrDefault(fc);
        int mode=config.OverlayModes.GetValueOrDefault(fc);
        preview.Add($"{Label(fc,group)} • {DateTime.Now:HH:mm:ss} • {Voyages.Ready(group,utc)}/{group.Boats.Length} jetzt bereit");
        preview.Add($"Live-Auftrag • {ModeText(mode,rules?.Enabled==true)}. Der Test umfasst alle Schritte.");
        preview.Add("Ausgelesene Daten");
        int warnings=0;
        int unverified=0;
        void Note(bool ok,string text)
        {
            if(!ok) warnings++;
            preview.Add((ok?"OK • ":"Prüfen • ")+text);
        }

        VesselSnapshot? observed=null;
        try
        {
            automationRead.Refresh();
            var links=AutomationChecks.Read(automationRead,current,true);
            foreach(var l in links.Links) Note(l.State==LinkState.Ready,$"{l.Name} • {l.Detail}");
        }
        catch(Exception) { Note(false,"Pluginstatus nicht lesbar."); }

        if(cid==0) Note(false,"Kein Zielcharakter zugeordnet. Test mit Modellbooten.");
        else
        {
            try
            {
                var target=ReadDestination(fc,cid);
                observed=Snapshot(new WorkshopTrip(fc,target,current,0));
                Note(true,$"{target.Name}@{target.World} • "+(cid==current?"aktiver Charakter":"Charakterwechsel erforderlich"));
                CheckPanelOptions(observed,false);
                Note(true,"AutoRetainer • Entsendung und Inventarregeln");
            }
            catch(InvalidOperationException ex)
            {
                Note(false,observed==null?"Zielcharakter oder FC nicht bestätigt.":ex.Message);
            }
            catch(Exception) { Note(false,"AutoRetainer-Daten oder Pulteinstellungen nicht lesbar."); }
        }
        if(cid!=0 && cid==current)
        {
            try
            {
                var free=pi.GetIpcSubscriber<int>("AutoRetainer.PluginState.GetInventoryFreeSlotCount").InvokeFunc();
                Note(free>=config.MinimumFreeSlots,$"Inventar • {free} frei, mindestens {config.MinimumFreeSlots} erforderlich");
            }
            catch(Exception) { Note(false,"Inventarreserve nicht lesbar."); }
            try
            {
                bool matches=CurrentCompany()==fc;
                Note(matches,matches?"Aktive FC bestätigt.":"Aktive FC weicht vom Ziel ab.");
                bool house=pi.GetIpcSubscriber<bool?>("Lifestream.HasFreeCompanyHouse").InvokeFunc()==true;
                Note(house,house?"Lifestream meldet ein Gildenhaus.":"Kein bestätigtes Gildenhaus.");
            }
            catch(Exception) { Note(false,"Hausstatus nicht lesbar."); }
        }
        else { unverified++; preview.Add("Offen • Freie Plätze und Hauszugang des Zielcharakters"); }
        if(state.Inventory?.GetValueOrDefault(fc) is {} stock && stock.Confirmed(utc))
        {
            foreach(uint id in Catalog.Materials)
                Note(stock.Material(id)>0 && !stock.Low(id,utc),$"{ItemName(id)} • {stock.Material(id)} in der letzten bestätigten Truhe");
        }
        else { unverified++; preview.Add("Offen • Kein aktueller vollständiger Truhenbestand"); }
        if(rules?.Enabled!=true) preview.Add("Hinweis • Einlagerung nur im Test aktiviert.");
        var result=new Simulation();
        result.Run(group,observed,rules,utc,config.ActionSeconds,config.RoundLimit,config.GentleMode,config.GentleDelayMs,config.GentleIntervalMs);
        if(result.Boats>0) Note(true,$"{result.Boats} aktivierte Boote • Namen, Pläne und Timer für die virtuelle Rückkehr geprüft");
        preview.Add("Simulierter Ablauf");
        foreach(var step in result.Steps) preview.Add("Test • "+step);
        foreach(var issue in result.Issues) Note(false,issue);
        foreach(var move in result.Moves)
            preview.Add($"{move.Quantity} × {ItemName(move.Source.Id)} → Testfach {move.Page}, Zeile {move.Slot/5+1}, Platz {move.Slot%5+1}");
        preview.Add($"Ergebnis • {result.Actions} Modellaktionen • {warnings} Hinweise zur Prüfung • {unverified} fehlende Datenquellen");
        preview.Add("Keine Spielaktionen oder Gildenreservierung. Echte Wege, Reparatur, Truhenrechte und Platz vor Ort bleiben ungeprüft.");
    }

    private void DrawSimulationReport(ulong fc)
    {
        if(simulationFc!=fc || preview.Count==0) return;
        ImGui.Separator();
        if(ImGui.Button("Bericht kopieren")) ImGui.SetClipboardText(string.Join(Environment.NewLine,preview));
        ImGui.SameLine();
        if(ImGui.Button("Bericht schließen")) preview.Clear();
        foreach(string row in preview)
        {
            if(row.StartsWith("Prüfen •",StringComparison.Ordinal)) Tint(new(1,.75f,.39f,1),row);
            else if(row.StartsWith("OK •",StringComparison.Ordinal)) Tint(config.ReadyColor,row);
            else if(row is "Ausgelesene Daten" or "Simulierter Ablauf") Heading(row);
            else Line(row);
        }
    }
}
