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
public class Config : IPluginConfiguration
{
    public int Version {get;set;}=1;
    public string MemberToken="", Alias="";
    public bool AutoOpenOnReturn = true;
    public int PollSeconds = 15, RetrySeconds = 30;
    public string Project="", Key="", Code="";
}

public sealed class Plugin : IDalamudPlugin
{
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly Config config;
    private readonly string path;
    private readonly bool susRegistered;
    private bool open, overlay, active;
    private Service? service;
    private Service.Snapshot? state;
    private Task<Service.Snapshot>? job;
    private long nextReturn = long.MaxValue;
    private long lastCompleted,check;
    private bool retry;
    private int pollDraft, retryDraft;
    private long DelayMs => 1000L * (retry ? config.RetrySeconds : config.PollSeconds);
    private string input="",status="",warning="";
    private bool connecting, leaving;
    private string aliasDraft;
    private string noteDraft="";
    private bool noteDirty, savingNote;
    private string teamDraft="";

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IFramework framework)
    {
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
        commands.AddHandler("/stsync",new CommandInfo((_,_)=>open=!open){HelpMessage="Teamverwaltung"});
        var toggleOverlay = new CommandInfo((_,_)=>overlay=!overlay){HelpMessage="Team-Overlay ein- oder ausblenden"};
        commands.AddHandler("/stteam",toggleOverlay);
        susRegistered = commands.AddHandler("/sus",toggleOverlay);
        pi.UiBuilder.Draw+=Draw;
        pi.UiBuilder.OpenConfigUi+=Show;
        pi.UiBuilder.OpenMainUi+=Show;
        framework.Update+=Tick;
    }
    private void Show()=>open=true;
    private void Stop()
    {
        service?.Dispose();
        service=null;
        job=null;
        state=null;
        noteDraft="";
        noteDirty=savingNote=false;
        leaving=false;
        nextReturn=long.MaxValue;
        teamDraft="";
        connecting=false;
        lastCompleted=0;
        status=warning="";
    }
    public void Dispose()
    {
        framework.Update-=Tick;
        pi.UiBuilder.Draw-=Draw;
        pi.UiBuilder.OpenConfigUi-=Show;
        pi.UiBuilder.OpenMainUi-=Show;
        commands.RemoveHandler("/stsync");
        if (susRegistered) commands.RemoveHandler("/sus");
        commands.RemoveHandler("/stteam");
        Stop();
    }
    private void Start(bool create=false,ulong share=0,string? name=null,bool leave=false,string? note=null)
    {
        if (!active || job!=null) return;
        var worker=service??=new Service(path,config.Project,config.Key,config.Code,config.MemberToken);
        var alias=config.Alias=="" ? "Mitglied "+Service.MemberId(config.Code,config.MemberToken)[..6] : config.Alias;
        leaving=leave;
        savingNote=note!=null;
        job=Task.Run(()=>worker.Poll(create,share,name,alias,leave,note));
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
        }
        if (!active) return;
        // Consume all simultaneous arrivals once, independently of network activity.
        var utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (utc>=nextReturn)
        {
            if (config.AutoOpenOnReturn) overlay=true;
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
                if (savingNote || !noteDirty)
                {
                    noteDraft=state.Notes.GetValueOrDefault(Service.MemberId(config.Code,config.MemberToken))??"";
                    noteDirty=false;
                }
                ScheduleNextReturn(utc);
                if (previous!=state.Title) teamDraft=state.Title;
                if (state.Warning!="") warning=state.Warning;
                if (connecting) { pi.SavePluginConfig(config); input=""; }
                status=$"Stand {DateTime.Now:T}   •   {state.Team.Count}/10 FCs";
                retry=false;
            }
            catch (Exception ex)
            {
                status=ex is HttpRequestException or TaskCanceledException
                    ? "Verbindung fehlgeschlagen. Projekt, Schlüssel und Code prüfen."
                    : "Daten nicht lesbar. Tracker-Datenbank und Supabase prüfen.";
                if (connecting)
                {
                    input=Invitation();
                    config.Code="";
                    service?.Dispose();
                    service=null;
                }
                retry=true;
            }
            lastCompleted=now;
            job=null;
            savingNote=false;
            leaving=false;
            connecting=false;
        }
        if (job==null && config.Code!="" && (lastCompleted==0 || now-lastCompleted>=DelayMs)) Start();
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
        if (overlay)
        {
            ImGui.SetNextWindowSize(new System.Numerics.Vector2(365,350),ImGuiCond.FirstUseEver);
            if (ImGui.Begin("Team • U-Boote###sts-overlay",ref overlay))
            {
                ImGui.TextUnformatted(!active?"SubmarineTracker inaktiv":status==""?"Team über /stsync verbinden":status);
                if (active) Fleet(true);
            }
            ImGui.End();
        }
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
        if (ImGui.Button("Einladung kopieren")) ImGui.SetClipboardText(Invitation());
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
        if (job==null && ImGui.Button("Team verlassen"))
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
            var mine=Service.MemberId(config.Code,config.MemberToken);
            ImGui.InputText("Mein Anzeigename",ref aliasDraft,33);
            if (job==null && ImGui.Button("Anzeigenamen speichern") && ValidName(aliasDraft))
            {
                config.Alias=aliasDraft.Trim();
                pi.SavePluginConfig(config);
                Start();
            }
            if (state.Members.ContainsKey(mine) && !savingNote)
            {
                if (ImGui.InputText("Meine Teamnotiz",ref noteDraft,405))
                {
                    var runes=noteDraft.EnumerateRunes().Take(100);
                    noteDraft=string.Concat(runes.Select(r=>r.ToString()));
                    noteDirty=true;
                }
                ImGui.TextUnformatted($"{noteDraft.EnumerateRunes().Count()}/100");
                if (job==null)
                {
                    ImGui.SameLine();
                    if (ImGui.Button("Notiz speichern")) Start(note:noteDraft.Trim());
                    else if (state.Notes.ContainsKey(mine))
                    {
                        ImGui.SameLine();
                        if (ImGui.Button("Notiz löschen")) Start(note:"");
                    }
                }
            }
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
        ImGui.InputText("Teamname",ref teamDraft,41);
        if (job==null && ImGui.Button("Teamnamen speichern") && ValidName(teamDraft) && teamDraft.Trim()!="")
            Start(name:teamDraft.Trim());
        ImGui.Separator();
        ImGui.TextUnformatted("Lokale FCs • Freigabe für alle mit Code");
        foreach (var (id,entry) in state.Local)
        {
            ImGui.TextUnformatted($"{Label(id,entry)}   •   {entry.Boats.Length} Boote");
            ImGui.SameLine();
            if (state.Team.ContainsKey(id)) ImGui.TextUnformatted("Geteilt");
            else if (job==null && state.Team.Count<10 && ImGui.Button($"Freigeben##{id}")) Start(false,id);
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

    private static bool Header(string key,string label,Boat[] boats,long now)
    {
        int ready=boats.Count(b=>b.Return<=now);
        var color=ready==boats.Length ? new Vector4(.12549f,.74902f,.33333f,.6f)
            : ready>0 ? new Vector4(1f,.81569f,.27451f,.6f) : new Vector4(.85882f,.22745f,.20392f,.6f);
        string info=ready==boats.Length ? "Fertig" : ready>0 ? $"{ready}/{boats.Length} fertig"
            : Time(boats.Min(b=>b.Return),now);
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
        if (!Header("all",title,all,now)) return;
        foreach (var (id,g) in state.Team.OrderBy(x=>Label(x.Key,x.Value)))
        {
            if (!Header($"fc{id}",Label(id,g),g.Boats,now)) continue;
            int index=0;
            foreach (var b in g.Boats)
            {
                index++;
                var name=g.Labels?.GetValueOrDefault(b.Id) ?? state.Local.GetValueOrDefault(id)?.Labels?.GetValueOrDefault(b.Id) ?? $"Boot {index}";
                ImGui.TextUnformatted($"{name}   Lv. {b.Rank}");
                ImGui.SameLine();
                ImGui.PushStyleColor(ImGuiCol.Text,b.Return<=now ? new Vector4(.38f,.94f,.55f,1f) : new Vector4(1f,.72f,.55f,1f));
                ImGui.TextUnformatted(Time(b.Return,now));
                ImGui.PopStyleColor();
                if (g.Pickups?.GetValueOrDefault(b.Id) is { } report)
                {
                    if (!compact) ImGui.TextUnformatted("Abholmeldung: "+ReportText(report));
                    else if (ImGui.IsItemHovered())
                    {
                        ImGui.BeginTooltip();
                        ImGui.TextUnformatted("Abholmeldung: "+ReportText(report));
                        ImGui.EndTooltip();
                    }
                }
            }
        }
    }
}
