using FFXIVClientStructs.FFXIV.Client.Game;

namespace SubmarineTrackerSync;

public sealed partial class Plugin
{
    // Only inspect already loaded rows on the game thread. Never open a UI to obtain data.
    private static unsafe Group? ReadWorkshopFleet()
    {
        var housing=HousingManager.Instance();
        if(housing==null || !housing->IsInWorkshop() || housing->WorkshopTerritory==null) return null;
        var rows=housing->WorkshopTerritory->Submersible.Data;
        var boats=new List<Boat>(4);
        var names=new Dictionary<uint,string>();
        for(int i=0;i<rows.Length;i++)
        {
            ref var row=ref rows[i];
            if(row.RegisterTime==0) continue;
            var name=row.NameString;
            if(string.IsNullOrWhiteSpace(name)) continue;
            if(!names.TryAdd(row.RegisterTime,name))
                throw new VesselConflict("Werkstatt • doppelte Bootsregistrierung.");
            boats.Add(new(row.RegisterTime,row.RankId,row.ReturnTime));
        }
        return boats.Count==0?null:new Group(0,boats.ToArray(),names);
    }
}
