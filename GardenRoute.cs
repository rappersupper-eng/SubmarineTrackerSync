using System.Numerics;

namespace SubmarineTrackerSync;

// Bounded local fallback for yards lacking a connected navigation mesh.
// Each probe is a local collision query. Only bends and the endpoint go to the path follower.
internal static class GardenRoute
{
    internal static List<Vector3>? Plan(Vector3 start,Vector3 door,Func<Vector3,float?> floor,
        Func<Vector3,Vector3,bool> clear,out string reason)
    {
        reason="Ungültige Koordinaten";
        if(!HouseApproach.Valid(start) || !HouseApproach.Valid(door)) return null;
        var rise=MathF.Abs(start.Y-door.Y);
        if(rise>4) { reason=$"Höhenunterschied {rise:F1} m über 4 m"; return null; }
        var range=Vector3.Distance(start,door);
        if(range>22) { reason=$"Entfernung {range:F1} m über 22 m"; return null; }
        Vector3 flat=new(door.X-start.X,0,door.Z-start.Z);
        if(flat.Length()<3.5f) { reason=$"Horizontal nur {flat.Length():F1} m • Höhe {rise:F1} m prüfen"; return null; }
        var forward=Vector3.Normalize(flat);
        Vector3 side=new(-forward.Z,0,forward.X);
        var end=door-forward*2.15f;
        // Try the straight approach and two bends first. A blocked landing needs
        // a different endpoint, not just another angle towards the same obstacle.
        foreach(var (offset,landing) in new (float,float)[]{(0,0),(3,0),(-3,0),(0,1.55f),(0,-1.55f)})
        {
            var point=start;
            var route=new List<Vector3>(2);
            if(offset!=0 && !Segment(ref point,Vector3.Lerp(start,end,0.5f)+side*offset,floor,clear,route,out reason)) continue;
            if(!Segment(ref point,end+side*landing,floor,clear,route,out reason)) continue;
            if(PanelReach.Close(Vector3.Distance(point,door))) return route;
            reason="Höhenunterschied zur Haustür zu groß";
        }
        return null;
    }

    // Never use the vertical coordinate of a distant housing marker for walking.
    internal static List<Vector3>? FirstLeg(Vector3 start,Vector3 door,Func<Vector3,float?> floor,
        Func<Vector3,Vector3,bool> clear,out string reason)
    {
        reason="Außerhalb des geprüften Zwischenbereichs";
        if(!HouseApproach.Valid(start) || !HouseApproach.Valid(door)) return null;
        float range=HouseApproach.Horizontal(start,door);
        if(range<=HouseApproach.LocalRadius || range>38) return null;
        var toward=door-start;
        toward.Y=0;
        var end=start+toward*(MathF.Min(18,range-12)/range);
        var path=new List<Vector3>(1);
        var point=start;
        if(!Segment(ref point,end,floor,clear,path,out reason)) return null;
        if(MathF.Abs(point.Y-start.Y)>4) { reason="Höhenunterschied der Teilstrecke über 4 m"; return null; }
        return path;
    }

    private static bool Segment(ref Vector3 point,Vector3 to,Func<Vector3,float?> floor,
        Func<Vector3,Vector3,bool> clear,List<Vector3> route,out string reason)
    {
        var from=point;
        var direction=to-from;
        direction.Y=0;
        if(direction.LengthSquared()<0.0001f) { reason="Wegpunkt zu nah"; return false; }
        var side=Vector3.Normalize(new Vector3(-direction.Z,0,direction.X));
        var count=(int)MathF.Ceiling(Vector3.Distance(from,to)/0.75f);
        for(int i=1;i<=count;i++)
        {
            var next=Vector3.Lerp(from,to,(float)i/count);
            next.Y=point.Y;
            if(floor(next) is not {} y || !float.IsFinite(y) || MathF.Abs(y-point.Y)>0.55f)
            { reason="Boden unterbrochen oder Stufe zu hoch"; return false; }
            next.Y=y;
            var lift=Vector3.UnitY*0.65f;
            var width=side*0.28f;
            if(!clear(point+lift,next+lift) || !clear(point+lift+width,next+lift+width) ||
               !clear(point+lift-width,next+lift-width) || !clear(point+2*lift,next+2*lift))
            { reason="Hindernis auf dem Gartenweg"; return false; }
            point=next;
        }
        route.Add(point);
        reason="";
        return true;
    }
}
