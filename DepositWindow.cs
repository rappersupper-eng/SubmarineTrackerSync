using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public partial class Config
{
    public Dictionary<ulong,DepositRules> ChestRules=new();
}

public sealed partial class Plugin
{
    private bool allReady,withDeposit;
    private readonly DepositQueue chestQueue=new();
    private readonly Queue<string> chestLog=new();
    private readonly Dictionary<uint,string> chestNames=new();

    private void DepositLog(string message)
    {
        if(chestLog.Count>=50) chestLog.Dequeue();
        chestLog.Enqueue($"{DateTime.Now:T} • {message}");
    }

    private void DrawChestRules(ulong fc)
    {
        if(!ImGui.CollapsingHeader($"Einlagerung einrichten##chest{fc}")) return;
        if(!config.ChestRules.TryGetValue(fc,out var rules)) config.ChestRules[fc]=rules=new();
        Hint("Der gesamte Bestand dieser Verkaufsgegenstände wird eingelagert, auch ältere Beute.");
        Hint("Auto sucht zuerst passende Stapel und danach freie Plätze. Ein festes Fach ist verbindlich.");
        if(ImGui.Checkbox($"FC für Einlagerung und optionale Runde freigeben##enable{fc}",ref rules.Enabled))
            pi.SavePluginConfig(config);
        static string Choice(int tab)=>tab switch {-1=>"Behalten",0=>"Auto",>=1 and <=5=>$"Fach {tab}",_=>"Ungültig"};
        foreach(var id in Catalog.Prices.Keys.Order())
        {
            if(!chestNames.TryGetValue(id,out var name)) chestNames[id]=name=ItemName(id);
            int current=rules.Tabs.GetValueOrDefault(id);
            ImGui.SetNextItemWidth(130);
            if(!ImGui.BeginCombo($"{name}##chest{fc}-{id}",Choice(current))) continue;
            for(int t=-1;t<=5;t++)
                if(ImGui.Selectable(Choice(t),t==current))
                {
                    rules.Tabs[id]=t;
                    pi.SavePluginConfig(config);
                }
            ImGui.EndCombo();
        }
    }

    private void StartStorageRoute(ulong fc,ulong cid)
    {
        if(AutomationRunning || state==null || config.ChestRules.GetValueOrDefault(fc)?.Enabled!=true) return;
        chestQueue.Start(fc,allReady,state.Team,config.AutomationCharacters,config.ChestRules,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        allReady=false;
        BeginTrip(fc,cid,true,true);
    }

    private void StorageComplete(WorkshopTrip route,int count)
    {
        string result=$"{route.Target.Name} • {count} Stück eingelagert";
        DepositLog(result);
        EndPanel("");
        travelNotice=result;
        while(chestQueue.Take(out var next))
        {
            if(!RouteAllowed(next.Fc,next.Cid) || config.ChestRules.GetValueOrDefault(next.Fc)?.Enabled!=true)
            { DepositLog($"FC {next.Fc} • nicht mehr bereit oder freigegeben, übersprungen"); continue; }
            BeginTrip(next.Fc,next.Cid,true,true);
            return;
        }
    }
}
