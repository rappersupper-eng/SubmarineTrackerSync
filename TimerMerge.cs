namespace SubmarineTrackerSync;

internal record Boat(uint Id, ushort Rank, uint Return)
{
    internal bool Collected(long? pickup) => Return>0 && pickup.HasValue && pickup.Value >= Return;
}

internal static class TimerMerge
{
    // FC and registration ID identify a boat. Never compare across slots or teams.
    internal static Boat[] Highest(Boat[] remote,Boat[] local)
    {
        var merged=remote.ToList();
        foreach (var b in local)
        {
            var i=merged.FindIndex(x=>x.Id==b.Id);
            if (i<0)
            {
                if (merged.Count<4) merged.Add(b);
                continue;
            }
            var old=merged[i];
            merged[i]=old with { Return=Math.Max(old.Return,b.Return), Rank=Math.Max(old.Rank,b.Rank) };
        }
        return merged.ToArray();
    }
}
