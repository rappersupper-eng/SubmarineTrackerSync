using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using System.Numerics;

namespace SubmarineTrackerSync;

public partial class Config
{
    public bool AutomationChecksEnabled;
    // 0 = full FC action, 1 = boats only, 2 = travel only.
    public Dictionary<ulong,int> OverlayModes=new();
    // Local hints only. Never used as an authorization or sent to the team.
    public Dictionary<ulong,ulong> AutomationCharacters=new();
}

internal sealed class DalamudAutomationRead(IDalamudPluginInterface pi) : IAutomationRead
{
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
        if (!open || page!=Page.Automation || connecting || leaving)
        {
            if (automationReport!=null) ResetAutomationView();
            installerMessage="";
            return;
        }
        var checkIpc=config.AutomationChecksEnabled && active;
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
                    ? $"In Dalamud die Installation von {name} bestätigen. Kein Treffer? Quelle unten hinzufügen."
                    : $"{name} in Dalamud prüfen und bei Bedarf aktivieren.";
                return;
            }
        }
        catch (Exception) { }
        installerMessage=$"Bitte /xlplugins öffnen und nach {name} suchen.";
    }

    private void DrawPluginSetup(AutomationReport report)
    {
        Hint($"Installationsstatus um {checkedAt} • automatische Aktualisierung");
        bool missing=false;
        foreach (var link in report.Links)
        {
            ImGui.Separator();
            var color=link.State is LinkState.Ready or LinkState.Installed?Accent:new Vector4(1,.74f,.35f,1);
            Tint(color,$"{link.Name}   •   {link.Detail}");
            var shortcut=PluginSource.Shortcut(link.State);
            if (shortcut==PluginShortcut.None) continue;
            bool install=shortcut==PluginShortcut.Install;
            var caption=install?"Schnellinstallation":"In Dalamud verwalten";
            if (ImGui.Button($"{caption}##setup-{link.Name}")) OpenPluginList(link.Name,shortcut);
            if (!install) continue;
            missing=true;
            var source=PluginSource.All.Single(x=>x.Name==link.Name);
            ImGui.SameLine();
            if (ImGui.Button($"Quelle kopieren##repo-{link.Name}"))
            {
                ImGui.SetClipboardText(source.Repository);
                installerMessage=$"Quelle für {link.Name} kopiert. In den experimentellen Einstellungen einfügen, mit + hinzufügen und speichern.";
            }
            Tip(source.Repository);
        }
        if (missing)
        {
            ImGui.Spacing();
            Hint("Kein Suchtreffer? Quelle kopieren und unter Experimentell in die benutzerdefinierten Plugin-Repositorys eintragen.");
            if (ImGui.Button("Repository-Einstellungen öffnen"))
            {
                bool opened=false;
                try { opened=pi.OpenDalamudSettingsTo(SettingsOpenKind.Experimental); }
                catch (Exception) { }
                installerMessage=opened?"Quelle prüfen, einfügen und speichern. Danach Schnellinstallation erneut öffnen."
                    :"Bitte /xlsettings öffnen und Experimentell auswählen.";
            }
        }
        if (installerMessage!="") Hint(installerMessage);
        ImGui.Separator();
    }

    private void AutomationBody()
    {
        Heading("Werkstatt, U-Boote und Gildentruhe");
        Hint("Start nur im Overlay (/sus) bei der gewünschten FC. Charakterwechsel und Teleportkosten möglich.");
        DrawTrip();
        if(!AutomationRunning && config.LastRound!="") Hint(config.LastRound);
        if(config.TransferHistory.Count!=0 && ImGui.CollapsingHeader("Bestätigte Einlagerungen • lokal"))
        {
            if(ImGui.Button("Lokale Einlagerungshistorie leeren"))
            { config.TransferHistory.Clear(); SaveSafety(); }
            for(int i=config.TransferHistory.Count-1;i>=0;i--) Hint(config.TransferHistory[i]);
        }
        if (AutomationRunning || safety.Locked) return;
        DrawProtection();
        if (ImGui.Checkbox("Schnittstellen prüfen",ref config.AutomationChecksEnabled))
        {
            ResetAutomationView();
            pi.SavePluginConfig(config);
        }
        ImGui.SameLine();
        if (ImGui.Button("Jetzt prüfen")) { nextAutomationCheck=0; automationReport=null; installerMessage=""; return; }
        if (automationReport is not { } report) { Hint("Prüfung läuft …"); return; }
        DrawPluginSetup(report);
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
        if (fresh && online && state!=null)
        {
            ImGui.Spacing();
            Heading("Freigegebene Flotten");
            Hint("Reise mit AutoRetainer und Lifestream. Bei einem Wechsel wird der aktuelle Charakter abgemeldet. vnavmesh bleibt optional.");
            Hint("U-Boot-Auftrag öffnet das Pult. AutoRetainer bearbeitet alle aktivierten fälligen Boote nach Plan und repariert defekte Teile.");
            Hint("Zum Pult bei Bedarf mit vnavmesh. Laufende Pultaktionen in AutoRetainer stoppen.");
            if(ImGui.Button("Overlay anzeigen (/sus)")) overlay=true;
            Hint("Jeder Klick auf Start gilt nur für die gewählte FC. Rückkehrmeldungen starten keinen Auftrag.");
            if(chestLog.Count>0 && ImGui.CollapsingHeader("Einlagerungsprotokoll"))
                foreach(var entry in chestLog.Reverse()) Hint(entry);
            foreach (var (id,g) in state.Team)
            {
                var count=Voyages.Ready(g,utc);
                var target=config.AutomationCharacters.GetValueOrDefault(id);
                ImGui.Separator();
                Line($"{Label(id,g)}   •   {count}/{g.Boats.Length} bereit   •   "+
                    (id==fc?"aktive FC":target!=0?"zugeordnet":"offen"));
                DrawChestRules(id);
                int mode=config.OverlayModes.GetValueOrDefault(id);
                bool storage=config.ChestRules.GetValueOrDefault(id)?.Enabled==true;
                if(ImGui.BeginCombo($"Overlay-Auftrag##mode{id}",ModeText(mode,storage)))
                {
                    for(int option=0;option<3;option++)
                    {
                        if(ImGui.Selectable(ModeText(option,storage),mode==option))
                        {
                            config.OverlayModes[id]=mode=option;
                            preview.Clear();
                            SaveSafety();
                        }
                    }
                    ImGui.EndCombo();
                }
                if(simulate && target!=0 && count>0 && !InDuty && ImGui.Button($"Vorschau##preview{id}"))
                    Preview(id,target,mode!=2,mode==0 && storage);
            }
        }
        LogAutomation(blocker??"Vorprüfung bestanden");
        if (ImGui.CollapsingHeader("Prüfverlauf"))
            foreach (var entry in automationLog) Hint(entry);
    }
}
