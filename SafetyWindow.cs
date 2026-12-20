using Dalamud.Bindings.ImGui;
using System.Numerics;

namespace SubmarineTrackerSync;

public partial class Config
{
    public bool AutomationLocked;
    public bool GentleMode=true;
    public int GentleDelayMs=ServerPacing.DefaultMs;
    public int GentleIntervalMs;
    public int ActionSeconds=2, RoundLimit=300;
}

public sealed partial class Plugin
{
    private readonly AutomationSafety safety=new();
    private bool safetySaveFailed;

    private void SaveSafety()
    {
        config.AutomationLocked=safety.Locked;
        try { pi.SavePluginConfig(config); safetySaveFailed=false; }
        catch { safetySaveFailed=true; }
    }

    private void EmergencyStop()
    {
        safety.Lock("Notstopp aktiv. Neue Aufträge gesperrt.");
        CancelTrip("Notstopp. Folgeaufträge verworfen.");
        chat.Print("[Automatisierung] Notstopp aktiv. Laufende AutoRetainer-Aktionen dort stoppen.");
    }

    private void SafetyTick(long now)
    {
        if(!AutomationRunning) return;
        if(!safety.Monitor(now,health.Failures,health.Age(now),config.PollSeconds))
        {
            CancelTrip(safety.Locked?safety.Reason:"Abgleich fehlgeschlagen oder veraltet.");
            return;
        }
        if(!CurrentRound()) { CancelTrip("Lokaler Auftrag oder Teamzugriff geändert."); return; }
        WorkshopTick(now);
        // Keep longer travel holds intact, but wake at the end of a short safety delay.
        long wait=safety.Delay(now);
        if(wait>0 && wait<250 && nextTravelCheck==now+250) nextTravelCheck=now+wait;
        CloseRound();
    }

    private bool Permit(AutomationAction action,bool fromTitle=false)
    {
        long now=Environment.TickCount64;
        bool fresh=health.State(now,config.PollSeconds)==SyncState.Connected &&
            !arrivals.Pending && (fromTitle ? action==AutomationAction.Wechsel && !client.IsLoggedIn && travelRead.Ready : !preLoginJob) && active && !connecting && !leaving;
        if(!CurrentRound())
        { CancelTrip("Lokaler Auftrag oder Teamzugriff geändert."); return false; }
        if(trip?.Visit!=null && !WorkshopVisit.Allows(action))
        { CancelTrip("Wegtest blockiert eine unzulässige Aktion."); return false; }
        var verdict=safety.Reserve(now,action,fresh);
        if(verdict==SafetyDecision.Block) CancelTrip(safety.Reason);
        return verdict==SafetyDecision.Allow;
    }

    private void DrawSafety()
    {
        if(!safety.Locked)
        {
            ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.73f,.12f,.12f,1f));
            var stop=ImGui.Button("NOTSTOPP • weitere Starts sperren##emergency");
            ImGui.PopStyleColor();
            if(stop) { EmergencyStop(); return; }
        }
        else
        {
            Line("Automatisierung gesperrt");
            Hint(safety.Reason);
            Hint("Vor der Freigabe AutoRetainer, Bewegung und offene Transfers prüfen.");
            if(!AutomationRunning && ImGui.Button("Geprüft • manuell entsperren"))
            {
                safety.Unlock();
                config.UnfinishedRound=false;
                SaveSafety();
                travelNotice="Freigegeben. Keine automatische Fortsetzung.";
            }
        }
        if(safetySaveFailed)
        {
            Hint("Einstellungen nicht gespeichert. Sperrstatus gilt vorerst nur in dieser Sitzung.");
            if(ImGui.Button("Speichern erneut versuchen")) SaveSafety();
        }
    }

    private void SafetySettings()
    {
        Heading("Sicherheitssteuerung und Diagnose");
        Hint("Eigene Aktionen pro Runde, nur für die gewählte FC. Zusatzplugins steuern ihre internen Aktionen selbst.");
        InventoryReserve();
        ImGui.Separator();
        if(!AutomationRunning)
        {
            if(ImGui.Checkbox("Server-Schonmodus",ref config.GentleMode)) SaveSafety();
            if(config.GentleMode && ImGui.SliderInt("Fester Zuschlag (ms)",ref config.GentleDelayMs,ServerPacing.MinMs,ServerPacing.MaxMs))
            {
                config.GentleDelayMs=ServerPacing.Fixed(true,config.GentleDelayMs);
                SaveSafety();
            }
            if(config.GentleMode)
            {
                int intervalMs=AutomationSafety.IntervalMs(config.ActionSeconds,true,config.GentleIntervalMs);
                if(ImGui.SliderInt("Mindestabstand (ms)",ref intervalMs,AutomationSafety.MinGentleIntervalMs,AutomationSafety.MaxSeconds*1000))
                {
                    config.GentleIntervalMs=intervalMs=Math.Clamp(intervalMs,AutomationSafety.MinGentleIntervalMs,AutomationSafety.MaxSeconds*1000);
                    SaveSafety();
                }
                Hint($"Spielaktionen ab {intervalMs+ServerPacing.Fixed(true,config.GentleDelayMs)} ms inkl. Zuschlag • bei langsamer Antwort länger.");
            }
            else if(ImGui.SliderInt("Mindestabstand (Sek.)",ref config.ActionSeconds,AutomationSafety.MinSeconds,AutomationSafety.MaxSeconds))
            {
                config.ActionSeconds=Math.Clamp(config.ActionSeconds,AutomationSafety.MinSeconds,AutomationSafety.MaxSeconds);
                SaveSafety();
            }
            Hint("Nach Wegsuche und Zielwahl gelten 250 ms plus Schonmodus. Für Bewegung und Spielaktionen gilt der eingestellte Abstand.");
            if(ImGui.SliderInt("Aktionen pro Runde",ref config.RoundLimit,1,AutomationSafety.MaxActions))
            {
                config.RoundLimit=Math.Clamp(config.RoundLimit,1,AutomationSafety.MaxActions);
                SaveSafety();
            }
        }
        if(config.GentleMode)
        {
            Line($"Schonmodus • fest +{config.GentleDelayMs} ms • Spielaktionen dynamisch +{(safety.Running?safety.ExtraMs:0)} ms");
            if(service is {} worker)
                Hint($"Teamserver • letzte Antwort {worker.Pacing.LastMs} ms • dynamisch +{worker.Pacing.ExtraMs} ms");
            Hint("Langsame Antworten verlängern die Pause. Schnelle Antworten bauen den Zuschlag ab. Notstopp bleibt sofort möglich.");
        }
        if(service?.Pacing.BlockedFor(Environment.TickCount64) is long remaining && remaining>0)
            Hint($"Teamserver fordert Pause an • noch {(remaining+999)/1000} s");
        Line($"Fehlgeschlagene Runden in Folge: {safety.Failures}/{AutomationSafety.MaxFailures}");
        if(ImGui.Button("Ereignisse ansehen")) section=AutomationSection.History;
    }

    private void DrawSafetyLog()
    {
        Heading("Sicherheitsprotokoll");
        Hint("Letzte 100 Ereignisse dieser Sitzung. Keine automatische Übermittlung.");
        if(ImGui.Button("Diagnose kopieren"))
            ImGui.SetClipboardText(string.Join(Environment.NewLine,safety.History));
        ImGui.SameLine();
        if(ImGui.Button("Protokoll leeren")) safety.Clear();
        foreach(var entry in safety.History.Reverse()) Hint(entry.ToString());
    }
}
