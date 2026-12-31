namespace SubmarineTrackerSync;

internal enum LinkState { Missing, Disabled, Installed, Unknown, Unavailable, Waiting, Busy, Ready }
internal sealed record LinkCheck(string Name, LinkState State, string Detail);
internal sealed record AutomationReport(LinkCheck[] Links, bool Registered)
{
    internal bool Ready => Links.All(x=>x.State==LinkState.Ready) && Registered;
}

// No command channel. Each provider can be installed, disabled or reloaded independently.
internal interface IAutomationRead
{
    bool? Loaded(string plugin);
    bool Flag(string channel);
    bool NavigationAvailable();
    bool GroundReady();
    List<ulong> RegisteredCharacters();
}

internal enum PluginShortcut { None, Install, Manage }
internal sealed record PluginSource(string Name,string? Repository)
{
    internal string SearchName=>Name=="SubmarineTracker"?"Submarine Tracker":Name;
    internal static readonly PluginSource[] All=[
        new("SubmarineTracker",null),
        new("AutoRetainer","https://love.puni.sh/ment.json"),
        new("Lifestream","https://github.com/NightmareXIV/MyDalamudPlugins/raw/main/pluginmaster.json"),
        new("MappingTheRealm","https://love.puni.sh/ment.json")
    ];

    internal static PluginShortcut Shortcut(LinkState state)=>state switch
    {
        LinkState.Missing=>PluginShortcut.Install,
        LinkState.Disabled or LinkState.Unavailable=>PluginShortcut.Manage,
        _=>PluginShortcut.None
    };
}

internal static class AutomationChecks
{
    internal const string Characters="AutoRetainer.GetRegisteredCIDs";
    internal static AutomationReport Read(IAutomationRead source,ulong character,bool checkIpc=true)
    {
        bool registered=false;
        LinkCheck Probe(string name,Func<LinkCheck> read)
        {
            bool? loaded;
            try { loaded=source.Loaded(name); }
            catch (Exception) { return new(name,LinkState.Unknown,"Installationsstatus unbekannt • erneut prüfen"); }
            if (loaded==null) return new(name,LinkState.Missing,"Nicht installiert");
            if (!loaded.Value) return new(name,LinkState.Disabled,"Installiert • nicht geladen");
            if (!checkIpc) return new(name,LinkState.Installed,"Installiert und geladen");
            if (character==0 && name!="SubmarineTracker") return new(name,LinkState.Waiting,"Installiert • auf Anmeldung warten");
            try { return read(); }
            catch (Exception)
            {
                return new(name,LinkState.Unavailable,"Schnittstelle nicht verfügbar • Version und Plugin prüfen");
            }
        }
        var tracker=Probe("SubmarineTracker",()=>new("SubmarineTracker",LinkState.Ready,"Installiert und geladen"));
        var ar=Probe("AutoRetainer",()=>{
            var characters=source.RegisteredCharacters();
            bool known=characters.Contains(character);
            bool busy=source.Flag("AutoRetainer.PluginState.IsBusy");
            bool multi=source.Flag("AutoRetainer.PluginState.GetMultiModeStatus");
            registered=known;
            if (!known) return new("AutoRetainer",LinkState.Waiting,"Aktiven Charakter in AutoRetainer registrieren");
            if (multi) return new("AutoRetainer",LinkState.Busy,"MultiMode aktiv");
            if (busy) return new("AutoRetainer",LinkState.Busy,"Auftrag läuft");
            return new("AutoRetainer",LinkState.Ready,"Charakter registriert • frei");
        });
        var ls=Probe("Lifestream",()=>source.Flag("Lifestream.IsBusy")
            ? new("Lifestream",LinkState.Busy,"Reise läuft")
            : new("Lifestream",LinkState.Ready,"Reisedienst frei"));
        var nav=Probe("MappingTheRealm",()=>{
            if(!source.NavigationAvailable()) return new("MappingTheRealm",LinkState.Unavailable,"MTR-Schnittstellen fehlen • Plugin aktualisieren");
            if(source.Flag("MappingTheRealm.IsPathing") || source.Flag("MappingTheRealm.IsMoving") || source.Flag("MappingTheRealm.IsPathfinding"))
                return new("MappingTheRealm",LinkState.Busy,"Bewegung oder Wegsuche läuft");
            if(!source.GroundReady()) return new("MappingTheRealm",LinkState.Waiting,"Bodendaten für das aktuelle Gebiet werden benötigt");
            return new("MappingTheRealm",LinkState.Ready,"Bodendaten geladen • frei");
        });
        return new([tracker,ar,ls,nav],registered);
    }

    internal static string? Blocker(AutomationReport report,ulong character,ulong company,ulong assigned,
        bool online,bool duty,bool fresh,bool visible,int ready)
    {
        if (!online || character==0) return "Anmeldung abschließen.";
        if (duty) return "In einem Inhalt ist die Vorprüfung gesperrt.";
        if (!fresh) return "Aktuellen Teamstand mit aktiven FC-Rechten laden.";
        if (company==0) return "Aktive FC konnte nicht ermittelt werden.";
        if (!visible) return "Keine Teamfreigabe für diese FC.";
        if (!report.Ready) return "Die markierten Schnittstellen prüfen.";
        if (assigned==0) return "Aktuellen Charakter für diese FC zuordnen.";
        if (assigned!=character) return "Ein anderer Charakter ist für diese FC zugeordnet.";
        if (ready==0) return "Kein Boot dieser FC ist abholbereit.";
        return null;
    }
}

// A route may be queued before MTR starts walking. Wait for its task and
// the caller-scoped stop to settle before interacting with a game object.
internal enum WalkDecision { Wait, Stop, Arrived, Failed, Foreign }
internal static class MtrWalk
{
    internal static WalkDecision Evaluate(Task movement,Task? stop,bool active,bool owned,bool close)
    {
        if(active && !owned) return WalkDecision.Foreign;
        if(stop is { IsFaulted:true } or { IsCanceled:true } || movement.IsFaulted ||
            movement.IsCanceled && stop==null) return WalkDecision.Failed;
        if(stop is { IsCompleted:false }) return WalkDecision.Wait;
        if(!movement.IsCompleted || active)
            return close && owned && stop==null ? WalkDecision.Stop : WalkDecision.Wait;
        return WalkDecision.Arrived;
    }
}
