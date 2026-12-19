using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public partial class Config
{
    public int MinimumFreeSlots=5;
    public bool UnfinishedRound;
}

public sealed partial class Plugin
{
    private bool simulate;
    private readonly List<string> preview=new();
    private sealed class Reservation(ulong fc)
    {
        internal readonly ulong Fc=fc;
        internal readonly string Ticket=Guid.NewGuid().ToString("N");
        internal readonly LeaseWindow Window=new();
        internal Task<string>? Pending;
        internal long Sent;
    }
    private Reservation? reservation;

    private void Preview(ulong fc,ulong cid,bool vessels,bool deposit)
    {
        preview.Clear();
        if(state==null) return;
        var queue=new DepositQueue();
        queue.Start(fc,deposit && allReady,state.Team,config.AutomationCharacters,config.ChestRules,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        ulong current=automationPlayer.ContentId;
        do
        {
            if(!state.Team.TryGetValue(fc,out var g) || !RouteAllowed(fc,cid))
            { preview.Add($"FC {fc} • Freigabe fehlt"); continue; }
            preview.Add($"{Label(fc,g)} • {Voyages.Ready(g,DateTimeOffset.UtcNow.ToUnixTimeSeconds())} bereit • "+
                (current==cid?"aktueller Charakter":"Charakterwechsel")+" → Gildenhaus → Werkstatt");
            if(vessels) preview.Add($"Mindestens {config.MinimumFreeSlots} freie Plätze prüfen → Pult → AutoRetainer prüfen lassen, reparieren und entsenden");
            if(deposit && config.ChestRules.TryGetValue(fc,out var rules))
            {
                preview.Add(rules.OnlyNew?"Truhe • nur Zuwachs seit Pultöffnung":"Truhe • auch vorhandene Beute");
                foreach(var id in Catalog.Prices.Keys.Order())
                {
                    int tab=rules.Tab(id);
                    if(tab<0) continue;
                    var (start,end)=rules.UseRows?rules.Range(id):(0,0);
                    preview.Add(ItemName(id)+" → "+(tab==0?"Auto":$"Fach {tab}")+
                        (rules.UseRows?$" • Zeilen {start/5+1}–{end/5}":""));
                }
            }
            current=cid;
        } while(Next());
        bool Next()
        {
            if(!queue.Take(out var item)) return false;
            (fc,cid)=item;
            return true;
        }
    }

    private void DrawProtection()
    {
        if(ImGui.Checkbox("Simulation • nur Ablauf anzeigen",ref simulate))
        {
            preview.Clear();
            allReady=false;
        }
        if(simulate)
        {
            Hint("Startknöpfe erstellen nur eine Vorschau. Beute, freie Plätze, Gildensperre und Erreichbarkeit bleiben ungeprüft.");
            foreach(var line in preview) Hint(line);
        }
        if(ImGui.SliderInt("Freie Plätze vor Pultöffnung",ref config.MinimumFreeSlots,1,140))
        {
            config.MinimumFreeSlots=Math.Clamp(config.MinimumFreeSlots,1,140);
            SaveSafety();
        }
        Hint("Echte Aufträge erfordern die Team-Datenbankmigration 007. Bei Eingriff oder Stillstand neu prüfen und starten.");
    }

    private void DetectInput()
    {
        if(!AutomationRunning) return;
        if(ImGui.IsKeyDown(ImGuiKey.W) || ImGui.IsKeyDown(ImGuiKey.A) ||
           ImGui.IsKeyDown(ImGuiKey.S) || ImGui.IsKeyDown(ImGuiKey.D) ||
           ImGui.IsKeyDown(ImGuiKey.Space) || ImGui.IsKeyDown(ImGuiKey.Escape) ||
           (!ImGui.GetIO().WantCaptureMouse &&
             (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right))))
        {
            safety.Lock("Manueller Eingriff. Bewegung und Aufträge vor Neustart prüfen.");
            CancelTrip(safety.Reason);
        }
    }

    private bool CheckReservation(long now)
    {
        if(trip==null || service==null || reservation==null || reservation.Fc!=trip.Fc)
        { CancelTrip("Keine Gildenreservierung.",fault:SafetyFault.Reservierung); return false; }
        var r=reservation;
        var w=r.Window;
        if(w.Deadline!=0 && !w.Valid(now))
        { CancelTrip("Gildenreservierung abgelaufen.",fault:SafetyFault.Reservierung); return false; }
        if(r.Pending!=null && now-r.Sent>=30000)
        { CancelTrip("Keine rechtzeitige Antwort auf die Gildenreservierung.",fault:SafetyFault.Reservierung); return false; }
        if(r.Pending is {IsCompleted:true} result)
        {
            r.Pending=null;
            string status=result.GetAwaiter().GetResult();
            if(status!="ok" || !w.Accept(r.Sent,now))
            {
                CancelTrip(status=="busy"?"Gilde bereits reserviert oder Freigabe verloren.":"Reservierung fehlgeschlagen. Verbindung, Rechte und Migration 007 prüfen.",fault:SafetyFault.Reservierung);
                return false;
            }
            safety.Note("Gildenreservierung bestätigt");
        }
        if(r.Pending==null && now>=w.RenewAt)
        {
            r.Sent=now;
            r.Pending=service.Lease(w.Deadline==0?"lease_start":"lease_extend",r.Fc,r.Ticket);
        }
        return w.Valid(now);
    }

    private void EndReservation(bool completed)
    {
        var r=reservation;
        reservation=null;
        if(completed && r!=null && service!=null && r.Window.Valid(Environment.TickCount64))
            _=service.Lease("lease_finish",r.Fc,r.Ticket);
        // After cancellation another plugin can still be active. Let the server expire the lock.
    }
    private void CloseRound()
    {
        if(AutomationRunning || reservation==null || !config.UnfinishedRound) return;
        RoundSummary(!safety.Locked && safety.Running);
        EndReservation(!safety.Locked && safety.Running);
        if(safety.Running) safety.Finish(true);
        config.UnfinishedRound=false;
        SaveSafety();
    }
}
