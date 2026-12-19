using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public partial class Config
{
    public List<string> TransferHistory=new();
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

    private void DrawBox(ulong fc,DepositRules rules,bool second)
    {
        int selected=second?rules.SecondBox:rules.FirstBox;
        string label=second?"Zweite Box für die teureren Varianten":"Erste Box";
        ImGui.SetNextItemWidth(160);
        if(!ImGui.BeginCombo($"{label}##box{fc}-{second}",selected==0?"Gemeinsam":$"Fach {selected}")) return;
        for(int page=second?0:1;page<=5;page++)
        {
            if(second && page==rules.FirstBox) continue;
            if(!ImGui.Selectable(page==0?"Gemeinsam":$"Fach {page}",page==selected)) continue;
            if(second) rules.SecondBox=page;
            else
            {
                if(rules.SecondBox==page) rules.SecondBox=rules.FirstBox;
                rules.FirstBox=page;
            }
            pi.SavePluginConfig(config);
        }
        ImGui.EndCombo();
    }

    private void DrawRows(ulong fc,DepositRules rules)
    {
        DrawBox(fc,rules,false);
        DrawBox(fc,rules,true);
        Hint("Stapel auffüllen, dann von links nach rechts. Weitere Zeilen erst bei Bedarf nutzen.");
        if(ImGui.Button($"Standardreihenfolge##resetRows{fc}"))
        {
            rules.RowOrder=DepositRules.DefaultOrder();
            rules.Boundaries=[2,4,7];
            rules.Overflow=0;
            pi.SavePluginConfig(config);
        }
        if(rules.RowOrder is not {Length:4} || !rules.ValidRows()) { Hint("Standardreihenfolge wiederherstellen."); return; }
        for(int i=0;i<3;i++)
        {
            int min=i==0?1:rules.Boundaries[i-1]+1;
            int max=i==2?9:rules.Boundaries[i+1]-1;
            if(ImGui.SliderInt($"Endzeile Bereich {i+1}##end{fc}-{i}",ref rules.Boundaries[i],min,max))
            {
                rules.Boundaries[i]=Math.Clamp(rules.Boundaries[i],min,max);
                pi.SavePluginConfig(config);
            }
        }
        if(ImGui.BeginCombo($"Überlauf##extra{fc}",rules.Overflow==0?"Aus":$"Fach {rules.Overflow}"))
        {
            for(int n=0;n<=5;n++)
                if((n==0 || n!=rules.FirstBox && n!=rules.SecondBox) && ImGui.Selectable(n==0?"Aus":$"Fach {n}",n==rules.Overflow))
                { rules.Overflow=n; pi.SavePluginConfig(config); }
            ImGui.EndCombo();
        }
        Hint("Überlauf nur für Auto bei vollem Bereich im zugänglichen Hauptfach.");
        if(ImGui.CollapsingHeader($"Boxenvorschau##grid{fc}")) DrawGrid(rules,null,0);

        for(int i=0;i<4;i++)
        {
            var range=rules.Range(rules.RowOrder[i]);
            string rows=$"{range.Start/5+1}–{range.End/5}";
            string kind=rules.RowOrder[i] switch {22503=>"Halsketten",22500=>"Ringe",22501=>"Armreife",22502=>"Ohrringe",_=>"Unbekannt"};
            if(i>0)
            {
                if(ImGui.Button($"Hoch##row{fc}-{i}"))
                {
                    var order=rules.RowOrder;
                    (order[i-1],order[i])=(order[i],order[i-1]);
                    pi.SavePluginConfig(config);
                }
                ImGui.SameLine();
            }
            ImGui.TextUnformatted($"Zeilen {rows}   •   {kind}");
        }
    }

    private void DrawChestRules(ulong fc)
    {
        if(!ImGui.CollapsingHeader($"Einlagerung einrichten##chest{fc}")) return;
        if(!config.ChestRules.TryGetValue(fc,out var rules)) config.ChestRules[fc]=rules=new();
        if(ImGui.Checkbox($"Nur neue Beute##new{fc}",ref rules.OnlyNew)) pi.SavePluginConfig(config);
        Hint(rules.OnlyNew?"Nur Mengenzuwachs seit Pultöffnung. Unsichere Mischstapel bleiben im Inventar.":"Auch ältere Beute wird eingelagert.");
        if(ImGui.Checkbox($"Nach Schmuckart in Reihen sortieren##rows{fc}",ref rules.UseRows))
            pi.SavePluginConfig(config);
        if(rules.UseRows)
        {
            DrawRows(fc,rules);
            Hint("Auto nutzt die Boxen oben. Feste Zuordnungen bleiben verbindlich. Vorhandene Gegenstände bleiben liegen.");
            if(!rules.ValidLayout()) Hint("Start gesperrt. Fachzuordnungen und Reihenfolge prüfen. Nur die gewählten Boxen sind zulässig.");
        }
        else Hint("Auto sucht zuerst passende Stapel und danach freie Plätze. Ein festes Fach ist verbindlich.");
        if(ImGui.Checkbox($"FC für Einlagerung und optionale Runde freigeben##enable{fc}",ref rules.Enabled))
            pi.SavePluginConfig(config);
        static string Choice(int tab)=>tab switch {-1=>"Behalten",0=>"Auto",>=1 and <=5=>$"Fach {tab}",_=>"Ungültig"};
        foreach(var id in Catalog.Prices.Keys.Order())
        {
            if(!chestNames.TryGetValue(id,out var name)) chestNames[id]=name=ItemName(id);
            int keep=rules.Keep.GetValueOrDefault(id);
            ImGui.SetNextItemWidth(130);
            if(ImGui.InputInt($"Behalten je Qualität • {name}##keep{fc}-{id}",ref keep))
            {
                if(keep<=0) rules.Keep.Remove(id);
                else rules.Keep[id]=Math.Min(9999,keep);
                pi.SavePluginConfig(config);
            }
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
        if(AutomationRunning || state==null || config.ChestRules.GetValueOrDefault(fc) is not { Enabled:true } rules) return;
        if(!rules.ValidLayout()) { travelNotice="Einlagerung einrichten • Boxen und feste Fächer prüfen."; return; }
        if(simulate) { Preview(fc,cid,true,true); return; }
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
            if(!RouteAllowed(next.Fc,next.Cid) || config.ChestRules.GetValueOrDefault(next.Fc) is not {Enabled:true} nextRules || !nextRules.ValidLayout())
            { DepositLog($"FC {next.Fc} • nicht mehr bereit oder freigegeben, übersprungen"); continue; }
            BeginTrip(next.Fc,next.Cid,true,true,continuation:true);
            return;
        }
    }
}
