using Dalamud.Bindings.ImGui;
using System.Numerics;
namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private readonly Dictionary<ulong,long> companyValues=new();
    private int sortBy=3;
    private bool reverse;
    private void Tile(Page target,string title,string value,float width)
    {
        var u=Unit;
        var pos=ImGui.GetCursorScreenPos();
        var size=new Vector2(width,4.2f*u);
        if (ImGui.InvisibleButton("##"+title,size)) Navigate(target);
        var d=ImGui.GetWindowDrawList();
        d.AddRectFilled(pos,pos+size,ImGui.GetColorU32(ImGui.IsItemHovered()?Accent with { W=.15f }:Surface),7);
        d.AddRect(pos,pos+size,ImGui.GetColorU32(Edge),7);
        var icon=target==Page.Home?Page.Boats:target;
        var inset=ImGui.CalcTextSize(title).X+3.5f*u<width?2.75f*u:.6f*u;
        if (inset>u) Glyph(icon,pos+new Vector2(.55f*u,1.3f*u),1.55f*u);
        d.PushClipRect(pos,pos+size,true);
        d.AddText(pos+new Vector2(inset,.66f*u),ImGui.GetColorU32(Muted),title);
        var valueColor=title=="Abholbereit" && value!="0"?config.ReadyColor:Vector4.One;
        d.AddText(pos+new Vector2(inset,2.22f*u),ImGui.GetColorU32(valueColor),value);
        d.PopClipRect();
        Tip(title+" • "+value);
    }
    private void Dashboard()
    {
        if (state==null) { ConnectHint(); return; }
        if (state.Pending) { TeamPage(); return; }
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var groups=state.Team;
        Boat? next=null;
        int boats=0,ready=0;
        foreach (var group in groups.Values)
        {
            boats+=group.Boats.Length;
            ready+=Voyages.Ready(group,now);
            if (Voyages.Next(group,now) is Boat candidate && (next==null || candidate.Return<next.Return))
                next=candidate;
        }
        ImGui.SetWindowFontScale(1.42f);
        Line(string.IsNullOrEmpty(state.Title)?"Übersicht":state.Title);
        ImGui.SetWindowFontScale(1);
        Hint($"{config.Alias}    •    {groups.Count}/10 FCs");
        ImGui.Spacing();
        if(PrimaryButton("Overlay öffnen")) overlay=true;
        Tip("Zeigt die Gilden und Rückkehrzeiten.");
        if(config.AutomationEnabled)
        {
            ImGui.SameLine();
            if(ImGui.Button("Aufträge einrichten")) AutomationLink(config.AutomationChecksEnabled?AutomationSection.Guilds:AutomationSection.Setup);
        }
        if(ImGui.GetContentRegionAvail().X>35*Unit)
        {
            ImGui.SameLine();
            if(ImGui.Button("Flottenanalyse")) Navigate(Page.Statistics);
        }
        ImGui.Spacing();
        var gap=ImGui.GetStyle().ItemSpacing.X;
        var width=(ImGui.GetContentRegionAvail().X-gap*2)/3;
        Tile(Page.Boats,"U-Boote",boats.ToString(),width);
        ImGui.SameLine();
        Tile(Page.Boats,"Abholbereit",ready.ToString(),width);
        ImGui.SameLine();
        Tile(Page.Boats,"Nächste Rückkehr",next==null?"–":Time(next.Return,now),width);
        ImGui.Spacing();
        Heading("Flottenstatus");
        var total=Voyages.Summary(groups,stockOnline?state.Inventory:null,config.ChestRules,now,Price,companyValues);
        if (groups.Count==0) Hint("Keine FC zugewiesen.");
        else SummaryTable(groups,now);
        ImGui.Spacing();
        var half=(ImGui.GetContentRegionAvail().X-gap)/2;
        var caption=total.Known>0 && total.Known<groups.Count?$"Lagerwert • Teilsumme ({total.Known}/{groups.Count} FCs)":"Lagerwert";
        Tile(Page.Storage,caption,total.Known>0?$"{total.Amount:N0} Gil":"Unvollständig",half);
        ImGui.SameLine();
        Tile(Page.Pay,"Offene Auszahlungen",stockOnline && state.Ledger!=null?$"{state.Ledger.Due:N0} Gil":"–",half);
        StockWarnings();
        if (state.Rights?.Secured==false) Hint("Für Lager und Abrechnung muss die Leitung die FC-Rechte aktivieren.");
    }
    private void SortLabel(int id,string title)
    {
        ImGui.TableNextColumn();
        if (ImGui.Selectable(title+(sortBy==id?(reverse?"  ↑":"  ↓"):"")))
        {
            reverse=sortBy==id && !reverse;
            sortBy=id;
        }
    }
    private void SummaryTable(Dictionary<ulong,Group> groups,long now)
    {
        var wide=ImGui.GetContentRegionAvail().X>=46*Unit;
        var progress=ImGui.GetContentRegionAvail().X>=37*Unit;
        if (!ImGui.BeginTable("summary",wide?6:progress?5:4,ImGuiTableFlags.RowBg|ImGuiTableFlags.BordersInnerH)) return;
        ImGui.TableSetupColumn("FC",ImGuiTableColumnFlags.WidthStretch,1.2f);
        ImGui.TableSetupColumn("Bereit",ImGuiTableColumnFlags.WidthFixed,4.4f*Unit);
        if (wide) ImGui.TableSetupColumn("Status",ImGuiTableColumnFlags.WidthFixed,6.6f*Unit);
        if (progress) ImGui.TableSetupColumn("Fortschritt",ImGuiTableColumnFlags.WidthStretch,1);
        ImGui.TableSetupColumn("Rückkehr",ImGuiTableColumnFlags.WidthFixed,6.4f*Unit);
        ImGui.TableSetupColumn("Lagerwert",ImGuiTableColumnFlags.WidthFixed,10*Unit);
        ImGui.TableNextRow();
        SortLabel(0,"FC"); SortLabel(1,"Bereit");
        if (wide) SortLabel(2,"Status");
        if (progress) { ImGui.TableNextColumn(); Hint("Fortschritt"); }
        SortLabel(3,"Rückkehr");
        ImGui.TableNextColumn(); Hint("Lagerwert");
        var rows=groups.Select(kv=>(Id:kv.Key,G:kv.Value,Name:Label(kv.Key,kv.Value),Ready:Voyages.Ready(kv.Value,now),Next:Voyages.Next(kv.Value,now)));
        var sorted=sortBy switch
        {
            0=>rows.OrderBy(r=>r.Name),
            1=>rows.OrderBy(r=>r.Ready),
            2=>rows.OrderBy(r=>r.Ready>0?0:r.Next!=null?1:2),
            _=>rows.OrderBy(r=>r.Next?.Return??uint.MaxValue)
        };
        foreach (var r in reverse?sorted.Reverse():sorted.AsEnumerable())
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (ImGui.Selectable($"{r.Name}##{r.Id}",false,ImGuiSelectableFlags.SpanAllColumns))
            {
                Navigate(Page.Boats);
                focusCompany=r.Id;
            }
            ImGui.TableNextColumn(); Line($"{r.Ready}/{r.G.Boats.Length}");
            if (wide)
            {
                ImGui.TableNextColumn();
                Tint(r.Ready>0?config.ReadyColor:r.Next!=null?Accent:Muted,r.Ready>0?"Bereit":r.Next!=null?"Unterwegs":"Im Hafen");
            }
            if (progress)
            {
                ImGui.TableNextColumn();
                if (r.Next!=null) ProgressBar(r.Id,r.Next,now); else Hint("–");
            }
            ImGui.TableNextColumn(); Line(r.Next==null?"–":Time(r.Next.Return,now));
            ImGui.TableNextColumn(); Line(companyValues.TryGetValue(r.Id,out var value)?$"{value:N0} Gil":"–");
        }
        ImGui.EndTable();
    }

    private void ProgressBar(ulong fc,Boat boat,long now)
    {
        var value=Voyages.Progress(config.Observed,fc,boat,now);
        if (value==null) { Hint("–"); return; }
        var pos=ImGui.GetCursorScreenPos();
        var width=Math.Max(Unit,ImGui.GetContentRegionAvail().X);
        var d=ImGui.GetWindowDrawList();
        var left=pos+new Vector2(0,Unit*.52f);
        var right=left+new Vector2(width,0);
        var point=Vector2.Lerp(left,right,value.Value);
        d.AddLine(left,right,ImGui.GetColorU32(Edge),Unit*.24f);
        d.AddLine(left,point,ImGui.GetColorU32(Accent),Unit*.24f);
        var center=left+new Vector2(Unit*.5f+(width-Unit)*value.Value,0);
        d.AddCircleFilled(center,Unit*.48f,ImGui.GetColorU32(Surface));
        Glyph(Page.Boats,center-new Vector2(Unit*.5f),Unit);
        ImGui.Dummy(new Vector2(width,Unit));
        Tip($"{value:P0} der beobachteten Zeit seit der ersten Erfassung dieser Fahrt. Der Abfahrtszeitpunkt ist unbekannt.");
    }
}
