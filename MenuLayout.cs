namespace SubmarineTrackerSync;

// Keep the Page values stable. Saved configurations use their numeric IDs.
internal enum AutomationSection { Setup, Guilds, Safety, History }
internal static class MenuLayout
{
    internal static readonly (string Title,Page[] Items)[] Groups=
    [
        ("FLOTTE",[Page.Home,Page.Boats,Page.Automation,Page.Statistics]),
        ("GILDE",[Page.Storage,Page.Pay,Page.Team,Page.Admin]),
        ("SYSTEM",[Page.Overlay,Page.Alerts,Page.Plugins,Page.Settings,Page.Diagnostics])
    ];
    internal static readonly string[] Titles=["Übersicht","U-Boote","Lager","Abrechnung","Team","Verwaltung",
        "Overlay","Benachrichtigungen","Einstellungen","Automatisierung","Flottenanalyse","Diagnose","Plugin-Verwaltung"];
    internal static readonly string[] Sections=["Einrichtung","Gilden","Sicherheit","Verlauf"];
    internal static bool Visible(Page target,bool admin,bool automation=true)=>
        (target!=Page.Admin || admin) && (target!=Page.Automation || automation);
    internal static Page Allowed(Page target,bool automation)=>target==Page.Automation && !automation?Page.Settings:target;
    internal static bool Compact(float width,float height,float rail)=>width-rail<39 || height<36;
    internal static bool Matches(Page target,string filter)
    {
        if(string.IsNullOrWhiteSpace(filter) || Titles[(int)target].Contains(filter,StringComparison.OrdinalIgnoreCase)) return true;
        string keywords=target switch
        {
            Page.Home=>"Start Dashboard Flotte",
            Page.Boats=>"Rückkehr Boote Timer",
            Page.Automation=>"sauto AutoRetainer Lifestream MappingTheRealm Mapping the Realm MTR Charakter Truhe Einlagerung Sicherheit Schonmodus Notstopp Simulation",
            Page.Statistics=>"Ertrag Routen Gil Reparatur Statistik",
            Page.Storage=>"slager Bestand Material Truhe",
            Page.Pay=>"spay Auszahlung Verkauf",
            Page.Team=>"sn Mitglieder Notizen",
            Page.Admin=>"sadmin Rechte Rollen",
            Page.Overlay=>"sus stteam Anzeige Größe Farben",
            Page.Alerts=>"Chat Meldungen Warnungen",
            Page.Plugins=>"SubmarineTracker Submarine Tracker AutoRetainer Lifestream MappingTheRealm Mapping the Realm MTR Schnellinstallation Installieren Repository Quellen Abhängigkeiten",
            Page.Settings=>"Verbindung Einladung Synchronisierung Server Akzentfarbe",
            Page.Diagnostics=>"Last Leistung Performance Fehler",
            _=>""
        };
        return keywords.Contains(filter,StringComparison.OrdinalIgnoreCase);
    }
}

// Follow the installer only while the guided page is still open.
internal sealed class TeamSetup
{
    internal bool Waiting { get; private set; }
    internal void Cancel()=>Waiting=false;
    internal Page Begin(bool active,bool needsSetup,Page current)
    {
        Waiting=needsSetup && !active;
        return Waiting?Page.Plugins:needsSetup?Page.Settings:current;
    }
    internal bool Continue(bool active,bool needsSetup,bool open,Page current)
    {
        if (!open || current!=Page.Plugins || !needsSetup) Waiting=false;
        if (!Waiting || !active) return false;
        Waiting=false;
        return true;
    }
}
