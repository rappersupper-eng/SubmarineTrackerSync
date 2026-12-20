using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private readonly bool adminRegistered;

    private AdminCommand? pendingAction;
    private string confirmText="", replacement="";
    private string MyId=>state?.Rights?.Me??"";

    private void Confirm(AdminCommand action,string text)
    {
        pendingAction=action with { Confirm="yes" };
        confirmText=text;
    }

    private void AdminBody()
    {
        if(copyId!=Guid.Empty) FinishInvite(drawing:true);
        ImGui.TextUnformatted(status);
        if (job!=null) { ImGui.TextUnformatted("Serverantwort ausstehend …"); return; }
        if (state?.Rights is not { } rights)
        {
            if (ImGui.Button("Verbindung unter /sm prüfen")) Navigate(Page.Settings);
            return;
        }
        if (state.Pending)
        {
            ImGui.TextUnformatted("Anfrage offen. Für einen Gerätewechsel diese ID am bisherigen Gerät eingeben. Die Anfrage dafür nicht als neues Mitglied freischalten.");
            if (ImGui.Button("Geräte-ID kopieren")) ImGui.SetClipboardText(MyId);
            ImGui.TextUnformatted(MyId);
            return;
        }
        ImGui.TextUnformatted($"{state.Title} • {rights.Role(MyId)}");
        if (pendingAction is { } action)
        {
            ImGui.TextUnformatted(confirmText);
            if (ImGui.Button("Verbindlich bestätigen"))
            {
                pendingAction=null;
                Start(command:action);
            }
            ImGui.SameLine();
            if (ImGui.Button("Abbrechen")) pendingAction=null;
            return;
        }
        if (!rights.Secured)
        {
            ImGui.TextUnformatted("Altbetrieb: Der Teamcode erlaubt noch Zugriff auf alle FCs. Zuweisungen vor der Umstellung prüfen. Ohne Zuweisung ist danach keine FC sichtbar.");
            if (rights.Leader==null) ImGui.TextUnformatted("Leitung fehlt. Der Datenbankbetreiber muss die Identität prüfen.");
            if (rights.Boss && ImGui.Button("FC-Rechte aktivieren"))
                Confirm(new("activate"),"Alte Clients sperren und nur zugewiesene FCs anzeigen? Auch die Leitung braucht eine Zuweisung.");
        }
        if (rights.Admin)
        {
            if(rights.Secured) InvitePanel(rights);
            if(inviteTask!=null) return;
            if (ImGui.CollapsingHeader("Klassische Beitrittsanfrage (STS1)") && ImGui.Button("Klassische Einladung kopieren (STS1)")) ImGui.SetClipboardText(Invitation());
            foreach (var (id,alias) in rights.Requests)
            {
                ImGui.TextUnformatted($"Anfrage von {alias} • {id[..12]}");
                if (ImGui.Button($"Ohne FC aufnehmen##{id}")) Start(command:new("approve",id));
                ImGui.SameLine();
                if (ImGui.Button($"Ablehnen##{id}")) Start(command:new("reject",id));
            }
            ImGui.TextUnformatted("FC-Zuweisung bedeutet auch Gewinnbeteiligung.");
        }
        foreach (var (id,alias) in state.Members.OrderBy(x=>x.Value))
        {
            if (!ImGui.CollapsingHeader($"{alias} • {rights.Role(id)} • {id[..8]}##{id}")) continue;
            if (rights.Boss && id!=MyId)
            {
                var officer=rights.Officers.ContainsKey(id);
                if (ImGui.Button((officer?"Zum Mitglied machen":"Zum Offizier ernennen")+"##"+id))
                    Start(command:new(officer?"demote":"promote",id));
                ImGui.SameLine();
                if (ImGui.Button($"Leitung übertragen##{id}"))
                    Confirm(new("transfer",id),$"Leitung an {alias} ({id[..8]}) übertragen? Du wirst Offizier.");
            }
            foreach (var (fc,label) in rights.Catalog)
            {
                var assigned=rights.Assigned(id,fc);
                if (!rights.CanAssign(id,fc))
                {
                    if (assigned) ImGui.TextUnformatted(label+" • zugewiesen");
                    continue;
                }
                if (ImGui.Checkbox($"{label} ({fc})##{id}-{fc}",ref assigned))
                    Start(command:new(assigned?"grant":"revoke",id,fc));
            }
        }
        DeviceControls();
        ImGui.Separator();
        ImGui.PushStyleColor(ImGuiCol.Text,new Vector4(1,.48f,.44f,1));
        if (rights.Boss && ImGui.Button("Team löschen"))
            Confirm(new("delete"),$"Team {state.Title} mit allen Bootsdaten, Rechten und Notizen dauerhaft löschen?");
        ImGui.PopStyleColor();
    }

    private void DeviceControls()
    {
        if (pendingAction is { Action:"move" } transfer)
        {
            Line(confirmText);
            if (job==null && ImGui.Button("Gerät wechseln")) { pendingAction=null; Start(command:transfer); }
            ImGui.SameLine();
            if (ImGui.Button("Abbrechen")) pendingAction=null;
            return;
        }
        if (state?.Rights?.Secured==true && ImGui.CollapsingHeader("Eigenes Gerät wechseln"))
        {
            ImGui.TextUnformatted("Am neuen Gerät beitreten und die dort angezeigte Geräte-ID hier einfügen. Diese Installation verliert ihren Zugriff.");
            ImGui.InputText("Geräte-ID",ref replacement,65);
            if (replacement.Length==64 && replacement.All(Uri.IsHexDigit) && ImGui.Button("Wechsel prüfen"))
                Confirm(new("move",replacement),$"Eigene Rolle und Rechte an Gerät {replacement} übertragen? Nur die ID des eigenen neuen Geräts verwenden.");
        }
    }
}
