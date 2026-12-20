using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public partial class Config
{
    public List<RouteEntry> RouteLog=new();
    public Dictionary<ulong,int> FuelRate=new(),RepairRate=new();
    public string LastRound="";
}

public sealed partial class Plugin
{
    private int roundCompanies,roundHandoffs,roundItems;
    private long roundStart;
    private ulong routeCompany;
    private string routeTitle="",routeGil="";
    private int routeMinutes=1440;
    private string routeFeedback="";
    private readonly List<(ulong Fc,FleetProfit Profit)> ranking=new();
    private Service.Snapshot? rankedSnapshot;
    private DateTime rankingDay;
    private readonly List<string> routeRanks=new();
    private bool routeChanged=true;

    private void RoundSummary(bool success)
    {
        if(trip?.Visit!=null)
        {
            config.LastRound=$"{DateTime.Now:dd.MM.yyyy HH:mm} • Wegtest • {(success?"Abgeschlossen":"Gestoppt")} • {safety.Count} Aktionen";
            safety.Note(config.LastRound);
            return;
        }
        config.LastRound=$"{DateTime.Now:dd.MM.yyyy HH:mm} • {(success?"Abgeschlossen":"Gestoppt")} • {roundCompanies} FC-Aufträge gestartet • "+
            $"{roundHandoffs} AutoRetainer-Abläufe beendet • {roundItems} Stück eingelagert • {safety.Count} Aktionen • {Math.Max(0,Environment.TickCount64-roundStart)/1000} s";
        safety.Note(config.LastRound);
    }

    private void ShowStats()
    {
        if(config.LastRound!="") Hint("Letzte lokale Runde • "+config.LastRound);
        if(state==null || state.Pending) { ConnectHint(); return; }
        if(state.Incomplete || health.Failures!=0) { Hint("Vollständigen Teamabgleich abwarten."); return; }
        var now=DateTimeOffset.Now;
        if(!ReferenceEquals(rankedSnapshot,state) || rankingDay!=now.Date)
        {
            rankedSnapshot=state;
            rankingDay=now.Date;
            ranking.Clear();
            if(state.Ledger is {} ledger)
                foreach(var (id,book) in ledger.Books)
                    if(state.Team.ContainsKey(id)) ranking.Add((id,FleetProfit.Calculate(book.History,now,TimeZoneInfo.Local)));
            ranking.Sort((a,b)=>b.Profit.Month.CompareTo(a.Profit.Month));
            routeChanged=true;
        }
        Heading("Nettoertrag der Gilden");
        Hint("Freigegebene Abschlüsse in Gil nach Kosten • Ortszeit • Woche ab Montag • nach Monatswert sortiert");
        if(ranking.Count==0) Hint("Keine freigegebenen Abrechnungen verfügbar.");
        foreach(var (fc,value) in ranking)
        {
            Line($"{Label(fc,state.Team[fc])} • Heute {value.Today:N0} • Woche {value.Week:N0} • Monat {value.Month:N0}");
            Hint($"{value.Count} Abschlüsse im Monat • {(value.Count>0?$"{value.Month/(decimal)value.Count:N0} Gil je Abschluss":"kein Durchschnitt")}");
        }
        Heading("Reichweite und Bauteile");
        Hint("Verbrauch je Fahrt als Planwert eintragen. Reparaturen hängen vom Verschleiß ab. Null deaktiviert die jeweilige Schätzung.");
        foreach(var (fc,g) in state.Team)
        {
            if(!ImGui.CollapsingHeader($"{Label(fc,g)}##stats{fc}")) continue;
            var stock=state.Inventory?.GetValueOrDefault(fc);
            bool fresh=stock?.MaterialsConfirmed(now.ToUnixTimeSeconds())==true;
            foreach(uint id in Catalog.Materials)
            {
                var rates=id==10155?config.FuelRate:config.RepairRate;
                int rate=rates.GetValueOrDefault(fc);
                ImGui.SetNextItemWidth(130);
                if(ImGui.InputInt($"{ItemName(id)} pro Fahrt##rate{fc}-{id}",ref rate))
                {
                    rates[fc]=rate=Math.Clamp(rate,0,9999);
                    SaveSafety();
                }
                if(!fresh) Hint("Kein bestätigter aktueller Vollbestand.");
                else
                {
                    int units=stock!.Material(id);
                    int? trips=FleetProfit.Trips(units,rate);
                    Line($"{units:N0} Stück • "+(trips.HasValue?$"ca. {trips} volle Bootsfahrten":"Verbrauch offen"));
                }
            }
            var parts=state.Local.GetValueOrDefault(fc)?.Components;
            foreach(var boat in g.Boats)
            {
                string name=g.Labels?.GetValueOrDefault(boat.Id)??$"Boot {boat.Id}";
                if(parts?.GetValueOrDefault(boat.Id) is {Length:4} d)
                    Line($"{name} • Rumpf {Durability.Display(d[0])} • Heck {Durability.Display(d[1])} • Bug {Durability.Display(d[2])} • Brücke {Durability.Display(d[3])}");
                else Hint($"{name} • Einzelwerte lokal unbekannt • Teamminimum {Durability.Display(g.Condition!=null && g.Condition.TryGetValue(boat.Id,out var value)?value:null)}");
            }
        }
        DrawRoutes(state);
    }

    private void DrawRoutes(Service.Snapshot snapshot)
    {
        if(!ImGui.CollapsingHeader("Routenvergleich • lokales Fahrtenbuch")) return;
        Hint("Je abgeschlossener Fahrt Route, Dauer und Ertrag eintragen. Vergleich nach Gesamt-Gil geteilt durch Gesamtstunden. Bis zu 300 Einträge auf diesem Gerät.");
        if(!snapshot.Team.ContainsKey(routeCompany)) routeCompany=0;
        if(ImGui.BeginCombo("Gilde##route",routeCompany==0?"Auswählen":Label(routeCompany,snapshot.Team[routeCompany])))
        {
            foreach(var (id,g) in snapshot.Team)
                if(ImGui.Selectable($"{Label(id,g)}##route{id}",routeCompany==id)) routeCompany=id;
            ImGui.EndCombo();
        }
        ImGui.InputText("Route",ref routeTitle,65);
        ImGui.InputInt("Dauer in Minuten",ref routeMinutes);
        ImGui.InputText("Ertrag in Gil",ref routeGil,12);
        if(ImGui.Button("Fahrt eintragen"))
        {
            var entry=new RouteEntry{Company=routeCompany,Name=routeTitle.Trim(),Minutes=routeMinutes,At=DateTimeOffset.UtcNow.ToUnixTimeSeconds()};
            if(long.TryParse(routeGil,out entry.Gil) && entry.Valid)
            {
                if(config.RouteLog.Count>=300) config.RouteLog.RemoveAt(0);
                config.RouteLog.Add(entry);
                routeGil="";
                routeChanged=true;
                SaveSafety();
                routeFeedback="Fahrt eingetragen.";
            }
            else routeFeedback="FC, Route, Gil und Fahrtdauer von 1 bis 43.200 Minuten prüfen.";
        }
        if(routeFeedback!="") Hint(routeFeedback);
        if(routeChanged)
        {
            routeRanks.Clear();
            foreach(var group in config.RouteLog.Where(x=>x.Valid && snapshot.Team.ContainsKey(x.Company))
                .GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).OrderByDescending(x=>FleetProfit.Hourly(x)))
                routeRanks.Add($"{group.Key} • {FleetProfit.Hourly(group):N0} Gil/h • {group.Count()} Fahrten");
            routeChanged=false;
        }
        foreach(var line in routeRanks) Line(line);
        if(ImGui.CollapsingHeader("Einträge prüfen"))
            for(int i=config.RouteLog.Count-1;i>=0;i--)
            {
                var e=config.RouteLog[i];
                if(!snapshot.Team.TryGetValue(e.Company,out var g)) continue;
                if(ImGui.Button($"Entfernen##trip{i}"))
                { config.RouteLog.RemoveAt(i); routeChanged=true; SaveSafety(); break; }
                ImGui.SameLine();
                Line($"{When(e.At)} • {Label(e.Company,g)} • {e.Name} • {e.Minutes} min • {e.Gil:N0} Gil");
            }
    }
}
