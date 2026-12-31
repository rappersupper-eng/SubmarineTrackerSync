using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using System.Numerics;

namespace SubmarineTrackerSync;

public partial class Config
{
    public bool AutomationEnabled=false;
    public bool AutomationChecksEnabled;
    // 0 = full FC action, 1 = boats only, 2 = travel only.
    public Dictionary<ulong,int> OverlayModes=new();
    // Local hints only. Never used as an authorization or sent to the team.
    public Dictionary<ulong,ulong> AutomationCharacters=new();
}

internal sealed class DalamudAutomationRead(IDalamudPluginInterface pi,IClientState client) : IAutomationRead
{
    internal readonly MtrNavigation Nav=new(pi);
    public bool NavigationAvailable()=>Nav.Compatible();
    public bool GroundReady()=>Nav.GroundReady(client.TerritoryType);
    private readonly Dictionary<string,bool> installed=new(StringComparer.OrdinalIgnoreCase);
    private bool valid;
    internal void Refresh()
    {
        valid=false;
        installed.Clear();
        try
        {
            foreach (var plugin in pi.InstalledPlugins)
                installed[plugin.InternalName]=plugin.IsLoaded || installed.GetValueOrDefault(plugin.InternalName);
            valid=true;
        }
        catch (Exception) { installed.Clear(); }
    }
    public bool? Loaded(string plugin)
    {
        if (!valid) throw new InvalidOperationException();
        return installed.TryGetValue(plugin,out var loaded)?loaded:null;
    }
    public bool Flag(string channel)=>pi.GetIpcSubscriber<bool>(channel).InvokeFunc();
    public List<ulong> RegisteredCharacters()=>pi.GetIpcSubscriber<List<ulong>>(AutomationChecks.Characters).InvokeFunc();
}

public sealed partial class Plugin
{
    private readonly IPlayerState automationPlayer;
    private readonly DalamudAutomationRead automationRead;
    private string installerMessage="";
    private readonly bool automationRegistered;
    private readonly Queue<string> automationLog=new();
    private AutomationReport? automationReport;
    private long nextAutomationCheck;
    private ulong checkedCharacter,checkedCompany;
    private string? lastAutomationStatus;
    private void LogAutomation(string summary)
    {
        if (summary==lastAutomationStatus) return;
        lastAutomationStatus=summary;
        if (automationLog.Count>=8) automationLog.Dequeue();
        automationLog.Enqueue($"{DateTime.Now:T}   {summary}");
    }
    private string checkedAt="";

    private void ResetAutomationView()
    {
        automationReport=null;
        automationLog.Clear();
        lastAutomationStatus=null;
        checkedCharacter=checkedCompany=0;
        nextAutomationCheck=0;
    }

    private static unsafe ulong CurrentCompany()
    {
        var info=InfoProxyFreeCompany.Instance();
        return info==null?0:info->Id;
    }

    private void AutomationTick(long now)
    {
        if (!open || page is not (Page.Automation or Page.Plugins) || connecting || leaving)
        {
            if (automationReport!=null) ResetAutomationView();
            installerMessage="";
            return;
        }
        var checkIpc=config.AutomationEnabled && config.AutomationChecksEnabled && active;
        var cid=checkIpc && client.IsLoggedIn && automationPlayer.IsLoaded?automationPlayer.ContentId:0UL;
        if (checkedCharacter!=cid) ResetAutomationView();
        if (now<nextAutomationCheck) return;
        nextAutomationCheck=now+2000;
        checkedCharacter=cid;
        checkedCompany=cid==0?0:CurrentCompany();
        automationRead.Refresh();
        var updated=AutomationChecks.Read(automationRead,cid,checkIpc);
        if (automationReport!=null && !automationReport.Links.Select(l=>PluginSource.Shortcut(l.State))
            .SequenceEqual(updated.Links.Select(l=>PluginSource.Shortcut(l.State)))) installerMessage="";
        automationReport=updated;
        checkedAt=DateTime.Now.ToString("T");
    }

    private void OpenPluginList(string name,PluginShortcut shortcut)
    {
        var mode=shortcut==PluginShortcut.Install?PluginInstallerOpenKind.AllPlugins:PluginInstallerOpenKind.InstalledPlugins;
        try
        {
            if (pi.OpenPluginInstallerTo(mode,name))
            {
                installerMessage=shortcut==PluginShortcut.Install
                    ? $"In Dalamud die Installation von {name} bestätigen."
                    : $"{name} in Dalamud prüfen und bei Bedarf aktivieren.";
                return;
            }
        }
        catch (Exception) { }
        installerMessage=$"Bitte /xlplugins öffnen und nach {name} suchen.";
    }

    private void PluginManagement()
    {
        if (teamSetup.Waiting)
            Hint("Ersteinrichtung • Installiere oder aktiviere nur Submarine Tracker. Sobald er geladen ist, öffnen sich die Einstellungen für den Teambeitritt.");
        else Hint("Submarine Tracker ist für die Synchronisierung erforderlich. Die anderen drei Plugins unterstützen die Automatisierung.");
        if (ImGui.Button("Jetzt prüfen"))
        {
            nextAutomationCheck=0;
            automationReport=null;
            installerMessage="";
            return;
        }
        if (automationReport is not { } report) { Hint("Prüfung läuft …"); return; }
        Hint($"Stand {checkedAt} • automatische Aktualisierung alle 2 Sekunden");
        foreach (var link in report.Links)
        {
            var source=PluginSource.All.Single(x=>x.Name==link.Name);
            ImGui.Separator();
            var color=link.State is LinkState.Ready or LinkState.Installed?Accent:new Vector4(1,.74f,.35f,1);
            Tint(color,$"{source.SearchName}   •   {link.Detail}");
            Hint(link.Name switch
            {
                "SubmarineTracker"=>"Pflichtplugin • Bootsdaten • offizieller Dalamud-Katalog",
                "AutoRetainer"=>"Charakterwechsel und U-Boot-Aufträge",
                "Lifestream"=>"Reise zum Gildenhaus",
                _=>"Wegsuche und Bewegung"
            });
            var shortcut=PluginSource.Shortcut(link.State);
            if (shortcut==PluginShortcut.None) continue;
            bool install=shortcut==PluginShortcut.Install;
            var caption=install?"Schnellinstallation":"In Dalamud verwalten";
            if (ImGui.Button($"{caption}##setup-{link.Name}")) OpenPluginList(source.SearchName,shortcut);
            if (!install || source.Repository is not { } url) continue;
            Hint("Kein Treffer? Prüfe die folgende Quelle und füge sie bei Bedarf einmalig hinzu.");
            Hint(url);
            if (ImGui.Button($"Quelle kopieren & Einstellungen öffnen##repo-{link.Name}"))
            {
                ImGui.SetClipboardText(url);
                bool opened=false;
                try { opened=pi.OpenDalamudSettingsTo(SettingsOpenKind.Experimental); }
                catch (Exception) { }
                installerMessage=$"Quelle für {source.SearchName} kopiert. "+
                    (opened?"":"Öffne /xlsettings → Experimentell. ")+
                    "Unter Plugin-Repositorys einfügen, mit + hinzufügen, speichern und Schnellinstallation erneut öffnen.";
            }
        }
        if (installerMessage!="") Hint(installerMessage);
    }

    private void AutomationBody()
    {
        if(!AutomationRunning && travelNotice!="") Hint(travelNotice);
        if(AutomationRunning || safety.Locked && section is not (AutomationSection.History or AutomationSection.Safety))
        {
            DrawTrip(false);
            return;
        }
        switch(section)
        {
            case AutomationSection.Guilds: GuildSettings(); return;
            case AutomationSection.Safety: SafetySettings(); return;
            case AutomationSection.History: AutomationHistory(); return;
        }
        Heading("Charakter und Schnittstellen");
        if (ImGui.Button("Plugin-Verwaltung öffnen")) { Navigate(Page.Plugins); return; }
        Hint("Ordne hier den aktiven Charakter zu. Unter Gilden wählst du den Ablauf. Gestartet wird nur im Overlay.");
        if (ImGui.Checkbox("Schnittstellen prüfen",ref config.AutomationChecksEnabled))
        {
            ResetAutomationView();
            pi.SavePluginConfig(config);
        }
        ImGui.SameLine();
        if (ImGui.Button("Jetzt prüfen")) { nextAutomationCheck=0; automationReport=null; installerMessage=""; return; }
        if (automationReport is not { } report) { Hint("Prüfung läuft …"); return; }
        foreach (var link in report.Links)
            if (link.State is not (LinkState.Installed or LinkState.Ready)) Hint($"{link.Name} • {link.Detail}");
        if (!active) { Hint("Für die Vorprüfung SubmarineTracker aktivieren."); return; }
        if (!config.AutomationChecksEnabled)
        {
            Hint("Für die Charakterzuordnung und Statusabfragen die Schnittstellenprüfung aktivieren.");
            return;
        }
        var now=Environment.TickCount64;
        var utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var online=client.IsLoggedIn && automationPlayer.IsLoaded && automationPlayer.ContentId==checkedCharacter && checkedCharacter!=0;
        var fresh=state is { Pending:false,Incomplete:false,Rights.Secured:true } &&
            health.State(now,config.PollSeconds)==SyncState.Connected && !preLoginJob && !arrivals.Pending;
        var fc=checkedCompany;
        var group=state?.Team.GetValueOrDefault(fc);
        int ready=group==null?0:Voyages.Ready(group,utc);
        var assigned=config.AutomationCharacters.GetValueOrDefault(fc);
        var blocker=AutomationChecks.Blocker(report,checkedCharacter,fc,assigned,online,InDuty,fresh,group!=null,ready);
        var attention=new Vector4(1,.74f,.35f,1);
        Tint(blocker==null?Accent:attention,blocker==null?"Vorprüfung für die aktive FC bestanden":$"Prüfung der aktiven FC • {blocker}");
        ImGui.Spacing();
        Heading("Charakter und FC");
        if (online) Line(automationPlayer.CharacterName);
        if (fresh && online && group!=null && fc!=0)
        {
            Line($"{Label(fc,group)}   •   {ready}/{group.Boats.Length} abholbereit");
            Hint(assigned==0?"Noch keine lokale Zuordnung":assigned==checkedCharacter?
                "Dieser Charakter ist lokal zugeordnet.":"Anderer Charakter zugeordnet • zum Wechsel zuerst lösen.");
            if (assigned!=0)
            {
                if (ImGui.Button("Lokale Zuordnung lösen") && CurrentCompany()==fc && automationPlayer.ContentId==checkedCharacter)
                {
                    config.AutomationCharacters.Remove(fc);
                    LogAutomation("Lokale Zuordnung gelöst");
                    pi.SavePluginConfig(config);
                    return;
                }
            }
            else if (report.Registered && !InDuty && ImGui.Button("Diesen Charakter zuordnen"))
            {
                if (CurrentCompany()!=fc || automationPlayer.ContentId!=checkedCharacter)
                {
                    ResetAutomationView();
                    return;
                }
                config.AutomationCharacters[fc]=checkedCharacter;
                LogAutomation("Aktueller Charakter zugeordnet");
                pi.SavePluginConfig(config);
                return;
            }
        }
        Hint("Die Zuordnung bleibt auf diesem PC. Nur die aktive FC kann zugeordnet werden.");
        LogAutomation(blocker??"Vorprüfung bestanden");
        if(ImGui.Button("Gilden einrichten")) section=AutomationSection.Guilds;
    }

    private void AutomationHistory()
    {
        Heading("Letzter Auftrag");
        if(config.LastRound=="") Hint("Noch kein Abschlussbericht auf diesem Gerät.");
        if(!AutomationRunning && config.LastRound!="") Hint(config.LastRound);
        if(config.TransferHistory.Count!=0 && ImGui.CollapsingHeader("Bestätigte Einlagerungen • lokal"))
        {
            if(ImGui.Button("Lokale Einlagerungshistorie leeren"))
            { config.TransferHistory.Clear(); SaveSafety(); }
            for(int i=config.TransferHistory.Count-1;i>=0;i--) Hint(config.TransferHistory[i]);
        }
        if(chestLog.Count>0 && ImGui.CollapsingHeader("Einlagerungsprotokoll"))
            foreach(var entry in chestLog.Reverse()) Hint(entry);
        if(ImGui.CollapsingHeader("Prüfverlauf"))
            foreach(var entry in automationLog) Hint(entry);
        DrawSafetyLog();
    }

    private void GuildSettings()
    {
        Heading("Auftrag pro Gilde");
        if(!active || !config.AutomationChecksEnabled)
        {
            Hint("Aktiviere SubmarineTracker und die Schnittstellenprüfung.");
            if(ImGui.Button("Zur Einrichtung")) section=AutomationSection.Setup;
            return;
        }
        if(!client.IsLoggedIn || state is not { Pending:false,Incomplete:false,Rights.Secured:true } ||
           health.State(Environment.TickCount64,config.PollSeconds)!=SyncState.Connected || preLoginJob || arrivals.Pending)
        { Hint("Anmeldung und aktuellen Teamstand mit FC-Rechten abwarten."); return; }
        if(state.Team.Count==0) { Hint("Keine Gilde zugewiesen."); return; }
        var utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if(!state.Team.ContainsKey(selectedGuild))
        {
            selectedGuild=state.Team.ContainsKey(checkedCompany)?checkedCompany:state.Team.Keys.First();
            preview.Clear();
        }
        ImGui.SetNextItemWidth(Math.Min(26*Unit,ImGui.GetContentRegionAvail().X-4*Unit));
        if(ImGui.BeginCombo("Gilde##fcPick",Label(selectedGuild,state.Team[selectedGuild])))
        {
            foreach(var (id,group) in state.Team)
                if(ImGui.Selectable($"{Label(id,group)} • {Voyages.Ready(group,utc)} bereit###pick{id}",selectedGuild==id))
                {
                    selectedGuild=id;
                    preview.Clear();
                }
            ImGui.EndCombo();
        }
        ulong fc=selectedGuild;
        var g=state.Team[fc];
        int ready=Voyages.Ready(g,utc);
        var cid=config.AutomationCharacters.GetValueOrDefault(fc);
        Tint(ready>0?config.ReadyColor:Muted,$"{ready} von {g.Boats.Length} bereit");
        ImGui.SameLine();
        Hint(cid==0?"Charakter fehlt":cid==automationPlayer.ContentId?"Aktiver Charakter":"Charakterwechsel nötig");
        if(cid==0 && ImGui.Button("Zur Charakterzuordnung")) section=AutomationSection.Setup;
        int mode=config.OverlayModes.GetValueOrDefault(fc);
        if(!config.ChestRules.TryGetValue(fc,out var depositRules)) config.ChestRules[fc]=depositRules=new();
        depositRules.Capacity=state?.Inventory?.GetValueOrDefault(fc)?.PageCount??5;
        if(ImGui.Checkbox($"Einlagerung für diese FC freigeben##enable{fc}",ref depositRules.Enabled))
        {
            preview.Clear();
            SaveSafety();
        }
        bool storage=depositRules.Enabled;
        ImGui.SetNextItemWidth(Math.Min(22*Unit,ImGui.GetContentRegionAvail().X-10*Unit));
        if(ImGui.BeginCombo($"Overlay-Auftrag##mode{fc}",ModeText(mode,storage)))
        {
            for(int option=0;option<3;option++)
                if(ImGui.Selectable(ModeText(option,storage),mode==option))
                {
                    config.OverlayModes[fc]=mode=option;
                    preview.Clear();
                    SaveSafety();
                }
            ImGui.EndCombo();
        }
        Hint(mode==2?"Reise zur Werkstatt ohne Pultaktion.":"AutoRetainer holt aktivierte Boote ab, repariert und entsendet sie nach Plan. Ein Wechsel kann Teleportkosten verursachen.");
        if(!storage) Tint(Accent,"Truhe aus • Die Sortierung allein aktiviert keine Einlagerung.");
        else if(mode!=0) Hint("Für Einlagerung nach der Entsendung „Abholen und einlagern“ auswählen.");
        else Hint(depositRules.OnlyNew?"Truhe an • nur neue Beute":"Truhe an • auch vorhandene Verkaufsartikel nach FC-Regeln");
        if(storage && !depositRules.OnlyNew) Hint("In der Werkstatt im Overlay auch ohne fällige Boote möglich • Vorhandene Beute einlagern");
        if(ImGui.Button("Overlay anzeigen (/sus)")) overlay=true;
        ImGui.SameLine();
        if(ImGui.Checkbox("Simulation",ref simulate)) preview.Clear();
        if(simulate)
        {
            Hint("Wegtest im Overlay (/sus) bei der Gilde starten. Echte Reise, Pult und Truhe. In AutoRetainer Pult-Autostart und MultiMode ausschalten.");
            if(PrimaryButton("Nur Prüfbericht erstellen (ohne Bewegung)")) RunSimulation(fc);
            DrawSimulationReport(fc);
        }
        else Hint("Nur ein Klick auf Start im Overlay löst diesen Auftrag aus.");
        ImGui.Separator();
        DrawChestRules(fc);
        Hint("Gemeinsame Fachregeln findest du unter Lager → Team-Fachregeln.");
    }
}
