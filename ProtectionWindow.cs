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
    private readonly LocalRound localRound=new();

    private void InventoryReserve()
    {
        if(ImGui.SliderInt("Freie Plätze vor Pultöffnung",ref config.MinimumFreeSlots,1,140))
        {
            config.MinimumFreeSlots=Math.Clamp(config.MinimumFreeSlots,1,140);
            SaveSafety();
        }
        Hint("Nur ein Auftrag pro Plugin. Gleichzeitige Starts auf anderen Rechnern werden nicht gesperrt.");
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

    private bool CurrentRound()=>trip!=null && service!=null && localRound.Matches(trip.Fc) &&
        state is { Rights.Secured:true } && state.Team.ContainsKey(trip.Fc);

    private void CloseRound()
    {
        if(AutomationRunning || !localRound.Active || !config.UnfinishedRound) return;
        RoundSummary(!safety.Locked && safety.Running);
        localRound.End();
        if(safety.Running) safety.Finish(true);
        config.UnfinishedRound=false;
        SaveSafety();
    }
}
