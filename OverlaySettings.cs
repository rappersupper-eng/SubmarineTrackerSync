using Dalamud.Bindings.ImGui;
using System.Numerics;
using Dalamud.Plugin.Services;

namespace SubmarineTrackerSync;

public partial class Config
{
    public float TextScale=1f, BackgroundAlpha=.94f;
    public Vector4 ReadyColor=new(.38f,.94f,.55f,1f), SailingColor=new(1f,.8f,.48f,1f);
    public bool ShowRank=true,ShowCondition=true,ShowPickup=true,ShowNotes=true;
    public bool ChatReturn,ChatPickup,ChatNotes;
}

public sealed partial class Plugin
{
    private readonly IChatGui chat;
    private readonly FleetEvents events=new();
    private bool resetBounds;

    private void OverlaySettings()
    {
        PinControl();
        if (ImGui.Checkbox("Beim Spielstart nach dem ersten Sync öffnen",ref config.AutoOpenOnStartup))
            pi.SavePluginConfig(config);
        Hint("Einmalig nach dem ersten erfolgreichen Abgleich, auch ohne abholbereite Boote.");
        if (ImGui.Checkbox("Bei Rückkehr öffnen",ref config.AutoOpenOnReturn)) pi.SavePluginConfig(config);
        Hint("Nach einem Inhalt öffnet sich das Overlay beim nächsten vollständigen Abgleich, wenn ein neu zurückgekehrtes Boot noch abholbereit ist.");
        if (ImGui.Button(overlay?"Overlay ausblenden":"Overlay einblenden")) overlay=!overlay;
        ImGui.Separator();
        Heading("Darstellung");
        Hint("Im Overlay kannst du mit „Nur bereit“ die Liste vorübergehend auf abholbereite Gilden begrenzen.");
        {
            var changed=ImGui.SliderFloat("Schriftgröße",ref config.TextScale,.75f,1.6f,"%.2f");
            changed|=ImGui.SliderFloat("Hintergrunddeckkraft",ref config.BackgroundAlpha,0f,1f,"%.2f");
            changed|=ImGui.ColorEdit4("Zurück",ref config.ReadyColor);
            changed|=ImGui.ColorEdit4("Unterwegs",ref config.SailingColor);
            changed|=ImGui.Checkbox("Bootsname",ref config.ShowName);
            changed|=ImGui.Checkbox("Fortschritt",ref config.ShowProgress);
            changed|=ImGui.Checkbox("Rückkehrzeit",ref config.ShowTime);
            changed|=ImGui.Checkbox("Level",ref config.ShowRank);
            changed|=ImGui.Checkbox("Haltbarkeit",ref config.ShowCondition);
            changed|=ImGui.Checkbox("Letzter Abholer",ref config.ShowPickup);
            changed|=ImGui.Checkbox("Teamnotizen",ref config.ShowNotes);
            ImGui.TextUnformatted("Zum Verschieben und Vergrößern zuerst die Fixierung lösen.");
            if (ImGui.Button("Position und Größe zurücksetzen")) { resetBounds=true; overlay=true; }
            if (changed) pi.SavePluginConfig(config);
        }
    }

    private void Notifications()
    {
        Line("Diese Hinweise erscheinen nur in deinem Chat.");

        {
            var changed=ImGui.Checkbox("Material unter Mindestbestand",ref config.MaterialChat);
            changed|=ImGui.Checkbox("Rückkehr",ref config.ChatReturn);
            changed|=ImGui.Checkbox("Abholung durch andere",ref config.ChatPickup);
            changed|=ImGui.Checkbox("Neue oder geänderte Notizen anderer",ref config.ChatNotes);
            if (changed) pi.SavePluginConfig(config);
        }
    }

    private void NotifyFleet(Service.Snapshot snapshot,long utc)
    {
        if (snapshot.Pending || snapshot.Incomplete) { events.Reset(); return; }
        foreach (var item in events.Observe(snapshot.Team,snapshot.Notes,snapshot.Members,MyId,utc))
        {
            var enabled=item.Type switch
            {
                EventType.Return=>config.ChatReturn,
                EventType.Pickup=>config.ChatPickup,
                _=>config.ChatNotes
            };
            if (enabled) chat.Print("[U-Boote] "+item.Message);
        }
    }
}
