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

    private void InventoryReserve()
    {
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
                bool taken=LeaseWindow.OccupiedBeforeStart(status,w.Deadline,safety.Count);
                CancelTrip(taken?"Gilde belegt. Nach Abbruch kann die letzte Reservierung bis zu 150 s gelten. Danach erneut starten.":
                    status=="busy"?"Gildenfreigabe verloren.":"Reservierung fehlgeschlagen. Verbindung, Rechte und Migration 007 prüfen.",
                    manual:taken,fault:SafetyFault.Reservierung);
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
        if(r!=null && service!=null && r.Window.Valid(Environment.TickCount64) && r.Window.CanRelease(completed))
        {
            _=service.Lease("lease_finish",r.Fc,r.Ticket);
            if(!completed) safety.Note("Keine ausstehende Aktion • Freigabe der eigenen Reservierung angefordert");
        }
        // After dispatch another plugin may still be active. Only release unused, settled or completed leases.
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
