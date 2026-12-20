using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public partial class Config
{
    public Vector4 Accent=new(131/255f,187/255f,1,1);
    public bool ShowName=true,ShowTime=true,ShowProgress=true;
    public int LastPage;
    public Dictionary<string,long> Observed=new();
}

public sealed partial class Plugin
{
    private Vector4 Accent=>config.Accent with { W=1 };
    private static readonly Vector4 Muted=new(.72f,.78f,.86f,1);
    private static readonly Vector4 Surface=new(.105f,.149f,.205f,1);
    private static readonly Vector4 Edge=new(.21f,.25f,.31f,.8f);
    private static float Unit=>ImGui.GetFontSize();
    private static readonly ImGuiCol[] HoverColors=[ImGuiCol.HeaderHovered,ImGuiCol.ButtonHovered,ImGuiCol.FrameBgHovered,ImGuiCol.ResizeGrip];
    private static readonly ImGuiCol[] ActiveColors=[ImGuiCol.HeaderActive,ImGuiCol.ButtonActive,ImGuiCol.FrameBgActive,ImGuiCol.ResizeGripHovered];
    private int themedColors;
    private void PushTheme()
    {
        themedColors=0;
        void Set(ImGuiCol c,Vector4 color) { ImGui.PushStyleColor(c,color); themedColors++; }
        Set(ImGuiCol.Text,new(.92f,.94f,.98f,1));
        Set(ImGuiCol.TextDisabled,Muted);
        Set(ImGuiCol.WindowBg,new(.041f,.065f,.098f,.985f));
        Set(ImGuiCol.TitleBg,new(.076f,.093f,.127f,1));
        Set(ImGuiCol.TitleBgActive,new(.09f,.113f,.15f,1));
        Set(ImGuiCol.TitleBgCollapsed,Surface);
        Set(ImGuiCol.PopupBg,Surface);
        Set(ImGuiCol.Border,Edge);
        Set(ImGuiCol.Separator,Edge);
        Set(ImGuiCol.TableBorderLight,Edge);
        Set(ImGuiCol.TableBorderStrong,Edge);
        Set(ImGuiCol.TableHeaderBg,Surface);
        Set(ImGuiCol.TableRowBgAlt,new(.69f,.84f,1,.046f));
        Set(ImGuiCol.FrameBg,new(.13f,.16f,.21f,1));
        Set(ImGuiCol.Button,new(.13f,.205f,.28f,1));
        Set(ImGuiCol.Header,Surface);
        Set(ImGuiCol.CheckMark,Accent);
        Set(ImGuiCol.SliderGrab,Accent);
        Set(ImGuiCol.SliderGrabActive,Accent);
        foreach (var c in HoverColors)
            Set(c,Accent with { W=.23f });
        foreach (var c in ActiveColors)
            Set(c,Accent with { W=.38f });
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,9f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,5f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding,6f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(13,12));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding,new Vector2(8,5));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(9,7));
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding,new Vector2(6,5));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize,0f);
    }
    private void PopTheme()
    {
        ImGui.PopStyleVar(8);
        ImGui.PopStyleColor(themedColors);
    }
    private void AccentControl()
    {
        ImGui.Spacing();
        Heading("Akzentfarbe");
        ImGui.SetNextItemWidth(Math.Min(18*Unit,ImGui.GetContentRegionAvail().X));
        if (ImGui.ColorEdit4("##accent",ref config.Accent,ImGuiColorEditFlags.NoAlpha|ImGuiColorEditFlags.DisplayHex))
            pi.SavePluginConfig(config);
        if (ImGui.Button("Eisblau wiederherstellen"))
        {
            config.Accent=new Config().Accent;
            pi.SavePluginConfig(config);
        }
        Hint("Die Farbe gilt für Symbole, Auswahl und Fortschritt. Warnfarben bleiben erhalten.");
        ImGui.Spacing();
    }
    private static void Tint(Vector4 color,string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text,color);
        Line(text);
        ImGui.PopStyleColor();
    }
    private static void Hint(string text)=>Tint(Muted,text);
    private static void Heading(string text)
    {
        ImGui.SetWindowFontScale(1.16f);
        Line(text);
        ImGui.SetWindowFontScale(1);
    }
    private static void Tip(string text)
    {
        if (!ImGui.IsItemHovered()) return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(22*Unit);
        Line(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    // Icons use the current font size and accent, independent of the installed icon font.
    private void Glyph(Page icon,Vector2 origin,float size)
    {
        var d=ImGui.GetWindowDrawList();
        var c=ImGui.GetColorU32(Accent);
        var w=Math.Max(1f,size*.072f);
        Vector2 P(float x,float y)=>origin+new Vector2(x,y)*(size/20f);
        void L(float x,float y,float a,float b)=>d.AddLine(P(x,y),P(a,b),c,w);
        void O(float x,float y,float r)=>d.AddCircle(P(x,y),r*size/20,c,24,w);
        switch (icon)
        {
            case Page.Plugins:
                L(7,2,7,7); L(13,2,13,7); L(3,7,17,7); L(5,7,5,12); L(15,7,15,12);
                L(5,12,8,15); L(15,12,12,15); L(8,15,12,15); L(10,15,10,19); break;
            case Page.Diagnostics:
                L(1,11,5,11); L(5,11,9,3); L(9,3,12,17); L(12,17,15,11); L(15,11,19,11); break;
            case Page.Statistics:
                L(2,2,2,18); L(2,18,19,18); L(6,15,6,11); L(11,15,11,5); L(16,15,16,8); break;
            case Page.Home:
                L(1,10,10,2); L(10,2,19,10); L(4,8,4,18); L(4,18,16,18); L(16,18,16,8);
                L(9,18,9,13); L(9,13,12,13); L(12,13,12,18); break;
            case Page.Boats:
                d.AddRect(P(2,9),P(19,16),c,size*.18f,0,w);
                L(8,9,8,6); L(8,6,12,6); L(12,6,12,9); L(10,6,10,3); L(10,3,13,3);
                L(2,12,0,10); L(2,13,0,15); L(7,12.5f,8,12.5f); L(11,12.5f,12,12.5f); break;
            case Page.Storage:
                L(2,6,10,2); L(10,2,18,6); L(2,6,10,10); L(10,10,18,6); L(2,6,2,15);
                L(18,6,18,15); L(2,15,10,19); L(10,19,18,15); L(10,10,10,19); L(6,4,14,8); break;
            case Page.Pay:
                for (int i=0;i<2;i++)
                {
                    var x=1+i*9; var y=11-i*7;
                    d.AddRect(P(x,y),P(x+8,18),c,size*.12f,0,w);
                    for (int j=y+3;j<18;j+=3) L(x,j,x+8,j);
                }
                break;
            case Page.Team:
                O(7,6,3); O(15,7,2.4f); L(1,17,2,13); L(2,13,7,11); L(7,11,12,13); L(12,13,13,17);
                L(14,12,18,13); L(18,13,19,17); break;
            case Page.Admin:
                O(10,10,6); O(10,10,2.2f);
                for (int i=0;i<8;i++) { var v=new Vector2(MathF.Cos(i*MathF.PI/4),MathF.Sin(i*MathF.PI/4))*size; d.AddLine(P(10,10)+v*.29f,P(10,10)+v*.45f,c,w*1.6f); }
                break;
            case Page.Overlay:
                L(1,6,10,2); L(10,2,19,6);
                for(int y=6;y<15;y+=4) { L(1,y,10,y+4); L(10,y+4,19,y); } break;
            case Page.Alerts:
                L(3,15,17,15); L(3,15,5,11); L(17,15,15,11); L(5,11,5,7); L(15,11,15,7);
                L(5,7,7,4); L(7,4,13,4); L(13,4,15,7); L(10,4,10,2); L(8,18,12,18); break;
            case Page.Automation:
                O(10,10,9); L(8,6,14,10); L(14,10,8,14); L(8,14,8,6); break;
            case Page.Settings:
                for(int i=0;i<3;i++){var x=i==1?13:7;var y=4+6*i; L(1,y,x-2,y); O(x,y,2); L(x+2,y,19,y);} break;
        }
    }
}
