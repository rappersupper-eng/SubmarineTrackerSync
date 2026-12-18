using Dalamud.Game.ClientState.Conditions;
using Dalamud.Bindings.ImGui;
using System.Numerics;
using System.Text;
using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SubmarineTrackerSync;

[Serializable]
public partial class Config : IPluginConfiguration
{
    public int Version {get;set;}=1;
    public string MemberToken="", Alias="";
    public bool OverlayPinned;
    public bool AutoOpenOnReturn = true;
    public int PollSeconds = 15, RetrySeconds = 30;
    public string Project="", Key="", Code="";
}

public sealed partial class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly Config config;
    private readonly string path;
    private readonly ICondition condition;
    private readonly TrackerChanges changes = new();
    private FileSystemWatcher? watcher;
    private bool InDuty => condition[ConditionFlag.BoundByDuty] ||
        condition[ConditionFlag.BoundByDuty56] || condition[ConditionFlag.BoundByDuty95];
    private readonly bool susRegistered, snRegistered;
    private bool noteOpen;
    private string noteFeedback="";
    private bool open, overlay, active;
    private Service? service;
    private Service.Snapshot? state;
    private Task<Service.Snapshot>? job;
    private long nextReturn = long.MaxValue;
    private long check;
    private readonly SyncHealth health = new();
    private int pollDraft, retryDraft;
    private string input="",status="",warning="";
    private bool connecting, leaving, manualSync;
    private string aliasDraft;
    private string noteDraft="";
    private bool noteDirty, savingNote;
    private string teamDraft="";

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IFramework framework, ICondition condition,IChatGui chat,IDataManager data)
    {
        this.condition=condition;
        this.chat=chat;
        this.data=data;
        payRegistered=commands.AddHandler("/spay",new CommandInfo((_,_)=>TogglePay()){HelpMessage="Abrechnungen und Auszahlungen"});
        storageRegistered=commands.AddHandler("/slager",new CommandInfo((_,_)=>storageOpen=!storageOpen){HelpMessage="FC-Lager und Mindestbestände"});
        this.pi=pi;
        this.commands=commands;
        this.framework=framework;
        config=pi.GetPluginConfig() as Config??new Config();
        if (config.MemberToken.Length!=64)
        {
            config.MemberToken=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            pi.SavePluginConfig(config);
        }
        aliasDraft=config.Alias;
        pollDraft = config.PollSeconds = Math.Clamp(config.PollSeconds, 5, 600);
        retryDraft = config.RetrySeconds = Math.Clamp(config.RetrySeconds, 5, 600);
        path=Path.Combine(pi.ConfigDirectory.Parent!.FullName,"SubmarineTracker","submarine-sqlite.db");
        adminRegistered=commands.AddHandler("/sadmin",new CommandInfo((_,_)=>adminOpen=!adminOpen){HelpMessage="Rollen und FC-Rechte"});
        commands.AddHandler("/stsync",new CommandInfo((_,_)=>open=!open){HelpMessage="Teamverwaltung"});
        var toggleOverlay = new CommandInfo((_,_)=>overlay=!overlay){HelpMessage="Team-Overlay ein- oder ausblenden"};
        commands.AddHandler("/stteam",toggleOverlay);
        susRegistered = commands.AddHandler("/sus",toggleOverlay);
        snRegistered=commands.AddHandler("/sn",new CommandInfo((_,_)=>noteOpen=true){HelpMessage="Eigene Teamnotiz bearbeiten"});
        if (config.Code!="" && !HasName(config.Alias)) open=true;
        pi.UiBuilder.Draw+=Draw;
        pi.UiBuilder.OpenConfigUi+=Show;
        pi.UiBuilder.OpenMainUi+=Show;
        framework.Update+=Tick;
    }
    private void Show()=>open=true;
    private void Stop()
    {
        pendingAction=null;
        service?.Dispose();
        service=null;
        job=null;
        state=null;
        noteFeedback=noteDraft="";
        noteDirty=savingNote=false;
        manualSync=leaving=false;
        nextReturn=long.MaxValue;
        teamDraft="";
        connecting=false;
        watcher?.Dispose();
        watcher=null;
        health.Reset();
        ResetStorage();
        ResetPay();
        events.Reset();
        status=warning="";
    }
    public void Dispose()
    {
        framework.Update-=Tick;
        pi.UiBuilder.Draw-=Draw;
        pi.UiBuilder.OpenConfigUi-=Show;
        pi.UiBuilder.OpenMainUi-=Show;
        if (payRegistered) commands.RemoveHandler("/spay");
        if (storageRegistered) commands.RemoveHandler("/slager");
        if (adminRegistered) commands.RemoveHandler("/sadmin");
        commands.RemoveHandler("/stsync");
        if (snRegistered) commands.RemoveHandler("/sn");
        if (susRegistered) commands.RemoveHandler("/sus");
        commands.RemoveHandler("/stteam");
        Stop();
    }
    private void Start(bool create=false,ulong share=0,string? name=null,bool leave=false,string? note=null,bool manual=false,bool changed=false,AdminCommand? command=null,StockCommand? stock=null)
    {
        if (!active || job!=null || !HasName(config.Alias)) return;
        var worker=service??=new Service(path,config.Project,config.Key,config.Code,config.MemberToken);
        var alias=config.Alias.Trim();
        manualSync=manual;
        leaving=leave || command?.Action is "delete" or "move";
        var join=connecting && !create;
        savingNote=note!=null;
        var accounting=payOpen;
        if (accounting) payRefresh=false;
        job=Task.Run(()=>worker.Poll(create,share,name,alias,leave,note,manual || changed,join,command,stock,accounting));
    }
    private void ScheduleNextReturn(long utc)
    {
        nextReturn=long.MaxValue;
        if (state==null) return;
        foreach (var group in state.Team.Values)
            foreach (var boat in group.Boats)
                if (boat.Return>utc && boat.Return<nextReturn)
                    nextReturn=boat.Return;
    }

    private void Tick(IFramework _)
    {
        var now=Environment.TickCount64;
        if (now>=check)
        {
            check=now+1000;
            active=pi.InstalledPlugins.Any(p=>p.InternalName=="SubmarineTracker" && p.IsLoaded);
            if (!active) { Stop(); return; }
            if (watcher==null && config.Code!="" && Directory.Exists(Path.GetDirectoryName(path)))
            {
                try { watcher=changes.Watch(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // Regular polling remains available when the directory cannot be watched.
                }
            }
        }
        if (!active) return;
        // Consume all simultaneous arrivals once, independently of network activity.
        var utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (utc>=nextReturn)
        {
            if (config.ChatReturn) changes.Signal(now-200);
            if (config.AutoOpenOnReturn && !InDuty) overlay=true;
            ScheduleNextReturn(utc);
        }
        if (job is { IsCompleted:true })
        {
            try
            {
                var previous=state?.Title;
                state=job.GetAwaiter().GetResult();
                if (leaving)
                {
                    Stop();
                    config.Code=input="";
                    pi.SavePluginConfig(config);
                    return;
                }
                if (savingNote) noteFeedback=state.Notes.ContainsKey(MyId)?"Notiz gespeichert.":"Notiz gelöscht.";
                if (savingNote || !noteDirty)
                {
                    noteDraft=state.Notes.GetValueOrDefault(MyId)??"";
                    noteDirty=false;
                }
                ReceivePay(state);
                NotifyStock(state,utc);
                NotifyFleet(state,utc);
                ScheduleNextReturn(utc);
                if (previous!=state.Title) teamDraft=state.Title;
                warning=state.Warning;
                if (connecting) { pi.SavePluginConfig(config); input=""; }
                status=(manualSync?"Manuell abgeglichen • ":"")+$"Stand {DateTime.Now:T}   •   {state.Team.Count}/10 FCs";
                health.Complete(now,!state.Incomplete);
            }
            catch (Exception ex)
            {
                events.Reset();
                ResetStorage();
                ResetPay();
                payFeedback="Serverantwort fehlt. Verlauf prüfen, bevor du erneut bestätigst.";
                if (savingNote) noteFeedback="Speichern fehlgeschlagen. Bitte erneut versuchen.";
                status=ex is HttpRequestException or TaskCanceledException
                    ? "Verbindung fehlgeschlagen. Projekt, Schlüssel und Code prüfen."
                    : "Daten nicht lesbar. Tracker-Datenbank und Supabase prüfen.";
                if (ex is AccessDeniedException)
                {
                    status="Zugriff abgelehnt. Mitgliedschaft und Rechte prüfen.";
                    state=null;
                    nextReturn=long.MaxValue;
                    service?.Dispose();
                    service=null;
                    pendingAction=null;
                    noteDraft=teamDraft=warning="";
                    noteDirty=false;
                }
                if (connecting)
                {
                    input=Invitation();
                    config.Code="";
                    service?.Dispose();
                    service=null;
                }
                health.Complete(now,false);
            }
            job=null;
            manualSync=false;
            savingNote=false;
            leaving=false;
            connecting=false;
        }
        if (job==null && HasName(config.Alias) && config.Code!="")
        {
            var due=health.Due(now,config.PollSeconds,config.RetrySeconds);
            var changed=(health.Failures==0 || due) && changes.Take(now);
            if (changed || due || (payOpen && payRefresh)) Start(changed:changed);
            else if (health.Failures==0 && state is { Rights.Secured:true, Inventory: { } stocks } &&
                reader.Scan(now,utc,state.Team,stocks) is { } scan) Start(stock:scan);
        }
    }
    private void Draw()
    {
        if (open)
        {
            ImGui.SetNextWindowSize(new System.Numerics.Vector2(570,440),ImGuiCond.FirstUseEver);
            if (ImGui.Begin("Submarine Tracker Sync###sts-main",ref open))
            {
                if (!active) ImGui.TextUnformatted("Bitte SubmarineTracker installieren und aktivieren.");
                else Main();
            }
            ImGui.End();
        }
        if (noteOpen)
        {
            ImGui.SetNextWindowSize(new Vector2(430,185),ImGuiCond.FirstUseEver);
            if (ImGui.Begin("Meine Teamnotiz###sts-note",ref noteOpen)) NoteEditor();
            ImGui.End();
        }
        if (payOpen) DrawPay();
        if (storageOpen) DrawStorage();
        if (adminOpen) DrawAdmin();
        if (overlay && !InDuty) DrawOverlay();
    }

    private void PinControl()
    {
        if (ImGui.Checkbox("Anpinnen",ref config.OverlayPinned))
            pi.SavePluginConfig(config);
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted("Position und Größe des Overlays fixieren. Auch unter /stsync lösbar.");
            ImGui.EndTooltip();
        }
    }

    private void DrawOverlay()
    {
        var flags=config.OverlayPinned ? ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize : ImGuiWindowFlags.None;
        var unit=ImGui.GetFontSize();
        ImGui.SetNextWindowBgAlpha(config.BackgroundAlpha);
        if (resetBounds) ImGui.SetNextWindowPos(new Vector2(80,80),ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(36*unit,23*unit),resetBounds?ImGuiCond.Always:ImGuiCond.FirstUseEver);
        resetBounds=false;
        ImGui.SetNextWindowSizeConstraints(new Vector2((config.ShowCondition?23:18)*unit*config.TextScale,8*unit),new Vector2(float.MaxValue));
        if (ImGui.Begin("Team • U-Boote###sts-overlay",ref overlay,flags))
        {
            ImGui.SetWindowFontScale(config.TextScale);
            PinControl();
            if (active && state!=null)
            {
                ImGui.SameLine();
                ImGui.TextUnformatted($"{state.Team.Count} FCs  ·  {state.Team.Values.Sum(g=>g.Boats.Length)} Boote");
            }
            ImGui.PushTextWrapPos(0f);
            if (!active) ImGui.TextUnformatted("SubmarineTracker inaktiv");
            else if (!HasName(config.Alias)) ImGui.TextUnformatted("Anzeigenamen unter /stsync speichern");
            else if (config.Code=="") ImGui.TextUnformatted("Team über /stsync verbinden");
            else DrawHealth();
            ImGui.PopTextWrapPos();
            if (active && state!=null)
            {
                StockWarnings();
                Fleet(true);
                if (config.ShowNotes) OverlayNotes();
            }
        }
        ImGui.End();
    }

    private void DrawHealth()
    {
        var now=Environment.TickCount64;
        var (label,color)=health.State(now,config.PollSeconds) switch
        {
            SyncState.Connected => ("Verbunden",new Vector4(.38f,.94f,.55f,1f)),
            SyncState.Delayed => ("Verzögert",new Vector4(1f,.82f,.24f,1f)),
            SyncState.Failed => ("Verbindungsfehler",new Vector4(1f,.37f,.33f,1f)),
            _ => ("Noch kein Abgleich",new Vector4(.75f,.8f,.9f,1f))
        };
        var detail="";
        if (health.Age(now) is long age)
        {
            var seconds=age/1000;
            var elapsed=seconds<60 ? $"{seconds} s" : seconds<3600
                ? $"{seconds/60} min {seconds%60} s" : $"{seconds/3600} h {seconds/60%60} min";
            detail=$" · Letzter Erfolg vor {elapsed}";
        }
        else if (health.Failures>0) detail=" · Noch kein Abgleich";
        ImGui.PushStyleColor(ImGuiCol.Text,color);
        ImGui.TextUnformatted(label+detail);
        ImGui.PopStyleColor();
        if (health.Failures>0)
        {
            ImGui.TextUnformatted($"{health.Failures} Fehlversuche · Wiederholung alle {config.RetrySeconds} s");
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted(state?.Incomplete==true && warning!="" ? warning : status);
                ImGui.EndTooltip();
            }
        }
        ImGui.Separator();
    }

    private void OverlayRows(ulong id,Group g,long now)
    {
        var unit=ImGui.GetFontSize();
        var wide=config.ShowPickup && ImGui.GetContentRegionAvail().X>=32*unit;
        var columns=2+(config.ShowRank?1:0)+(config.ShowCondition?1:0)+(wide?1:0);
        if (!ImGui.BeginTable($"##boats{id}",columns,ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp)) return;
        ImGui.TableSetupColumn("U-Boot",ImGuiTableColumnFlags.WidthStretch,1.3f);
        if (config.ShowCondition) ImGui.TableSetupColumn("Zustand",ImGuiTableColumnFlags.WidthFixed,5.6f*unit);
        if (config.ShowRank) ImGui.TableSetupColumn("Lv.",ImGuiTableColumnFlags.WidthFixed,2.4f*unit);
        ImGui.TableSetupColumn("Rückkehr",ImGuiTableColumnFlags.WidthFixed,5.9f*unit);
        if (wide) ImGui.TableSetupColumn("Melder",ImGuiTableColumnFlags.WidthStretch,1f);
        ImGui.TableHeadersRow();
        for (int i=0;i<g.Boats.Length;i++)
        {
            var b=g.Boats[i];
            var name=g.Labels?.GetValueOrDefault(b.Id) ?? state?.Local.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(b.Id) ?? $"Boot {i+1}";
            var report=g.Pickups?.GetValueOrDefault(b.Id);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(name);
            if (config.ShowPickup && !wide && report!=null)
            {
                ImGui.PushTextWrapPos(0);
                ImGui.TextUnformatted("Abholung: "+(state?.Members.GetValueOrDefault(report.Member)??report.By));
                ImGui.PopTextWrapPos();
            }
            if (config.ShowCondition)
            {
                ImGui.TableNextColumn();
                int? value=g.Condition!=null && g.Condition.TryGetValue(b.Id,out var raw)?raw:null;
                ImGui.TextUnformatted(Durability.Display(value));
            }
            if (config.ShowRank)
            {
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(b.Rank.ToString());
            }
            ImGui.TableNextColumn();
            var color=b.Return==0 ? new Vector4(.72f,.78f,.85f,1f) :
                b.Return<=now ? config.ReadyColor : config.SailingColor;
            ImGui.PushStyleColor(ImGuiCol.Text,color);
            ImGui.TextUnformatted(b.Collected(g.Pickups?.GetValueOrDefault(b.Id)?.At) ? "Abgeholt" : Time(b.Return,now));
            ImGui.PopStyleColor();
            var hover=ImGui.IsItemHovered();
            if (wide)
            {
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(report==null?"–":state?.Members.GetValueOrDefault(report.Member)??report.By);
                hover|=ImGui.IsItemHovered();
            }
            if (hover)
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted(name);
                if (b.Return!=0) ImGui.TextUnformatted($"Rückkehr: {DateTimeOffset.FromUnixTimeSeconds(b.Return).ToLocalTime():dd.MM. HH:mm:ss}");
                if (config.ShowPickup) ImGui.TextUnformatted(report==null?"Keine Abholmeldung":"Abholmeldung: "+ReportText(report));
                ImGui.EndTooltip();
            }
        }
        ImGui.EndTable();
    }

    private static bool HasName(string value) =>
        !string.IsNullOrWhiteSpace(value) && !value.Contains('#') && !value.Any(char.IsControl)
        && value.Trim().EnumerateRunes().Count()<=32;

    private void NoteEditor()
    {
        if (!active || !HasName(config.Alias) || state==null ||
            !state.Members.ContainsKey(MyId))
        {
            ImGui.TextUnformatted("Bitte zuerst in /stsync mit Anzeigenamen verbinden.");
            if (ImGui.Button("Teamverwaltung öffnen")) open=true;
            return;
        }
        ImGui.TextUnformatted($"{config.Alias} • Für alle im Team sichtbar");
        if (savingNote) { ImGui.TextUnformatted("Speichere ..."); return; }
        ImGui.SetNextItemWidth(-1f);
        if (ImGui.InputText("##note",ref noteDraft,405))
        {
            noteDraft=string.Concat(noteDraft.EnumerateRunes().Take(100).Select(r=>r.ToString()));
            noteDirty=true;
            noteFeedback="";
        }
        ImGui.TextUnformatted($"{noteDraft.EnumerateRunes().Count()}/100");
        if (job==null)
        {
            if (ImGui.Button("Speichern")) Start(note:noteDraft.Trim());
            ImGui.SameLine();
            if (ImGui.Button("Löschen")) Start(note:"");
        }
        else ImGui.TextUnformatted("Synchronisiere ...");
        ImGui.TextUnformatted(noteFeedback);
    }

    private void OverlayNotes()
    {
        if (state==null || state.Notes.Count==0 ||
            !ImGui.CollapsingHeader("Teamnotizen###sts-notes",ImGuiTreeNodeFlags.DefaultOpen)) return;
        var mine=MyId;
        ImGui.PushTextWrapPos(0f);
        foreach (var (id,alias) in state.Members.OrderByDescending(x=>x.Key==mine).ThenBy(x=>x.Value))
        {
            if (!state.Notes.TryGetValue(id,out var note) || string.IsNullOrWhiteSpace(note)) continue;
            ImGui.TextUnformatted($"{alias}{(id==mine?" (du)":"")}: {note}");
        }
        ImGui.PopTextWrapPos();
    }

    private string Invitation() => $"STS1:{config.Project}:{config.Key}:{config.Code}";

    private static bool ValidProject(string project,string key) =>
        Regex.IsMatch(project,@"\A[a-z0-9]{10,40}\z") &&
        Regex.IsMatch(key,@"\Asb_publishable_[A-Za-z0-9_-]{10,480}\z");

    private void Main()
    {
        ImGui.TextUnformatted(status);
        if (leaving) { ImGui.TextUnformatted("Verlasse Team ..."); return; }
        if (connecting) { ImGui.TextUnformatted("Verbinde ..."); return; }
        ImGui.InputText("Anzeigename *",ref aliasDraft,133);
        if (!HasName(aliasDraft))
            ImGui.TextUnformatted("Pflichtfeld • 1 bis 32 Zeichen ohne # und Steuerzeichen");
        else if (aliasDraft.Trim()!=config.Alias && job==null && ImGui.Button("Anzeigenamen speichern"))
        {
            config.Alias=aliasDraft.Trim();
            pi.SavePluginConfig(config);
            if (config.Code!="") Start();
        }
        if (!HasName(config.Alias)) return;
        PinControl();
        OverlaySettings();
        if (ImGui.Checkbox("Overlay bei Rückkehr automatisch öffnen",ref config.AutoOpenOnReturn))
            pi.SavePluginConfig(config);
        if (ImGui.CollapsingHeader("Sync-Intervalle"))
        {
            ImGui.SliderInt("Abruf (Sekunden)", ref pollDraft, 5, 600);
            ImGui.SliderInt("Nach Fehler (Sekunden)", ref retryDraft, 5, 600);
            if (ImGui.Button("Standardwerte"))
            {
                pollDraft=15;
                retryDraft=30;
            }
            ImGui.SameLine();
            if (ImGui.Button("Intervalle speichern"))
            {
                config.PollSeconds=pollDraft=Math.Clamp(pollDraft,5,600);
                config.RetrySeconds=retryDraft=Math.Clamp(retryDraft,5,600);
                pi.SavePluginConfig(config);
            }
            ImGui.TextUnformatted($"Aktiv: Abruf alle {config.PollSeconds} s, nach Fehlern {config.RetrySeconds} s");
        }
        if (config.Code=="")
        {
            ImGui.TextUnformatted("Einladung aus der Zwischenablage mit Strg+V einfügen.");
            ImGui.InputText("Einladung",ref input,1024,ImGuiInputTextFlags.Password);
            if (ImGui.Button("Team beitreten"))
            {
                var parts=input.Trim().Split(':');
                if (parts.Length!=4 || parts[0]!="STS1" || !ValidProject(parts[1],parts[2])
                    || parts[3].Length!=64 || !parts[3].All(Uri.IsHexDigit))
                {
                    status="Ungültige Einladung. Bitte die vollständige STS1-Einladung kopieren.";
                    return;
                }
                config.Project=parts[1];
                config.Key=parts[2];
                config.Code=parts[3].ToUpperInvariant();
                connecting=true;
                Start();
                return;
            }
            if (ImGui.CollapsingHeader("Neues Team erstellen (Teamleitung)"))
            {
                ImGui.InputText("Teamname (optional)",ref teamDraft,41);
                ImGui.InputText("Projekt-ID",ref config.Project,64);
                ImGui.InputText("Publishable Key",ref config.Key,512);
                if (ImGui.Button("Team erstellen"))
                {
                    config.Project=config.Project.Trim();
                    config.Key=config.Key.Trim();
                    if (!ValidProject(config.Project,config.Key))
                    {
                        status="Projekt-ID und öffentlichen sb_publishable_ Schlüssel prüfen.";
                        return;
                    }
                    if (!ValidName(teamDraft)) return;
                    config.Code=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                    connecting=true;
                    Start(true,name:teamDraft.Trim());
                }
            }
            return;
        }
        if (job==null)
        {
            if (ImGui.Button("Jetzt synchronisieren")) Start(manual:true);
            ImGui.SameLine();
            ImGui.TextUnformatted("Spätere Rückkehr pro Boot behalten");
        }
        else if (manualSync) ImGui.TextUnformatted("Teamdaten werden abgeglichen ...");
        if (ImGui.Button("Abrechnung /spay")) TogglePay();
        if (ImGui.Button("Lager /slager")) storageOpen=true;
        ImGui.SameLine();
        if (ImGui.Button("Verwaltung /sadmin")) adminOpen=true;
        if (state?.Rights?.Admin==true)
        {
            ImGui.SameLine();
            if (ImGui.Button("Einladung kopieren")) ImGui.SetClipboardText(Invitation());
        }
        ImGui.SameLine();
        if (ImGui.Button("Overlay")) overlay=!overlay;
        ImGui.SameLine();
        if (ImGui.Button("Lokal trennen"))
        {
            Stop();
            config.Code=input="";
            pi.SavePluginConfig(config);
            return;
        }
        if (job==null && state?.Rights?.Boss==false && !state.Pending && ImGui.Button("Team verlassen"))
            ImGui.OpenPopup("Austritt");
        if (ImGui.BeginPopup("Austritt"))
        {
            ImGui.TextUnformatted("Eigenen Listeneintrag entfernen und trennen?");
            if (job==null && ImGui.Button("Ja, verlassen"))
            {
                ImGui.CloseCurrentPopup();
                Start(leave:true);
            }
            ImGui.EndPopup();
        }
        if (warning!="") { ImGui.TextUnformatted(warning); if(ImGui.Button("OK")) warning=""; }
        if (state==null) return;
        ImGui.Separator();
        if (ImGui.CollapsingHeader($"Mitglieder ({state.Members.Count})###members",ImGuiTreeNodeFlags.DefaultOpen))
        {
            var mine=MyId;
            if (ImGui.Button("Meine Notiz bearbeiten")) noteOpen=true;
            foreach (var (id,alias) in state.Members.OrderBy(x=>x.Value))
            {
                ImGui.TextUnformatted($"{alias}  ·  {id[..6]}{(id==mine?" (du)":"")}");
                if (state.Notes.TryGetValue(id,out var note))
                {
                    ImGui.PushTextWrapPos(0f);
                    ImGui.TextUnformatted("    "+note);
                    ImGui.PopTextWrapPos();
                }
            }
            var latest=state.Team.Values.SelectMany(g=>g.Pickups?.Values.AsEnumerable()??Enumerable.Empty<Pickup>()).MaxBy(p=>p.At);
            ImGui.TextUnformatted(latest==null?"Noch keine Abholmeldung":"Letzte Abholmeldung: "+ReportText(latest));
        }
        if (state.Pending) { ImGui.TextUnformatted("Anfrage offen • Geräte-ID unter /sadmin"); return; }
        if (state.Rights?.Boss!=true) { Fleet(); return; }
        ImGui.InputText("Teamname",ref teamDraft,41);
        if (job==null && ImGui.Button("Teamnamen speichern") && ValidName(teamDraft) && teamDraft.Trim()!="")
            Start(name:teamDraft.Trim());
        ImGui.Separator();
        ImGui.TextUnformatted("Neue FCs werden dir zugewiesen. Weitere Rechte unter /sadmin.");
        foreach (var (id,entry) in state.Local)
        {
            ImGui.TextUnformatted($"{Label(id,entry)}   •   {entry.Boats.Length} Boote");
            ImGui.SameLine();
            if (state.Team.ContainsKey(id)) ImGui.TextUnformatted("Geteilt");
            else if (job==null && state.Rights.Catalog.Count<10 && ImGui.Button($"Freigeben##{id}")) Start(false,id);
        }
        ImGui.Separator();
        Fleet();
    }
    private bool ValidName(string name)
    {
        if (!name.Contains('#') && !name.Any(char.IsControl) && name.Length<=40) return true;
        status="Bitte maximal 40 Zeichen ohne # und Steuerzeichen verwenden.";
        return false;
    }

    private string Label(ulong id,Group g) =>
        g.Labels?.GetValueOrDefault(0u) ?? state?.Local.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(0u) ?? $"FC {id}";

    private static bool Header(string key,string label,Boat[] boats,long now,int collected)
    {
        int ready=boats.Count(b=>b.Return<=now)-collected;
        var color=ready==boats.Length ? new Vector4(.12549f,.74902f,.33333f,.6f)
            : ready>0 ? new Vector4(1f,.81569f,.27451f,.6f) : new Vector4(.85882f,.22745f,.20392f,.6f);
        string info=$"{ready}/{boats.Length} bereit";
        if (collected>0) info+=$"  ·  {collected} abgeholt";
        if (boats.Any(b=>b.Return>now)) info+="  ·  "+Time(boats.Where(b=>b.Return>now).Min(b=>b.Return),now);
        ImGui.PushStyleColor(ImGuiCol.Header,color);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered,color with { W=.82f });
        ImGui.PushStyleColor(ImGuiCol.HeaderActive,color with { W=1f });
        var expanded=ImGui.CollapsingHeader($"{label}    {info}###{key}",ImGuiTreeNodeFlags.DefaultOpen);
        ImGui.PopStyleColor(3);
        return expanded;
    }
    private static string Time(uint end,long now)
    {
        if (end==0) return "Im Hafen";
        if (end<=now) return "Fertig";
        var t=TimeSpan.FromSeconds(end-now);
        return $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}";
    }
    private string ReportText(Pickup p)
    {
        var who=state?.Members.GetValueOrDefault(p.Member)??p.By;
        return $"{who} · {DateTimeOffset.FromUnixTimeSeconds(p.At).ToLocalTime():dd.MM. HH:mm}";
    }
    private void Fleet(bool compact=false)
    {
        if (state==null) return;
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var all=state.Team.Values.SelectMany(g=>g.Boats).ToArray();
        var title=string.IsNullOrWhiteSpace(state.Title)?"Alle":state.Title;
        if (all.Length==0) { ImGui.TextUnformatted($"{title} • Keine FC freigegeben"); return; }
        int Collected(Group group) => group.Boats.Count(b=>b.Return<=now && b.Collected(group.Pickups?.GetValueOrDefault(b.Id)?.At));
        if (!Header("all",title,all,now,state.Team.Values.Sum(Collected))) return;
        foreach (var (id,g) in state.Team.OrderBy(x=>Label(x.Key,x.Value)))
        {
            if (!Header($"fc{id}",Label(id,g),g.Boats,now,Collected(g))) continue;
            if (compact)
            {
                OverlayRows(id,g,now);
                continue;
            }
            int index=0;
            foreach (var b in g.Boats)
            {
                index++;
                var name=g.Labels?.GetValueOrDefault(b.Id) ?? state.Local.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(b.Id) ?? $"Boot {index}";
                ImGui.TextUnformatted($"{name}   Lv. {b.Rank}");
                ImGui.SameLine();
                ImGui.PushStyleColor(ImGuiCol.Text,b.Return<=now ? new Vector4(.38f,.94f,.55f,1f) : new Vector4(1f,.72f,.55f,1f));
                ImGui.TextUnformatted(b.Collected(g.Pickups?.GetValueOrDefault(b.Id)?.At) ? "Abgeholt" : Time(b.Return,now));
                ImGui.PopStyleColor();
                if (g.Pickups?.GetValueOrDefault(b.Id) is { } report)
                {
                    ImGui.TextUnformatted("Abholmeldung: "+ReportText(report));
                }
            }
        }
    }
}
