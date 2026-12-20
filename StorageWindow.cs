using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using System.Numerics;
using Lumina.Excel.Sheets;

namespace SubmarineTrackerSync;

public partial class Config
{
    public bool MaterialChat=true, AutoStockPages=true;
}

public sealed partial class Plugin
{
    private readonly IDataManager data;
    private readonly bool storageRegistered;
    private readonly ChestReader reader=new();
    private readonly MaterialAlerts materialAlerts=new();
    private readonly Dictionary<ulong,LimitDraft> drafts=new();
    private bool stockOnline;

    private sealed class LimitDraft(Stock stock)
    {
        internal readonly int Revision=stock.Revision;
        internal int Fuel=stock.Limits.GetValueOrDefault(10155u);
        internal int Repair=stock.Limits.GetValueOrDefault(10373u);
    }

    private string ItemName(uint id)=>Catalog.Label(id,data.GetExcelSheet<Item>().GetRowOrDefault(id)?.Name.ExtractText());
    private int? Price(uint id)
    {
        var row=data.GetExcelSheet<Item>().GetRowOrDefault(id);
        return row.HasValue && row.Value.PriceLow==Catalog.Prices[id]?Catalog.Prices[id]:null;
    }

    private void ResetStorage()
    {
        stockOnline=false;
        liveLayouts.Clear();
        layoutDrafts.Clear();
        drafts.Clear();
        reader.Reset();
        materialAlerts.Reset();
    }

    private void NotifyStock(Service.Snapshot snapshot,long utc)
    {
        if (snapshot.Inventory==null || snapshot.Incomplete) { ResetStorage(); return; }
        stockOnline=true;
        foreach(var id in liveLayouts.Keys.Where(id=>!snapshot.Team.ContainsKey(id)).ToArray()) liveLayouts.Remove(id);
        foreach(var id in layoutDrafts.Keys.Where(id=>!snapshot.Team.ContainsKey(id) || snapshot.Rights?.Admin!=true).ToArray()) layoutDrafts.Remove(id);
        foreach(var (id,rules) in config.ChestRules)
            rules.Capacity=snapshot.Inventory.GetValueOrDefault(id)?.PageCount??5;
        foreach (var fc in drafts.Keys.Where(id=>!snapshot.Team.ContainsKey(id)).ToArray()) drafts.Remove(fc);
        foreach (var (fc,id) in materialAlerts.Update(snapshot.Inventory,utc))
        {
            if (!config.MaterialChat || !snapshot.Team.TryGetValue(fc,out var group)) continue;
            var stock=snapshot.Inventory[fc];
            chat.Print($"[Lager] {Label(fc,group)} • {ItemName(id)} unter Mindestbestand ({stock.Material(id)}/{stock.Limits[id]}).");
        }
    }

    private void StockWarnings()
    {
        if (!stockOnline || state?.Inventory==null) return;
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var (fc,stock) in state.Inventory)
        foreach (var id in Catalog.Materials)
        {
            if (!stock.Low(id,now) || !state.Team.TryGetValue(fc,out var group)) continue;
            ImGui.PushStyleColor(ImGuiCol.Text,new Vector4(1f,.29f,.26f,1f));
            ImGui.PushTextWrapPos(0);
            ImGui.TextUnformatted($"! {Label(fc,group)} • {ItemName(id)} {stock.Material(id)}/{stock.Limits[id]}");
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
        }
    }

    private void DrawStorage()
    {
            if (state?.Rights==null || state.Pending) ImGui.TextUnformatted("Zuerst über /sm einem Team beitreten und freischalten lassen.");
            else if (!state.Rights.Secured) ImGui.TextUnformatted("Die Leitung muss zuerst in /sadmin die FC-Rechte aktivieren.");
            else if (state.Team.Count==0) ImGui.TextUnformatted("Keine FC zugewiesen.");
            else
            {
                ImGui.TextUnformatted(job==null?status:"Abgleich läuft …");
                if (!stockOnline) ImGui.TextUnformatted("Verbindung unterbrochen. Keine bestätigten Gesamtwerte.");
                if (warning!="") ImGui.TextUnformatted(warning);
                if (reader.Status!="") ImGui.TextUnformatted(reader.Status);

                if (!state.CheckedPages) ImGui.TextWrapped("Erfassung pausiert. Datenbank-Migration 006 fehlt.");
                if (ImGui.Checkbox("Fächer mit erkannter Beute oder Material automatisch übernehmen",ref config.AutoStockPages))
                {
                    reader.Reset();
                    pi.SavePluginConfig(config);
                }
                if (reader.Current!=0 && state.Team.ContainsKey(reader.Current))
                {
                    ImGui.TextWrapped("Öffne jedes Fach im Spiel und vergleiche die Vorschau. Erst nach vollständigem Laden bestätigen. Nur Beute, Kits und Treibstoff werden gezählt.");
                    foreach (var (index,items) in reader.Candidates)
                    {
                        if (!reader.NeedsCheck(index)) continue;
                        var preview=items.Count==0?"Keine erfasste Beute und kein Material":string.Join(", ",items.Select(x=>$"{x.Value} × {ItemName(uint.Parse(x.Key.Split(':')[0]))}{(x.Key.EndsWith(":HQ")?" HQ":"")}"));
                        ImGui.TextWrapped($"Fach {index} • {preview}");
                        if (job==null && ImGui.Button($"Fach {index} geprüft – bestätigen")) reader.Confirm(index);
                    }
                }
                StockWarnings();
                foreach (var (fc,group) in state.Team)
                    if (ImGui.CollapsingHeader($"{Label(fc,group)}##stock{fc}",ImGuiTreeNodeFlags.DefaultOpen))
                        DrawCompanyStock(fc,state.Inventory?.GetValueOrDefault(fc)??new Stock(),state);
            }
    }

    private void DrawCompanyStock(ulong fc,Stock stock,Service.Snapshot snapshot)
    {
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var confirmed=stockOnline && stock.MaterialsConfirmed(now);
        var display=stock.DisplayStock(now);
        string mode=stock.ManualPages>0?"Manuell":stock.DetectedPages>0?"Automatisch":"Automatisch • Rang ausstehend";
        ImGui.TextUnformatted($"Freigeschaltete Fächer • {stock.PageCount} • {mode}");
        if(stock.ManualPages>0 && stock.DetectedPages>0 && stock.ManualPages!=stock.DetectedPages)
            ImGui.TextUnformatted($"FC-Rang ergibt {stock.DetectedPages} Fächer. Manuelle Auswahl prüfen.");
        if (snapshot.Rights?.Admin==true && stockOnline && job==null &&
            ImGui.BeginCombo($"Fachverwaltung##capacity{fc}",stock.ManualPages==0?"Automatisch":$"{stock.ManualPages} manuell"))
        {
            foreach(int n in (ReadOnlySpan<int>)[0,1,3,4,5])
                if(ImGui.Selectable(n==0?"Automatisch":$"{n} freigeschaltet",n==stock.ManualPages) && n!=stock.ManualPages)
                    Start(stock:new("capacity",fc,stock.Revision,new {Count=n}));
            ImGui.EndCombo();
        }
        var loaded=Enumerable.Range(1,stock.PageCount).Where(i=>stock.Pages.TryGetValue(i,out var p) && p.At==stock.At).ToArray();
        if (stock.At==0) ImGui.TextUnformatted("Noch keine Erfassung. Gildentruhe öffnen und alle freigeschalteten Fächer laden.");
        else
        {
            ImGui.TextUnformatted($"{loaded.Length}/{stock.PageCount} Fächer • {DateTimeOffset.FromUnixTimeSeconds(stock.At).ToLocalTime():dd.MM.yyyy HH:mm:ss}");
            if (!confirmed)
            {
                ImGui.TextUnformatted("Kein aktueller Vollbestand für Materialwarnungen.");
            }
            if (ImGui.TreeNode($"Fachdetails##{fc}"))
            {
                for (int i=1;i<=5;i++)
                {
                    if(i>stock.PageCount) { ImGui.TextDisabled($"Fach {i} • gesperrt"); continue; }
                    if (!stock.Pages.TryGetValue(i,out var page)) { ImGui.TextUnformatted($"Fach {i} • unbekannt"); continue; }
                    var member=snapshot.Members.GetValueOrDefault(page.Member)??"Ehemaliges Mitglied";
                    ImGui.TextUnformatted($"Fach {i} • {member} • {DateTimeOffset.FromUnixTimeSeconds(page.At).ToLocalTime():dd.MM. HH:mm:ss} • Rev. {page.Revision}"+(page.At==stock.At?"":" • älter"));
                }
                ImGui.TreePop();
            }
        }
        Hint(stock.TeamLayout!=null?"Teamregel aktiv • Abrechnungsfächer für alle Mitglieder":"Lokale Fachauswahl • noch keine Teamregel");
        if(ImGui.CollapsingHeader($"Team-Fachregeln##layout{fc}"))
        {
            ImGui.PushID($"layout{fc}");
            DrawTeamLayout(fc,stock);
            ImGui.PopID();
        }
        var scope=stock.Scope(config.ChestRules.GetValueOrDefault(fc));
        var sale=stockOnline?stock.Sale(scope,now,Price):default;
        var tabs=scope==null?"1–5 gemeinsam":scope.Length==0?"keine":string.Join(", ",scope);
        ImGui.TextUnformatted($"Abrechnungsfächer • {tabs}");
        if (sale.Oldest==0) ImGui.TextUnformatted("Beutewert offen • Loot-Ziele und aktuelle Fachstände prüfen.");
        else ImGui.TextUnformatted($"Ältester Fachstand • {DateTimeOffset.FromUnixTimeSeconds(sale.Oldest).ToLocalTime():dd.MM.yyyy HH:mm}");
        if (sale.Oldest>0 && ImGui.BeginTable($"goods{fc}",4,ImGuiTableFlags.RowBg|ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("Beute",ImGuiTableColumnFlags.WidthStretch,2.4f);
            ImGui.TableSetupColumn("Menge");
            ImGui.TableSetupColumn("Gil/Stück");
            ImGui.TableSetupColumn("Wert (Gil)");
            ImGui.TableHeadersRow();
            foreach (var id in Catalog.Prices.Keys)
            {
                var price=Price(id);
                var count=stock.Count(id,false,scope);
                var hq=stock.Count(id,true,scope);
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); ImGui.TextUnformatted(ItemName(id));
                ImGui.TableNextColumn(); ImGui.TextUnformatted(hq==0?$"{count}":$"{count} + {hq} HQ");
                ImGui.TableNextColumn(); ImGui.TextUnformatted(price?.ToString("N0")??"ungeprüft");
                ImGui.TableNextColumn(); ImGui.TextUnformatted(price.HasValue && hq==0?((long)count*price.Value).ToString("N0"):"–");
            }
            ImGui.EndTable();
            var value=sale.Value;
            ImGui.TextUnformatted(value.HasValue?$"Beutewert • {value.Value:N0} Gil":"Beutewert offen • Preis oder Qualität prüfen");
        }
        ImGui.Separator();
        foreach (var id in Catalog.Materials)
        {
            var limit=stock.Limits.GetValueOrDefault(id);
            ImGui.TextUnformatted($"{ItemName(id)} • {(display==null?"unbekannt":display.Material(id)+(confirmed?"":" (alter Stand)"))} • Minimum {(limit==0?"aus":limit.ToString())}");
        }
        if (snapshot.Rights?.Admin!=true || !stockOnline) return;
        if (!drafts.TryGetValue(fc,out var draft) || draft.Revision!=stock.Revision) drafts[fc]=draft=new(stock);
        ImGui.InputInt($"{ItemName(10155)}##fuel{fc}",ref draft.Fuel);
        ImGui.InputInt($"{ItemName(10373)}##repair{fc}",ref draft.Repair);
        if (draft.Fuel is <0 or >999999 || draft.Repair is <0 or >999999) ImGui.TextUnformatted("Wert von 0 bis 999999 eingeben.");
        else if (job==null && ImGui.Button($"Mindestbestände speichern (0 = aus)##{fc}"))
            Start(stock:new("limits",fc,draft.Revision,new Dictionary<uint,int>{{10155,draft.Fuel},{10373,draft.Repair}}));
    }
}
