using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public partial class Config
{
    public List<string> TransferHistory=new();
    public Dictionary<ulong,DepositRules> ChestRules=new();
}

public sealed partial class Plugin
{
    private bool withDeposit;
    private readonly Queue<string> chestLog=new();
    private readonly Dictionary<uint,string> chestNames=new();

    private void DepositLog(string message)
    {
        if(chestLog.Count>=50) chestLog.Dequeue();
        chestLog.Enqueue($"{DateTime.Now:T} • {message}");
    }

    private readonly Dictionary<ulong,DepositRules> liveLayouts=new();
    private readonly Dictionary<ulong,(int Revision,DepositRules Rules)> layoutDrafts=new();

    private DepositRules? LiveRules(ulong fc)
    {
        if(!stockOnline || state?.Inventory==null || !config.ChestRules.TryGetValue(fc,out var local)) return null;
        var stock=state.Inventory.GetValueOrDefault(fc);
        if(stock?.TeamLayout is not {} layout) return local;
        if(!liveLayouts.TryGetValue(fc,out var live) || live.LayoutVersion!=stock.LayoutVersion ||
            live.Capacity!=stock.PageCount || live.Personal!=local)
        {
            live=layout.Create(stock.PageCount);
            live.LayoutVersion=stock.LayoutVersion;
            if(stock.TeamPages is not {Length:>0} || !live.BillingPages().SequenceEqual(stock.TeamPages))
                return null;
            liveLayouts[fc]=live;
        }
        live.ApplyPersonal(local);
        return live;
    }

    private void DrawBox(ulong fc,DepositRules rules,bool second)
    {
        int selected=second?rules.SecondBox:rules.FirstBox;
        string label=second?"Zweite Box für die teureren Varianten":"Erste Box";
        ImGui.SetNextItemWidth(160);
        if(!ImGui.BeginCombo($"{label}##box{fc}-{second}",selected==0?"Gemeinsam":$"Fach {selected}")) return;
        for(int page=second?0:1;page<=5;page++)
        {
            if(page>rules.Capacity) { ImGui.TextDisabled($"Fach {page} • gesperrt"); continue; }
            if(second && page==rules.FirstBox) continue;
            if(!ImGui.Selectable(page==0?"Gemeinsam":$"Fach {page}",page==selected)) continue;
            if(second) rules.SecondBox=page;
            else
            {
                if(rules.SecondBox==page) rules.SecondBox=rules.FirstBox;
                rules.FirstBox=page;
            }

        }
        ImGui.EndCombo();
    }

    private void DrawRows(ulong fc,DepositRules rules)
    {
        DrawBox(fc,rules,false);
        DrawBox(fc,rules,true);
        if(rules.SecondBox==0) Hint("Silber oben, Gold unten. Die zusätzliche Zeile erhält Silber.");
        Hint("Passende Stapel auffüllen, dann freie Plätze von links nach rechts.");
        if(ImGui.Button($"Standardreihenfolge##resetRows{fc}"))
        {
            rules.RowOrder=DepositRules.DefaultOrder();
            rules.Boundaries=[2,4,7];
            rules.LastRow=10;
            rules.Overflow=0;

        }
        if(ImGui.Button($"Letzte Zeile freihalten##freeRow{fc}"))
        {
            rules.Boundaries=[2,4,7];
            rules.LastRow=9;

        }
        if(rules.RowOrder is not {Length:4} || !rules.ValidRows()) { Hint("Standardreihenfolge wiederherstellen."); return; }
        for(int i=0;i<3;i++)
        {
            int min=i==0?1:rules.Boundaries[i-1]+1;
            int max=i==2?rules.LastRow-1:rules.Boundaries[i+1]-1;
            if(ImGui.SliderInt($"Endzeile Bereich {i+1}##end{fc}-{i}",ref rules.Boundaries[i],min,max))
            {
                rules.Boundaries[i]=Math.Clamp(rules.Boundaries[i],min,max);

            }
        }
        int last=rules.LastRow;
        if(ImGui.SliderInt($"Endzeile Bereich 4##end{fc}-3",ref last,4,10))
        {
            rules.SetLastRow(last);

        }
        if(rules.LastRow<10)
            Hint($"Reserviert ab Zeile {rules.LastRow+1} • {(10-rules.LastRow)*5} Plätze je Fach bleiben unangetastet.");
        if(ImGui.BeginCombo($"Überlauf##extra{fc}",rules.Overflow==0?"Aus":$"Fach {rules.Overflow}"))
        {
            for(int n=0;n<=5;n++)
                if(n>rules.Capacity) ImGui.TextDisabled($"Fach {n} • gesperrt");
                else if((n==0 || n!=rules.FirstBox && n!=rules.SecondBox) && ImGui.Selectable(n==0?"Aus":$"Fach {n}",n==rules.Overflow))
                { rules.Overflow=n;  }
            ImGui.EndCombo();
        }
        Hint("Überlauf nur für Auto bei vollem Bereich im zugänglichen Hauptfach.");
        if(ImGui.CollapsingHeader($"Boxenvorschau##grid{fc}")) DrawGrid(rules,null,0);

        for(int i=0;i<4;i++)
        {
            int from=rules.RowStart(i)+1,to=rules.RowEnd(i);
            string rows=from==to?$"{from}":$"{from}–{to}";
            string kind=rules.RowOrder[i] switch {22503=>"Halsketten",22500=>"Ringe",22501=>"Armreife",22502=>"Ohrringe",_=>"Unbekannt"};
            if(i>0)
            {
                if(ImGui.Button($"Hoch##row{fc}-{i}"))
                {
                    var order=rules.RowOrder;
                    (order[i-1],order[i])=(order[i],order[i-1]);

                }
                ImGui.SameLine();
            }
            ImGui.TextUnformatted($"{kind}   •   {(from==to?"Zeile":"Zeilen")} {rows}");
            if(rules.SecondBox==0)
            {
                int silverEnd=rules.GoldStart(i);
                string silver=from==silverEnd?$"{from}":$"{from}–{silverEnd}";
                string gold=silverEnd==to?"kein Platz":silverEnd+1==to?$"{to}":$"{silverEnd+1}–{to}";
                Hint($"Silber {silver}   •   Gold {gold}");
                if(silverEnd==to) Hint("Für Gold mindestens zwei Zeilen einplanen.");
            }
        }
    }

    private void DrawChestRules(ulong fc)
    {
        if(!ImGui.CollapsingHeader($"Einlagerung einrichten##chest{fc}")) return;
        if(!config.ChestRules.TryGetValue(fc,out var rules)) config.ChestRules[fc]=rules=new();
        if(ImGui.Checkbox($"Nur neue Beute##new{fc}",ref rules.OnlyNew)) pi.SavePluginConfig(config);
        Hint(rules.OnlyNew?"Nur Mengenzuwachs seit Pultöffnung. Unsichere Mischstapel bleiben im Inventar.":"Auch ältere Beute wird eingelagert.");
        var stock=state?.Inventory?.GetValueOrDefault(fc)??new Stock();
        var pages=stock.Scope(rules);
        Hint((stock.TeamLayout==null?"Lokal":"Teamregel")+" • Abrechnungsfächer • "+
            (pages==null?"alle":pages.Length==0?"Zuordnung prüfen":string.Join(", ",pages)));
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
            if(stock.TeamLayout!=null)
            {
                bool exclude=rules.Tabs.GetValueOrDefault(id)==-1;
                if(ImGui.Checkbox($"Immer behalten • {name}##local{fc}-{id}",ref exclude))
                {
                    if(exclude) rules.Tabs[id]=-1; else rules.Tabs.Remove(id);
                    pi.SavePluginConfig(config);
                }
            }
        }
    }

    private void DrawTeamLayout(ulong fc,Stock stock)
    {
        if(!stockOnline || state?.Inventory==null || state.Rights?.Admin!=true || !state.Team.ContainsKey(fc))
        {
            Hint("Teamregeln bearbeiten nur Leitung und berechtigte Offiziere.");
            return;
        }
        var rules=config.ChestRules.GetValueOrDefault(fc)??new DepositRules();
        if(!layoutDrafts.TryGetValue(fc,out var draft))
        {
            if(stock.TeamLayout==null)
                Hint("Noch keine Teamregel. Prüfe vor der ersten Übernahme die lokalen Fächer dieser FC.");
            if(ImGui.Button(stock.TeamLayout==null?"Lokale Fachregeln prüfen":"Teamregel bearbeiten"))
                layoutDrafts[fc]=(stock.Revision,(stock.TeamLayout??TeamLayout.From(rules)).Create(stock.PageCount));
            return;
        }
        if(ImGui.Button("Entwurf verwerfen")) { layoutDrafts.Remove(fc); return; }
        if(stock.Revision!=draft.Revision)
        {
            Hint("Lager oder Teamregel geändert. Entwurf verwerfen und erneut prüfen.");
            return;
        }
        Hint("Entwurf für diese FC • Freigabe, Nur neue Beute und persönliche Reserven bleiben lokal.");
        EditLayout(fc,draft.Rules);
        if(!draft.Rules.ValidLayout() || draft.Rules.BillingPages().Length==0 || !draft.Rules.ValidRows()) return;
        if(job==null && !AutomationRunning && ImGui.Button("Für diese Gilde veröffentlichen"))
        {
            Start(stock:new("layout",fc,draft.Revision,TeamLayout.From(draft.Rules)));
            layoutDrafts.Remove(fc);
        }
    }

    private void EditLayout(ulong fc,DepositRules rules)
    {
        ImGui.Checkbox($"Nach Schmuckart in Reihen sortieren##rows{fc}",ref rules.UseRows);
        if(rules.UseRows)
        {
            DrawRows(fc,rules);
            Hint("Auto nutzt die Boxen oben. Feste Zuordnungen bleiben verbindlich. Vorhandene Gegenstände bleiben liegen.");
            if(!rules.ValidLayout()) Hint("Start gesperrt. Fachzuordnungen und Reihenfolge prüfen. Nur die gewählten Boxen sind zulässig.");
        }
        else Hint("Freie Platzwahl ohne Zeilenreservierung. Ein festes Fach ist verbindlich.");
        Hint($"Freigeschaltete Fächer • {rules.Capacity} • Änderung unter Lager");
        if(!rules.ValidLayout()) Hint("Einlagerung gesperrt • feste Fächer, Boxen und Überlauf prüfen.");
        var scope=rules.BillingPages();
        Hint(scope.Length==0?"Keine gültigen Abrechnungsfächer":"Abrechnungsfächer • "+string.Join(", ",scope));
        static string Choice(int tab)=>tab switch {-1=>"Behalten",0=>"Auto",>=1 and <=5=>$"Fach {tab}",_=>"Ungültig"};
        foreach(var id in Catalog.Prices.Keys.Order())
        {
            if(!chestNames.TryGetValue(id,out var name)) chestNames[id]=name=ItemName(id);
            int current=rules.Tabs.GetValueOrDefault(id);
            ImGui.SetNextItemWidth(130);
            if(!ImGui.BeginCombo($"{name}##chest{fc}-{id}",Choice(current))) continue;
            for(int t=-1;t<=5;t++)
                if(t>rules.Capacity) ImGui.TextDisabled($"Fach {t} • gesperrt");
                else if(ImGui.Selectable(Choice(t),t==current))
                {
                    rules.Tabs[id]=t;

                }
            ImGui.EndCombo();
        }
    }

    private void StorageComplete(WorkshopTrip route,int count)
    {
        string result=$"{route.Target.Name} • {count} Stück eingelagert";
        DepositLog(result);
        EndPanel("");
        travelNotice=result;
    }
}
