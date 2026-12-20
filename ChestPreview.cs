using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private void RememberTransfer(WorkshopTrip route,DepositMove move)
    {
        if(config.TransferHistory.Count>=200) config.TransferHistory.RemoveRange(0,config.TransferHistory.Count-199);
        string fc=state?.Team.GetValueOrDefault(route.Fc) is {} group?Label(route.Fc,group):route.Fc.ToString();
        config.TransferHistory.Add($"{DateTimeOffset.Now:dd.MM.yyyy HH:mm:ss zzz} • {fc} ({route.Fc}) • {route.Target.Name}@{route.Target.World} • {move.Quantity} × {ItemName(move.Source.Id)}{(move.Source.Hq?" HQ":"")} • Fach {move.Page} / Z{move.Slot/5+1} S{move.Slot%5+1}");
    }

    private void DrawGrid(DepositRules rules,Cell[]? slots,int page)
    {
        if(slots==null) Hint("Aufteilung je Box • keine Live-Bestände");
        else Line($"Fach {page} • zuletzt gelesener Bestand");
        bool layout=rules.UseRows && rules.ValidRows();
        int area=0;
        for(int row=0;row<10;row++)
        {
            if(layout && area<3 && row>=rules.Boundaries[area]) area++;
            bool reserved=layout && rules.Reserved(row);
            var color=reserved || !layout ? new Vector4(.65f,.68f,.72f,1) : area switch {0=>new Vector4(.4f,.85f,1,1),1=>new Vector4(.65f,1,.65f,1),2=>new Vector4(1,.83f,.4f,1),_=>new Vector4(.95f,.65f,1,1)};
            bool shared=layout && !reserved && rules.SecondBox==0;
            bool gold=shared && row>=rules.GoldStart(area);
            if(shared) color=gold?new Vector4(1,.82f,.35f,1):new Vector4(.8f,.86f,.95f,1);
            ImGui.TextUnformatted($"{row+1,2}");
            for(int col=0;col<5;col++)
            {
                ImGui.SameLine();
                var cell=slots?[row*5+col]??default;
                Tint(color,slots==null?(reserved?"[ × ]":"[   ]"):cell.Count==0?"[ – ]":$"[{cell.Count,3}]");
                if(cell.Count>0 && ImGui.IsItemHovered())
                    ImGui.SetTooltip(ItemName(cell.Id)+(cell.Hq?" HQ":""));
            }
            if(layout && rules.RowOrder is {Length:4})
            {
                ImGui.SameLine();
                string kind=rules.RowOrder[area] switch {22503=>"Halsketten",22500=>"Ringe",22501=>"Armreife",22502=>"Ohrringe",_=>"?"};
                Tint(color,reserved?"Reserviert":shared?$"{kind} · {(gold?"Gold":"Silber")}":kind);
            }
        }
    }
}
