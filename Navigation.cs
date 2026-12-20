using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private Page page;
    private DateTime? lastSync;
    private ulong focusCompany;
    private static readonly string VersionLabel="v"+typeof(Plugin).Assembly.GetName().Version;
    private void Navigate(Page target)
    {
        if (target==Page.Admin && state?.Pending==true) target=Page.Team;
        target=MenuLayout.Allowed(target,config.AutomationEnabled);
        firstSetup=false;
        if (target!=Page.Plugins) teamSetup.Cancel();
        menuFilter="";
        if (page!=target || !open)
        {
            pendingAction=null;
            ResetPay();
            focusCompany=0;
        }
        open=true;
        page=target;
        payRefresh=page is Page.Pay or Page.Home or Page.Statistics;
        if (config.LastPage!=(int)page && !connecting)
        {
            config.LastPage=(int)page;
            pi.SavePluginConfig(config);
        }
    }

    private void ConnectHint()
    {
        Hint(active?"Bitte mit einem Team verbinden.":"Bitte zuerst SubmarineTracker aktivieren.");
        if (ImGui.Button("Verbindung einrichten")) Navigate(Page.Settings);
    }

    private void DrawMainWindow()
    {
        var u=Unit;
        ImGui.SetNextWindowSize(new Vector2(67*u,45*u),ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(48*u,28*u),new Vector2(float.MaxValue));
        if (ImGui.Begin("Submarine Tracker Sync    /sm###sts-main",ref open))
        {
            if (page==Page.Admin && (state?.Rights?.Admin!=true || state.Pending)) Navigate(Page.Team);
            float rail=Math.Max(13*u,ImGui.CalcTextSize(MenuLayout.Titles[(int)Page.Alerts]).X+3.75f*u);
            var usable=ImGui.GetContentRegionAvail();
            DrawMenu(MenuLayout.Compact(usable.X/u,usable.Y/u,rail/u),rail);
            if (ImGui.BeginChild("##mainRight",new Vector2(0,0)))
            {
                if (state!=null && config.Code!="" && job==null)
                {
                    if (ImGui.Button("Synchronisieren")) Start(manual:true);
                    if(ImGui.GetContentRegionAvail().X>32*u) ImGui.SameLine();
                }
                if (state!=null) DrawHealth();
                else Line(status==""?"Submarine Tracker Sync":status);
                ImGui.Separator();
                var current=page;
                if(current==Page.Automation && !connecting && !leaving)
                {
                    DrawSafety();
                    AutomationSections();
                }
                var contentId=current==Page.Automation?"##automation"+(AutomationRunning?"active":section.ToString()):"##page"+current;
                if (ImGui.BeginChild(contentId,new Vector2(0,-ImGui.GetFrameHeightWithSpacing())))
                {
                    ImGui.PushTextWrapPos(0);
                    if (current is not (Page.Home or Page.Automation)) Heading(MenuLayout.Titles[(int)current]);
                    if (warning!="" && current!=Page.Storage) Tint(new(1,.74f,.35f,1),warning);
                    if (!active && current is not (Page.Overlay or Page.Alerts or Page.Automation or Page.Diagnostics or Page.Plugins))
                    {
                        Hint("Submarine Tracker wird benötigt und ist derzeit nicht geladen.");
                        if (ImGui.Button("Plugin-Verwaltung öffnen")) Navigate(Page.Plugins);
                    }
                    else if (connecting || leaving) Line("Verbindung wird aktualisiert …");
                    else switch (current)
                    {
                        case Page.Home: Dashboard(); break;
                        case Page.Boats: FleetView(false); break;
                        case Page.Storage: DrawStorage(); break;
                        case Page.Pay: PayBody(); break;
                        case Page.Team: TeamPage(); break;
                        case Page.Admin: AdminBody(); break;
                        case Page.Overlay: OverlaySettings(); break;
                        case Page.Alerts: Notifications(); break;
                        case Page.Settings: SettingsPage(); break;
                        case Page.Automation: AutomationBody(); break;
                        case Page.Statistics: ShowStats(); break;
                        case Page.Plugins: PluginManagement(); break;
                        case Page.Diagnostics: DrawDiagnostics(); break;
                    }
                    ImGui.PopTextWrapPos();
                }
                ImGui.EndChild();
                ImGui.Separator();
                Hint(job!=null?"Abgleich läuft …":lastSync.HasValue?$"Letzter Abgleich   {lastSync.Value:T}":"Noch kein erfolgreicher Abgleich");
            }
            ImGui.EndChild();
        }
        ImGui.End();
        if (!open) { ResetPay(); pendingAction=null; }
    }
}
