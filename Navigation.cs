using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private Page page;
    private DateTime? lastSync;
    private ulong focusCompany;
    private static readonly string[] Titles=["Übersicht","U-Boote","Lager","Abrechnung","Team","Verwaltung","Overlay","Benachrichtigungen","Einstellungen","Automatisierung","Flottenanalyse","Diagnose"];
    private static readonly string VersionLabel="v"+typeof(Plugin).Assembly.GetName().Version;
    private void Navigate(Page target)
    {
        if (target==Page.Admin && state?.Pending==true) target=Page.Team;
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
        ImGui.SetNextWindowSize(new Vector2(63*u,43*u),ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(48*u,28*u),new Vector2(float.MaxValue));
        if (ImGui.Begin("Submarine Tracker Sync    /sm###sts-main",ref open))
        {
            if (page==Page.Admin && state is not null && state.Rights?.Admin!=true) Navigate(Page.Team);
            if (ImGui.BeginChild("##nav",new Vector2(Math.Max(12.5f*u,Math.Max(ImGui.CalcTextSize(Titles[7]).X,ImGui.CalcTextSize(Titles[(int)Page.Automation]).X)+3.1f*u),0)))
            {
                foreach (var target in Enum.GetValues<Page>())
                {
                    if (target==Page.Admin && state?.Rights?.Admin!=true) continue;
                    if (target==Page.Overlay) { ImGui.Spacing(); ImGui.Separator(); ImGui.Spacing(); }
                    var selected=page==target;
                    var pos=ImGui.GetCursorScreenPos();
                    var size=new Vector2(ImGui.GetContentRegionAvail().X,2.1f*u);
                    if (ImGui.InvisibleButton("##nav"+target,size)) Navigate(target);
                    var draw=ImGui.GetWindowDrawList();
                    if (selected || ImGui.IsItemHovered())
                        draw.AddRectFilled(pos,pos+size,ImGui.GetColorU32(Accent with { W=selected?.16f:.075f }),5f);
                    if (selected) draw.AddRectFilled(pos,pos+new Vector2(3,size.Y),ImGui.GetColorU32(Accent),2f);
                    Glyph(target,pos+new Vector2(.55f*u,.45f*u),1.2f*u);
                    draw.AddText(pos+new Vector2(2.2f*u,.54f*u),ImGui.GetColorU32(selected?Accent:Vector4.One),Titles[(int)target]);
                }
                ImGui.Spacing();
                ImGui.Separator();
                Hint(VersionLabel);
            }
            ImGui.EndChild();
            ImGui.SameLine();
            if (ImGui.BeginChild("##mainRight",new Vector2(0,0)))
            {
                if (state!=null && config.Code!="" && job==null)
                {
                    if (ImGui.Button("Synchronisieren")) Start(manual:true);
                    ImGui.SameLine();
                }
                if (state!=null) DrawHealth();
                else Line(status==""?"Submarine Tracker Sync":status);
                ImGui.Separator();
                var current=page;
                if (ImGui.BeginChild("##page"+current,new Vector2(0,-ImGui.GetFrameHeightWithSpacing())))
                {
                    ImGui.PushTextWrapPos(0);
                    if (current!=Page.Home) Heading(Titles[(int)current]);
                    if (warning!="" && current!=Page.Storage) Tint(new(1,.74f,.35f,1),warning);
                    if (!active && current is not (Page.Overlay or Page.Alerts or Page.Automation or Page.Diagnostics)) Hint("SubmarineTracker ist inaktiv.");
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
