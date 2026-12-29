using System.Diagnostics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    private readonly CallbackMeter tickMeter=new(),drawMeter=new();
    private readonly LoadAlarm highLoad=new();
    private readonly Dictionary<(ulong Fc,ulong Cid,SafetyFault Reason),int> faults=new();
    private long sampleAt,lastAlert=-120000;
    private double? previousCpu;
    private double cpuPercent=-1,memoryPercent=-1;
    private NetworkSample network;
    private ulong measuredFc,measuredCharacter;

    private void CountFault(SafetyFault reason)
    {
        var key=(measuredFc,measuredCharacter,reason);
        if(faults.Count>=256 && !faults.ContainsKey(key)) faults.Remove(faults.Keys.First());
        faults[key]=faults.GetValueOrDefault(key)+1;
    }

    private void UpdateMetrics(long now)
    {
        if(now-sampleAt<2000) return;
        long elapsed=now-sampleAt;
        sampleAt=now;
        tickMeter.Close();
        drawMeter.Close();
        network=service?.Pacing.Network.Read(now)??default;
        try
        {
            using var process=Process.GetCurrentProcess();
            double cpu=process.TotalProcessorTime.TotalMilliseconds;
            cpuPercent=previousCpu.HasValue?Math.Clamp(100*(cpu-previousCpu.Value)/elapsed/Environment.ProcessorCount,0,100):-1;
            previousCpu=cpu;
            var gc=GC.GetGCMemoryInfo();
            memoryPercent=gc.TotalAvailableMemoryBytes>0 && gc.MemoryLoadBytes>0
                ?100.0*gc.MemoryLoadBytes/gc.TotalAvailableMemoryBytes:-1;
        }
        catch(Exception) { cpuPercent=memoryPercent=-1; previousCpu=null; }
        if(highLoad.Update(cpuPercent,memoryPercent,tickMeter.AverageMs+drawMeter.AverageMs) &&
           now-lastAlert>=120000 && active && client.IsLoggedIn)
        {
            lastAlert=now;
            chat.Print("[Submarine Tracker] Hohe Last über mehrere Messungen. Unter /sm → Diagnose prüfen.");
        }
    }

    private void DrawDiagnostics()
    {
        static string Percent(double n)=>n<0?"unbekannt":$"{n:F1} %";
        if(highLoad.Active) Tint(new(1,.62f,.22f,1),"Hohe Last • CPU, Speicher oder Plugin-Laufzeit prüfen");
        Heading("Gildenbuffs");
        Hint(buffDiagnostic);
        Hint(buffLastWindow);
        Hint(buffTransfer);
        var buffLog=buffHistory.Entries;
        if(buffOwner!=null && buffState is {Enabled:true} && buffSchedule.Due>0)
            Hint($"Nächste Prüfung in {Math.Max(0,(buffSchedule.Due-Environment.TickCount64+999)/1000)} s");
        if(buffLog.Length>0 && ImGui.CollapsingHeader("Gildenbuff-Verlauf dieser Sitzung"))
            foreach(var entry in buffLog) Hint(entry);
        Heading("Lokale Leistung");
        Line($"Update • Ø {tickMeter.AverageMs:F3} ms • Spitze {tickMeter.MaxMs:F3} ms");
        Line($"Darstellung • Ø {drawMeter.AverageMs:F3} ms • Spitze {drawMeter.MaxMs:F3} ms");
        Line($"Spielprozess CPU {Percent(cpuPercent)} • Speicherlast laut .NET {Percent(memoryPercent)}");
        Hint("Messfenster ca. 2 Sekunden. Speicherstand der letzten Speicherbereinigung. Die CPU umfasst das gesamte Spiel.");
        Heading("Teamserver • letzte 60 Sekunden");
        Line($"{network.Requests} Anfragen • {network.Replies} Antworten • {network.Errors} HTTP- oder Verbindungsfehler");
        if(network.Replies>0) Line($"Ø Antwortzeit {network.AverageMs:F1} ms");
        var pacing=service?.Pacing;
        long remaining=pacing?.BlockedFor(Environment.TickCount64)??0;
        Line($"Fest +{(config.GentleMode?config.GentleDelayMs:0)} ms • dynamisch Server +{pacing?.ExtraMs??0} ms • Spiel +{(safety.Running?safety.ExtraMs:0)} ms");
        Line($"Sperre Teamserver {remaining} ms • nächste eigene Aktion frühestens in {(safety.Running?safety.Delay(Environment.TickCount64):0)} ms");
        Heading("Automatisierungsfehler dieser Sitzung");
        if(faults.Count==0) Hint("Keine aufgezeichneten Fehler.");
        foreach(var (key,count) in faults)
        {
            if(state?.Team.GetValueOrDefault(key.Fc) is not {} group) continue;
            Line($"{Label(key.Fc,group)} • Charakter {key.Cid} • {FaultLabel(key.Reason)} • {count}×");
        }
        if(ImGui.Button("Statistik zurücksetzen")) faults.Clear();
        if(ImGui.Button("Anonymisierte Diagnose kopieren"))
        {
            var report=new
            {
                Version=VersionLabel,AtUtc=DateTimeOffset.UtcNow,Update=tickMeter,Draw=drawMeter,
                CpuPercent=cpuPercent,MemoryPercent=memoryPercent,Network=network,
                Gildenbuffs=new { Status=buffDiagnostic, Fenster=buffLastWindow, Server=buffTransfer, Verlauf=buffLog },
                ServerDelayMs=pacing?.DelayMs??0,ServerHoldMs=remaining,
                GameDelayMs=safety.Running?safety.ExtraMs+safety.FixedMs:0,
                Faults=faults.GroupBy(x=>x.Key.Reason).ToDictionary(x=>FaultLabel(x.Key),x=>x.Sum(p=>p.Value))
            };
            ImGui.SetClipboardText(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        }
        Hint("JSON in der Zwischenablage • nur Messwerte, Zeit, Version und Fehleranzahl je Kategorie. Enthält lokale Gildenbuff-Diagnose ohne Spieltexte, Namen oder Schlüssel.");
    }
    private static string FaultLabel(SafetyFault reason)=>reason==SafetyFault.Zeitlimit?"Zeitlimit":reason.ToString();
}
