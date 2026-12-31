using System.Numerics;

namespace SubmarineTrackerSync;

internal static class HouseApproach
{
    internal const int MaxQueries=3;
    internal const float LocalRadius=22;
    internal static PlotProximity TravelChoice(PlotProximity located,bool ownPlot,bool arrived,float horizontal)
    {
        if(located!=PlotProximity.Near || ownPlot || arrived) return located;
        if(!float.IsFinite(horizontal) || horizontal<0) return PlotProximity.Unknown;
        return horizontal>LocalRadius ? PlotProximity.Far : PlotProximity.Near;
    }
    internal static bool Valid(Vector3 p)=>float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
    internal static float Horizontal(Vector3 a,Vector3 b)=>new Vector2(a.X-b.X,a.Z-b.Z).Length();

    // The layout position belongs to the entrance effect. Keep its X/Z and use a
    // floor sample near the approach for navigation only. Never move a door object.
    internal static EstateDoor ApproachMarker(EstateDoor raw,Vector3 player,Func<Vector3,float?> floor,out string source)
    {
        source="Markierung";
        if(!Valid(player) || !Valid(raw.Position) || MathF.Abs(raw.Position.Y-player.Y)<=4 ||
           Horizontal(player,raw.Position)>LocalRadius) return raw;
        var level=raw.Position with {Y=player.Y};
        var probe=Horizontal(player,level)<3.5f ? level : Candidate(player,level,0);
        float? height=floor(probe);
        if(height is {} y && float.IsFinite(y) && MathF.Abs(y-player.Y)<=4)
        {
            source="Boden vor der Tür";
            level.Y=y;
        }
        else source="Spielerhöhe als Suchhöhe";
        return raw with {Position=level};
    }

    internal static Vector3 Candidate(Vector3 player,Vector3 door,int attempt)
    {
        Vector3 facing=new(player.X-door.X,0,player.Z-door.Z);
        facing=facing.LengthSquared()<0.01f ? Vector3.UnitX : Vector3.Normalize(facing);
        Vector3 side=new(-facing.Z,0,facing.X);
        return door+facing*1.9f+side*(attempt==0?0:attempt==1?1.65f:-1.65f);
    }
    internal static Vector3 Choose(Vector3 candidate,Vector3? projected,Vector3 door)=>
        projected is {} p && Valid(p) && Vector3.Distance(p,door)<=3.1f ? p : candidate;
    internal static string? Check(IReadOnlyList<Vector3>? points,Vector3 door)
    {
        if(points==null || points.Count==0) return "Mapping the Realm liefert keinen Weg";
        for(int i=0;i<points.Count;i++)
            if(!Valid(points[i])) return "Ungültige Koordinaten im Weg";
        float gap=Vector3.Distance(points[^1],door);
        return PanelReach.Close(gap)?null:$"Weg endet {gap:F1} m vor dem Ziel";
    }
    internal static bool Retry(bool exterior,int tries,bool stopped)=>exterior && stopped && tries<MaxQueries;
}

// Read-only projection of the character's Lifestream route. Never use a private or shared route.
internal sealed class EstatePath
{
    public ulong CID {get;set;}
    public bool IsPrivate {get;set;}=true;
    public int Ward {get;set;}=-1;
    public int Plot {get;set;}=-1;
    public int ResidentialDistrict {get;set;}
    public List<Vector3>? PathToEntrance {get;set;}
    internal bool Fits(ulong cid,uint zone,EstateDoor door,Vector3 player)
    {
        uint district=ResidentialDistrict switch { 8=>339u,2=>340u,9=>341u,111=>641u,70=>979u,_=>0u };
        if(cid==0 || CID!=cid || IsPrivate || Ward!=door.Ward || Plot!=door.Index ||
            district==0 || district!=zone || PathToEntrance is not {Count:>0 and <=256} path ||
            !HouseApproach.Valid(player) || !HouseApproach.Valid(door.Position) ||
            Vector3.Distance(player,path[0])>10 || Vector3.Distance(path[^1],door.Position)>3.5f) return false;
        foreach(var p in path)
            if(!HouseApproach.Valid(p) || Vector3.Distance(p,door.Position)>65) return false;
        return true;
    }
}
