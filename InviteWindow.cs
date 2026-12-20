using Dalamud.Bindings.ImGui;
using System.Security.Cryptography;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private Task<InviteResult>? inviteTask;
    private CancellationTokenSource? inviteStop;
    private InviteCode? joiningInvite;
    private string joinCredential="",inviteNotice="",inviteAlias="";
    private Guid copyId,copiedId;
    private bool listRequested;
    private int inviteHours=24;
    private bool inviteOfficer,invitesLoaded;
    private readonly HashSet<ulong> inviteCompanies=new();
    private InviteEntry[] invitations=[];
    private long nextInvite;

    private void ResetInvites()
    {
        inviteStop?.Cancel();
        inviteStop?.Dispose();
        inviteStop=null;
        inviteTask=null;
        joiningInvite=null;
        joinCredential=inviteNotice=inviteAlias="";
        copyId=copiedId=Guid.Empty;
        listRequested=false;
        inviteCompanies.Clear();
        inviteOfficer=invitesLoaded=false;
        invitations=[];
    }

    private void RequestInvite(string action,object options,InviteCode? join=null,Guid copy=default)
    {
        if(job!=null || inviteTask!=null || connecting || leaving || AutomationRunning)
        { inviteNotice="Laufenden Vorgang abwarten."; return; }
        if(Environment.TickCount64<nextInvite) { inviteNotice="Bitte kurz warten und erneut klicken."; return; }
        if(join==null && (state?.Rights is not {Admin:true,Secured:true} || config.Code=="")) return;
        if(join!=null && config.Code!="") return;
        nextInvite=Environment.TickCount64+(action is "list" or "issue" ? 0 : 1000);
        copyId=copy;
        copiedId=Guid.Empty;
        joiningInvite=join;
        // Never send an existing device credential to a different project supplied in a link.
        joinCredential=join!=null && config.Project!=join.Project?
            Convert.ToHexString(RandomNumberGenerator.GetBytes(32)):config.MemberToken;
        inviteNotice="";
        inviteStop=new();
        inviteTask=InviteApi.Send(join?.Project??config.Project,join?.Key??config.Key,
            join==null?config.Code:"",joinCredential,action,options,inviteStop.Token);
    }

    private void FinishInvite(bool drawing=false)
    {
        if(inviteTask is not {IsCompleted:true} task) return;
        // Clipboard writes belong on the ImGui draw thread and only on this page.
        bool visible=open && page==Page.Admin && state?.Rights?.Admin==true;
        if(copyId!=Guid.Empty && visible && !drawing && Environment.TickCount64<nextInvite+16000) return;
        var requested=copyId;
        copyId=Guid.Empty;
        var join=joiningInvite;
        inviteTask=null;
        joiningInvite=null;
        inviteStop?.Dispose();
        inviteStop=null;
        try
        {
            var result=task.GetAwaiter().GetResult();
            if(join!=null)
            {
                if(!InviteCode.Hex(result.Code) || !HasName(result.Alias??"")) throw new InvalidDataException();
                config.Project=join.Project;
                config.Key=join.Key;
                config.MemberToken=joinCredential;
                config.Code=result.Code!;
                config.Alias=aliasDraft=result.Alias!;
                input=inviteNotice="";
                // Persist admission before the first normal sync, even if the tracker is offline.
                pi.SavePluginConfig(config);
                status="Einladung eingelöst • Team wird geladen.";
                Start();
                return;
            }
            if(state?.Rights?.Admin!=true) return;
            if(requested!=Guid.Empty)
            {
                if(!visible || !drawing) return;
                var code=result.CopyCode(requested,config.Project,config.Key);
                if(code==null) throw new InvalidDataException();
                ImGui.SetClipboardText(code);
                copiedId=requested;
                return;
            }
            invitesLoaded=true;
            invitations=result.Invites;
            if(InviteCode.Hex(result.Ticket))
            {
                inviteAlias="";
                inviteOfficer=false;
                inviteCompanies.Clear();
                inviteNotice="Erstellt. Bei der offenen Einladung auf „Einladung kopieren“ klicken.";
            }

        }
        catch(HttpRequestException ex) when(ex.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized)
        {
            if(requested!=Guid.Empty)
            {
                inviteNotice="Kopieren abgelehnt. Einladungen aktualisieren und Rechte prüfen.";
                return;
            }
            inviteNotice=join==null?"Aktion abgelehnt. Rechte, Gilden und Laufzeit prüfen.":"Einladung ungültig, abgelaufen, widerrufen oder bereits verwendet. Bestehende Mitgliedschaft prüfen.";
        }
        catch(Exception)
        {
            inviteNotice="Keine sichere Bestätigung. Einladungsliste und Mitgliedschaft prüfen. Datenbankmigration 012 erforderlich.";
        }
        finally { joinCredential=""; }
    }

    private void InvitePanel(TeamAccess rights)
    {
        if(!ImGui.CollapsingHeader("Einmaleinladungen")) return;
        if(AutomationRunning) { Hint("Erst den laufenden Auftrag beenden."); return; }
        if(inviteTask!=null) { Hint("Einladungen werden abgeglichen …"); return; }
        if(inviteNotice!="") Hint(inviteNotice);
        if(!invitesLoaded && !listRequested && Environment.TickCount64>=nextInvite)
        {
            listRequested=true;
            RequestInvite("list",new {});
            return;
        }
        ImGui.Separator();
        ImGui.InputText("Startname",ref inviteAlias,133);
        Hint("Das Mitglied kann den Anzeigenamen nach dem Beitritt ändern.");
        if(rights.Boss) ImGui.Checkbox("Als Offizier aufnehmen",ref inviteOfficer);
        else inviteOfficer=false;
        ImGui.SliderInt("Gültigkeit in Stunden",ref inviteHours,1,168);
        inviteHours=Math.Clamp(inviteHours,1,168);
        Hint("Gilden für den Beitritt auswählen");
        inviteCompanies.RemoveWhere(fc=>!rights.Catalog.ContainsKey(fc));
        foreach(var (id,label) in rights.Catalog)
        {
            bool selected=inviteCompanies.Contains(id);
            if(ImGui.Checkbox($"{label.Replace('#','＃')}##invite{id}",ref selected))
            {
                if(selected) inviteCompanies.Add(id); else inviteCompanies.Remove(id);
            }
        }
        if(inviteCompanies.Count==0) Hint("Ohne Zuweisung sieht das Mitglied noch keine Gilde.");
        if(inviteOfficer) Hint("Offiziere können Mitglieder verwalten. Link nur an die vorgesehene Person geben.");
        if(ImGui.Button("Einmaleinladung erstellen"))
        {
            if(!HasName(inviteAlias)) inviteNotice="Startnamen mit 1–32 Zeichen ohne # angeben.";
            else RequestInvite("issue",new { Alias=inviteAlias.Trim(),Officer=inviteOfficer,Hours=inviteHours,
                Companies=inviteCompanies.Select(id=>id.ToString()).ToArray() });
        }
        if(ImGui.Button("Einladungen aktualisieren")) RequestInvite("list",new {});
        if(invitesLoaded && invitations.Length==0) Hint("Keine Einladungen vorhanden.");
        foreach(var item in invitations)
        {
            ImGui.Separator();
            var until=DateTimeOffset.FromUnixTimeSeconds(item.Expires).LocalDateTime;
            string phase=item.State=="Offen" && until<=DateTime.Now?"Abgelaufen":item.State;
            Line($"{item.Alias} • {(item.Officer?"Offizier":"Mitglied")} • {phase}");
            Hint($"Erstellt von {state?.Members.GetValueOrDefault(item.Issuer)??"ehemaligem Mitglied"} • gültig bis {until:dd.MM.yyyy HH:mm}");
            Hint(item.Companies.Count==0?"Ohne FC":string.Join(", ",item.Companies.Keys.Select(id=>rights.Catalog.GetValueOrDefault(id)??id.ToString())));
            if(phase!="Offen") continue;
            if(ImGui.Button($"Einladung kopieren##copy{item.Id}"))
                RequestInvite("copy",new {item.Id},copy:item.Id);
            ImGui.SameLine();
            if(ImGui.Button($"Widerrufen##{item.Id}")) RequestInvite("revoke",new {item.Id});
            if(copiedId==item.Id) Hint($"Einladung für {item.Alias} kopiert • nur privat weitergeben.");
        }
        ImGui.Separator();
    }
}
