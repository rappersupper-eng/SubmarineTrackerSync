using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private string menuFilter="";
    private AutomationSection section;
    private ulong selectedGuild;
    private bool readyOnly;

    private bool PrimaryButton(string label,float width=0)
    {
        var a=Accent;
        float brightness=.299f*a.X+.587f*a.Y+.114f*a.Z;
        var hoverTone=brightness>.57f?Vector4.One:new Vector4(0,0,0,1);
        var ink=brightness>.57f?new Vector4(.025f,.045f,.075f,1):Vector4.One;
        ImGui.PushStyleColor(ImGuiCol.Button,a);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,Vector4.Lerp(a,hoverTone,.14f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,Vector4.Lerp(a,hoverTone,.25f));
        ImGui.PushStyleColor(ImGuiCol.Text,ink);
        bool clicked=ImGui.Button(label,new Vector2(width,ImGui.GetFrameHeight()+.22f*Unit));
        ImGui.PopStyleColor(4);
        return clicked;
    }

    private void AutomationLink(AutomationSection target,ulong fc=0)
    {
        section=target;
        selectedGuild=fc;
        preview.Clear();
        Navigate(Page.Automation);
    }

    private void MenuEntries(bool popup)
    {
        bool admin=state?.Rights?.Admin==true && !state.Pending;
        bool found=false;
        var u=Unit;
        foreach(var group in MenuLayout.Groups)
        {
            bool heading=false;
            foreach(var target in group.Items)
            {
                if(!MenuLayout.Visible(target,admin,config.AutomationEnabled) || !MenuLayout.Matches(target,menuFilter)) continue;
                if(!heading)
                {
                    if(found) ImGui.Spacing();
                    Hint(group.Title);
                    heading=found=true;
                }
                var title=MenuLayout.Titles[(int)target];
                bool selected=target==page;
                bool click;
                if(popup) click=ImGui.Selectable(title,selected);
                else
                {
                    var pos=ImGui.GetCursorScreenPos();
                    var size=new Vector2(ImGui.GetContentRegionAvail().X,1.9f*u);
                    click=ImGui.InvisibleButton("##nav"+target,size);
                    var draw=ImGui.GetWindowDrawList();
                    if(selected || ImGui.IsItemHovered())
                        draw.AddRectFilled(pos,pos+size,ImGui.GetColorU32(selected?Surface:Accent with { W=.11f }),.35f*u);
                    if(selected) draw.AddRectFilled(pos+new Vector2(0,.35f*u),pos+new Vector2(.17f*u,size.Y-.35f*u),ImGui.GetColorU32(Accent),2f);
                    Glyph(target,pos+new Vector2(.56f*u,.41f*u),1.08f*u);
                    draw.AddText(pos+new Vector2(2.18f*u,.45f*u),ImGui.GetColorU32(selected?Vector4.One:new Vector4(.81f,.86f,.93f,1)),title);
                }
                if(click)
                {
                    Navigate(target);
                    menuFilter="";
                }
            }
        }
        if(!found) Hint("Keine Seite gefunden");
    }

    private void DrawMenu(bool compact,float rail)
    {
        if(compact)
        {
            menuFilter="";
            ImGui.SetNextItemWidth(Math.Min(19*Unit,ImGui.GetContentRegionAvail().X));
            if(ImGui.BeginCombo("##sections","Menü   /   "+MenuLayout.Titles[(int)page]))
            {
                MenuEntries(true);
                ImGui.EndCombo();
            }
            ImGui.SameLine();
            if(ImGui.Button(overlay?"Overlay schließen":"Overlay öffnen")) overlay=!overlay;
            ImGui.Separator();
            return;
        }
        if(ImGui.BeginChild("##nav",new Vector2(rail,0)))
        {
            if(ImGui.Button(overlay?"Overlay schließen":"Overlay öffnen",new Vector2(ImGui.GetContentRegionAvail().X,2.1f*Unit))) overlay=!overlay;
            Tip("Öffnet oder schließt nur die Anzeige. Kurzbefehl /sus");
            ImGui.SetNextItemWidth(Math.Max(4*Unit,ImGui.GetContentRegionAvail().X-ImGui.CalcTextSize("Suche").X-Unit));
            ImGui.InputText("Suche##menu",ref menuFilter,48);
            Tip("Nach Seiten oder Funktionen suchen, z. B. Truhe, Reparatur oder /sauto ohne Schrägstrich.");
            if(menuFilter!="" && ImGui.Button("Suche leeren")) menuFilter="";
            ImGui.Separator();
            MenuEntries(false);
            ImGui.Separator();
            Hint(VersionLabel);
        }
        ImGui.EndChild();
        ImGui.SameLine();
    }

    private void AutomationSections()
    {
        if(AutomationRunning) return;
        float gap=ImGui.GetStyle().ItemSpacing.X;
        float w=ImGui.GetContentRegionAvail().X;
        int columns=w>=4*(ImGui.CalcTextSize("Einrichtung").X+Unit*1.6f)+3*gap?4:2;
        for(int i=0;i<MenuLayout.Sections.Length;i++)
        {
            if(i%columns!=0) ImGui.SameLine();
            float width=(w-(columns-1)*gap)/columns;
            bool selected=i==(int)section;
            string label=MenuLayout.Sections[i]+"##automationTab"+i;
            var size=new Vector2(width,ImGui.GetFrameHeight()+.22f*Unit);
            if(selected) PrimaryButton(label,width);
            else if(ImGui.Button(label,size)) section=(AutomationSection)i;
        }
        ImGui.Spacing();
    }
}
