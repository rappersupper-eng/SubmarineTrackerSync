using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private readonly bool payRegistered;
    private bool payRefresh;
    private string payFeedback="",question="";
    private StockCommand? payDecision;
    private readonly Dictionary<ulong,CostDraft> costDrafts=new();
    private readonly Dictionary<ulong,string> reasons=new();

    private sealed class CostDraft(CostPolicy policy)
    {
        internal readonly int Revision=policy.Revision;
        internal string Mode=policy.Mode;
        internal string Input=policy.Mode=="percent"?(policy.Value/100m).ToString("0.##"):policy.Value.ToString();
    }

    private void ResetPay()
    {
        costDrafts.Clear();
        reasons.Clear();
        payDecision=null;
        question=payFeedback="";
        payRefresh=false;
    }

    private void ReceivePay(Service.Snapshot snapshot)
    {
        if (snapshot.Ledger is not { } ledger) { if (!payRefresh) ResetPay(); return; }
        foreach (var id in costDrafts.Keys.Where(id=>!ledger.Books.ContainsKey(id)).ToArray()) costDrafts.Remove(id);
        foreach (var id in reasons.Keys.Where(id=>!ledger.Books.ContainsKey(id)).ToArray()) reasons.Remove(id);
        if (payDecision!=null && !ledger.Books.ContainsKey(payDecision.Fc)) payDecision=null;
        if (snapshot.PayStatus=="resolved") reasons.Clear();
        payFeedback=snapshot.PayStatus switch
        {
            "changed"=>"Stand geändert oder Vorgang bereits verarbeitet. Neue Vorschau und Verlauf prüfen.",
            "closed"=>"Abrechnung archiviert. Beute jetzt im Spiel entnehmen und verkaufen.",
            "resolved"=>"Manuelle Klärung dokumentiert. Neue Beute vor dem nächsten Abschluss prüfen.",
            "paid"=>"Auszahlung dokumentiert.",
            "saved"=>"Betriebskosten gespeichert.",
            _=>payFeedback
        };
    }

    private static string When(long at)=>DateTimeOffset.FromUnixTimeSeconds(at).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
    private static void Line(string text)=>ImGui.TextUnformatted(text);
    private void AskPay(StockCommand command,string message)
    {
        payDecision=command;
        question=message;
        payFeedback="";
    }

    private void PayBody()
    {
        if (payFeedback!="") Line(payFeedback);
        if (job!=null) Line("Abgleich läuft …");
        if (job==null && ImGui.Button("Neu laden")) { payRefresh=true; return; }
        if (state?.Rights==null || state.Pending) { Line("Zuerst über /sm verbinden und freischalten lassen."); return; }
        if (!state.Rights.Secured) { Line("Die Leitung muss zuerst unter /sadmin die FC-Rechte aktivieren."); return; }
        if (payRefresh || !stockOnline || state.Incomplete || state.Ledger is not { } ledger)
        {
            Line("Warte auf einen bestätigten Serverstand.");
            return;
        }
        if (payDecision is { } decision)
        {
            Line(question);
            if (job==null && ImGui.Button("Verbindlich bestätigen"))
            {
                payDecision=null;
                Start(stock:decision);
            }
            if (ImGui.Button("Abbrechen")) payDecision=null;
            return;
        }
        Line($"Meine Anteile   •   Offen {ledger.Due:N0} Gil   •   Bezahlt {ledger.Paid:N0} Gil");
        if (ImGui.CollapsingHeader("Meine Auszahlungen",ImGuiTreeNodeFlags.DefaultOpen))
        {
            if (ledger.Mine.Count==0) Line("Noch keine Anteile.");
            foreach (var part in ledger.Mine)
            {
                var fc=state.Team.TryGetValue(part.Fc,out var group)?Label(part.Fc,group):$"FC {part.Fc}";
                var paid=part.Payment==null?(part.Amount==0?"kein Betrag":"offen"):$"bezahlt • {part.Payment.Name} am {When(part.Payment.At)}";
                Line($"{fc} • #{part.Revision} • {When(part.ClosedAt)} • {part.Amount:N0} Gil • {paid}");
            }
        }
        if (!state.Rights.Admin) return;
        Line("Entnahme, Verkauf und Gil-Übergabe erfolgen manuell im Spiel.");
        foreach (var (fc,book) in ledger.Books)
        {
            if (!state.Team.TryGetValue(fc,out var group)) continue;
            var label=Label(fc,group);
            if (!ImGui.CollapsingHeader($"{label} • {fc}##pay{fc}")) continue;
            ImGui.PushID(fc.ToString());
            DrawBook(fc,label,book,state.Inventory?.GetValueOrDefault(fc)??new Stock(),state.Rights.Boss);
            ImGui.PopID();
        }
    }

    private void DrawBook(ulong fc,string label,Book book,Stock stock,bool boss)
    {
        var utc=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var proposal=book.Preview;
        var scope=stock.Scope(config.ChestRules.GetValueOrDefault(fc));
        string tabs=scope==null?"1–5 (keine Loot-Regeln)":scope.Length==0?"keine gültige Zuordnung":string.Join(", ",scope);
        Line($"Abrechnungsfächer • {tabs} • {(stock.TeamLayout==null?"lokal":"Teamregel")}");
        bool matching=scope==null?proposal.LootPages==null:proposal.LootPages!=null && scope.SequenceEqual(proposal.LootPages);
        Line("Gespeicherte Betriebskosten • "+book.Policy.Description);
        if (!costDrafts.TryGetValue(fc,out var draft) || draft.Revision!=book.Policy.Revision)
            costDrafts[fc]=draft=new(book.Policy);
        if (ImGui.TreeNode("Kosten bearbeiten"))
        {
            if (ImGui.RadioButton("Aus",draft.Mode=="off")) draft.Mode="off";
            ImGui.SameLine();
            if (ImGui.RadioButton("Prozent",draft.Mode=="percent")) draft.Mode="percent";
            ImGui.SameLine();
            if (ImGui.RadioButton("Feste Gil",draft.Mode=="fixed")) draft.Mode="fixed";
            if (draft.Mode!="off") ImGui.InputText(draft.Mode=="percent"?"Prozent (0–100)":"Gil",ref draft.Input,24);
            if (!CostPolicy.Parse(draft.Mode,draft.Input,out var value)) Line("Ganze Gil oder Prozent mit maximal zwei Nachkommastellen eingeben.");
            else if (job==null && ImGui.Button("Kosten speichern"))
            {
                payFeedback="";
                Start(stock:new("pay_cost",fc,draft.Revision,new {draft.Mode,Value=value}));
            }
            ImGui.TreePop();
        }
        if (book.Held is int held)
        {
            Line($"Abrechnung #{held} gesperrt bis zur vollständigen Leerstandsmeldung für alle acht Beutearten. Material darf bleiben.");
            if (boss && stock.Confirmed(utc) && stock.Pages[1].Revision>held && stock.Value(utc,Price)>0 &&
                ImGui.TreeNode("Erneute Einlagerung vor Leerstand klären"))
            {
                Line("Nur verwenden, wenn die alte Beute vollständig verkauft wurde und der neue Bestand unabhängig geprüft ist.");
                var reason=reasons.GetValueOrDefault(fc)??"";
                if (ImGui.InputText("Begründung",ref reason,181)) reasons[fc]=reason;
                if (job==null && reason.Trim().Length>=8 && !reason.Any(char.IsControl) && ImGui.Button("Klärung prüfen"))
                    AskPay(new("pay_resolve",fc,stock.Revision,new {Held=held,Reason=reason.Trim(),Confirm="yes"}),
                        $"{label} ({fc}) • Bestand #{stock.Revision}. Ich bestätige, dass alle Gegenstände der Abrechnung #{held} entnommen und verkauft wurden. Nur neue Beute ist vorhanden. Grund: {reason}");
                ImGui.TreePop();
            }
        }
        else if(scope is {Length:0}) Line("Loot-Ziele unter /sauto prüfen.");
        else if(!matching) Line("Fächer geändert • neu laden und Datenbankmigration 008 prüfen.");
        else if (proposal.Error!=null) Line(proposal.Error switch
        {
            "cost"=>"Kosten übersteigen den Bruttowert.",
            "empty"=>"Keine abrechenbare Beute.",
            "quality"=>"Ungeprüfte Qualität. Abschluss gesperrt.",
            "members"=>"Keine zugewiesenen Mitglieder.",
            _=>"Unter /slager die angezeigten Abrechnungsfächer aktuell erfassen."
        });
        else
        {
            Line($"Vorschau • Bestand #{proposal.Revision} • ältester Fachstand {When(proposal.Captured)}");
            DrawAmounts(proposal);
            var uncommitted=!CostPolicy.Parse(draft.Mode,draft.Input,out var raw) || draft.Mode!=book.Policy.Mode || raw!=book.Policy.Value;
            if (uncommitted) Line("Geänderte Kosten vor dem Abschluss speichern.");
            else if (!proposal.Verified(stock,utc,Price)) Line("Bestand oder Preise ungeprüft. Erfassung aktualisieren.");
            else if (job==null && ImGui.Button("Abrechnung prüfen"))
                AskPay(new("pay_close",fc,proposal.Revision,new {proposal.Fingerprint,proposal.Prices,Confirm="yes"}),
                  $"{label} ({fc}) • Fächer {tabs} • Bestand #{proposal.Revision} • {proposal.Gross:N0} Gil abzüglich {proposal.Cost:N0} Gil Kosten. {proposal.Net:N0} Gil für {proposal.Shares.Count} Mitglieder verbindlich festschreiben?");
        }
        ImGui.Separator();
        Line("Verlauf und Zahlungsbestätigungen");
        if (book.History.Count==0) Line("Noch keine Abschlüsse.");
        foreach (var sale in book.History)
        {
            if (!ImGui.TreeNode($"#{sale.Revision} • {When(sale.ClosedAt)} • {sale.Net:N0} Gil##archive{sale.Revision}")) continue;
            if(sale.LootPages!=null) Line("Abgerechnete Fächer • "+string.Join(", ",sale.LootPages));
            Line($"Abgeschlossen von {sale.ByName} • Bestand vom {When(sale.Captured)}");
            DrawAmounts(sale);
            if (sale.ClearedAt is long time)
            {
                Line($"Entnahme bestätigt am {When(time)} • {state?.Members.GetValueOrDefault(sale.ClearedBy??"")??sale.ClearedBy}");
                if (sale.Reason!=null) Line("Manuelle Klärung • "+sale.Reason);
            }
            else Line("Entnahme noch nicht bestätigt.");
            foreach (var (id,share) in sale.Shares)
            {
                if (share.Amount==0) continue;
                if (sale.Payments.TryGetValue(id,out var receipt)) Line($"{share.Name} ({id[..8]}) • bezahlt am {When(receipt.At)} von {receipt.Name}");
                else if (job==null && ImGui.Button($"Auszahlung bestätigen • {share.Name} ({id[..8]}) • {share.Amount:N0} Gil##{id}"))
                    AskPay(new("pay_paid",fc,sale.Revision,new {Target=id,Confirm="yes"}),
                        $"{label} ({fc}) • #{sale.Revision} • Hast du {share.Name} ({id[..8]}) bereits {share.Amount:N0} Gil im Spiel übergeben?");
            }
            ImGui.TreePop();
        }
    }

    private void DrawAmounts(Settlement sale)
    {
        foreach (var (id,count) in sale.Counts.OrderBy(p=>p.Key))
            Line($"{ItemName(id)} • {count:N0} × {sale.Prices[id]:N0} = {count*sale.Prices[id]:N0} Gil");
        Line($"Brutto {sale.Gross:N0} • Kosten {sale.Cost:N0} ({sale.Policy.Description}) • Gewinn {sale.Net:N0} Gil");
        foreach (var (id,share) in sale.Shares.OrderBy(p=>p.Key,StringComparer.Ordinal))
            Line($"{share.Name} ({id[..8]}) • {share.Amount:N0} Gil");
    }
}
