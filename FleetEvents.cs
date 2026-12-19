namespace SubmarineTrackerSync;

internal record Pickup(long At,string By,string Member);
internal record Group(int Rev, Boat[] Boats, Dictionary<uint,string>? Labels=null, Dictionary<uint,Pickup>? Pickups=null,
    Dictionary<uint,int>? Condition=null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal Dictionary<uint,int?[]>? Components {get;init;}
}

internal static class Durability
{
    internal static int? Lowest(params long?[] parts) =>
        parts.Length==4 && parts.All(p=>p is >=0 and <=30000) ? (int?)parts.Min() : null;

    internal static string Display(int? raw) =>
        raw is >=0 and <=30000 ? $"{raw.Value/300.0:0.##} %" : "unbekannt";

    internal static bool Changed(int? previous,int? local,int? remote) =>
        local.HasValue && local!=remote && (!remote.HasValue || (previous.HasValue && previous!=local));
}

internal enum EventType { Return, Pickup, Note }
internal record FleetEvent(EventType Type,string Message);

internal sealed class FleetEvents
{
    private Dictionary<ulong,Group>? previous;
    private Dictionary<string,string> notes=new();
    private long observed;

    internal void Reset()
    {
        previous=null;
        notes=new();
        observed=0;
    }

    internal List<FleetEvent> Observe(Dictionary<ulong,Group> fleet,Dictionary<string,string> nextNotes,
        Dictionary<string,string> members,string me,long now)
    {
        List<FleetEvent> events=new();
        if (previous!=null)
        {
            foreach (var (fc,group) in fleet)
            {
                if (!previous.TryGetValue(fc,out var old)) continue;
                foreach (var boat in group.Boats)
                {
                    var before=old.Boats.FirstOrDefault(b=>b.Id==boat.Id);
                    if (before==null) continue;
                    var label=(group.Labels?.GetValueOrDefault(0u)??$"FC {fc}")+" • "+
                        (group.Labels?.GetValueOrDefault(boat.Id)??$"Boot {boat.Id}");
                    var pickup=group.Pickups?.GetValueOrDefault(boat.Id);
                    if (boat.Return==before.Return && boat.Return>observed && boat.Return<=now && !boat.Collected(pickup?.At))
                        events.Add(new(EventType.Return,label+" ist zurück."));
                    if (pickup!=null && pickup.Member!=me && pickup.At>(old.Pickups?.GetValueOrDefault(boat.Id)?.At??0))
                        events.Add(new(EventType.Pickup,label+" abgeholt von "+(members.GetValueOrDefault(pickup.Member)??pickup.By)+"."));
                }
            }
            foreach (var (id,note) in nextNotes)
                if (id!=me && note!=notes.GetValueOrDefault(id))
                    events.Add(new(EventType.Note,$"Notiz von {members.GetValueOrDefault(id)??"Teammitglied"}: {note}"));
        }
        observed=Math.Max(observed,now);
        previous=fleet;
        notes=nextNotes;
        return events;
    }
}
