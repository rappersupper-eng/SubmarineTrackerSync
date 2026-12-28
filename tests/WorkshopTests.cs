using SubmarineTrackerSync;

internal static class WorkshopTests
{
    internal static void Run()
    {
        static void Check(bool value,string label)
        {
            if (!value) throw new Exception("Workshop: "+label);
        }
        Check(PanelReach.Close(3.5f) && !PanelReach.Close(4.25f) && !PanelReach.Close(float.NaN),"interaction range");
        var visit=new WorkshopVisit();
        Check(WorkshopVisit.Eligible(true,false) && !WorkshopVisit.Eligible(false,false),"test without returns");
        for(int bits=0;bits<8;bits++)
            Check(WorkshopVisit.Safe((bits&1)!=0,(bits&2)!=0,(bits&4)!=0)==(bits==0),"auto activation blocked");
        Check(WorkshopVisit.Management(["Air","Subs","Cancel"],"Subs","Cancel")==1,"localized management only");
        Check(WorkshopVisit.Management(["Subs","Subs","Cancel"],"Subs","Cancel")==-1 &&
            WorkshopVisit.Management(["Boat","Return"],"Subs","Cancel")==-1,"reject unexpected menu");
        Check(WorkshopVisit.IsList(["Boot 1 - unterwegs","Ende"],"Subs",["Boot 1"]) &&
            !WorkshopVisit.IsList(["Subs","Ende"],"Subs",["Subs"]),"list identity");
        foreach(var a in new[]{AutomationAction.Werkstattpult,AutomationAction.Gildentruhe,AutomationAction.Einlagerung,
            AutomationAction.Fachwechsel,AutomationAction.TruheSchließen})
            Check(!WorkshopVisit.Allows(a),"live interaction blocked");
        bool skipped=false;
        try { visit.Advance(VisitStage.ToChest,100); } catch(InvalidOperationException) { skipped=true; }
        Check(skipped,"no skipped step");
        foreach(var stage in Enum.GetValues<VisitStage>().Skip(1))
            visit.Advance(stage,visit.After);
        Check(visit.Stage==VisitStage.Finished && !visit.Navigating,"no restart");
        Console.WriteLine("Visit OK: sailing fleet, manual menus, action restrictions, all 8 AutoRetainer states");
        var gate=new TravelReadGate();
        gate.Begin(true); gate.Request(); gate.Finish(true);
        Check(!gate.Ready,"in-flight read cannot release travel");
        gate.Begin(false); gate.Finish(true);
        Check(!gate.Ready,"inventory is not a full read");
        gate.Begin(true); gate.Finish(false);
        Check(!gate.Ready,"invalid login snapshot");
        gate.Begin(true); gate.Finish(true);
        Check(gate.Ready,"fresh read");
        gate.Request();
        Check(!gate.Ready,"recheck after login");
        var target=new TravelCharacter{CID=12,FCID=7,Name="Test Player",World="Shiva"};
        WorkshopTrip New(ulong origin=12)=>new(7,target,origin,0);
        var at=new TravelState(12,7,128,false,false,false,true,true,true,false);
        {
            var identityTrip=New();
            Check(identityTrip.IdentityError(12,0,12,7)==null && identityTrip.IdentityError(12,7,12,7)==null,"live FC confirms missing offline FC");
            Check(identityTrip.IdentityError(12,9,12,7)!=null && identityTrip.IdentityError(12,0,12,9)!=null &&
                identityTrip.IdentityError(12,7,12,0)!=null && identityTrip.IdentityError(11,0,12,7)!=null &&
                identityTrip.IdentityError(12,0,11,7)!=null,"reject conflicting IDs and unavailable live FC");
            var yardFrame=at with {Zone=340,Plot=PlotProximity.Near};
            var houseFrame=at with {Zone=343,Inside=true};
            foreach(var (frame,step) in new[]{(yardFrame,TravelStep.FrontDoor),(houseFrame,TravelStep.Entrance)})
            {
                var delayed=New();
                Check(delayed.Tick(1,frame)==step,"local route");
                delayed.WaitForEstate(1,"Daten fehlen",step,frame.Zone);
                Check(delayed.Tick(251,frame with {Verified=false})==TravelStep.Wait,"retry requires sync");
                Check(delayed.Tick(501,frame with {Occupied=true})==TravelStep.Wait,"retry respects occupancy");
                Check(delayed.Tick(10000,frame)==step,"retry only intended check");
                delayed.EstateConfirmed();
                Check(delayed.Tick(10002,frame)==TravelStep.Wait && delayed.Running,"confirmed once");
                var estateTimeout=New();
                estateTimeout.Tick(1,frame);
                estateTimeout.WaitForEstate(1,"Haus-ID fehlt",step,frame.Zone);
                estateTimeout.WaitForEstate(9999,"Haus-ID fehlt",step,frame.Zone);
                Check(estateTimeout.Tick(10001,frame)==TravelStep.Wait && !estateTimeout.Running && estateTimeout.Status.Contains("Haus-ID fehlt"),"fixed timeout and reason");
                var conflict=New();
                conflict.Tick(1,frame);
                conflict.WaitForEstate(1,"Daten fehlen",step,frame.Zone);
                Check(conflict.Tick(251,frame with {Company=8})==TravelStep.Wait && !conflict.Running,"reject FC switch on retry");
            }
            var loadingFc=New();
            Check(loadingFc.Tick(1,yardFrame with {Company=0})==TravelStep.Wait &&
                loadingFc.Tick(5000,yardFrame)==TravelStep.FrontDoor,"FC loads without teleport");
            var missingPlot=New();
            var unknownYard=yardFrame with {Plot=PlotProximity.Unknown};
            missingPlot.Tick(1,unknownYard);
            Check(missingPlot.Tick(10001,unknownYard)==TravelStep.Wait && !missingPlot.Running,"unknown plot bounded");
            Console.WriteLine("Estate checks OK: live FC, identity conflict, yard, house, delayed load, fixed 10s timeout");
        }
        var lobby=at with { Character=0,Company=0,Zone=0,Home=false };
        var cold=New(0);
        Check(cold.AwaitingTitle && cold.Tick(1,lobby with {Verified=false})==TravelStep.Wait,"title requires fresh read");
        Check(cold.Tick(2,lobby)==TravelStep.Switch && !cold.AwaitingTitle,"one title login");
        Check(cold.Tick(3,lobby)==TravelStep.Wait && cold.Tick(4,at with {Busy=true})==TravelStep.Wait,"no duplicate login");
        Check(cold.Tick(5,at)==TravelStep.Refresh && cold.Tick(6,at with {Verified=false})==TravelStep.Wait,"invalidate title poll");
        Check(cold.Tick(7,at)==TravelStep.Travel,"verified destination");
        foreach(var deniedFrame in new[]{at,lobby with {Busy=true},lobby with {Loading=true},lobby with {Authorized=false},lobby with {Occupied=true}})
        {
            var refused=New(0);
            Check(refused.Tick(1,deniedFrame)==TravelStep.Wait && !refused.Running,"title changed or unavailable");
        }
        var mismatched=New(0);
        mismatched.Tick(1,lobby);
        Check(mismatched.Tick(2,at with {Character=77})==TravelStep.Wait && !mismatched.Running,"wrong title login");
        var titleTimeout=New(0);
        titleTimeout.Tick(1,lobby);
        Check(titleTimeout.Tick(180001,lobby)==TravelStep.Wait && !titleTimeout.Running,"login timeout");
        var revoked=New(0);
        revoked.Tick(1,lobby);
        revoked.Tick(2,at);
        Check(revoked.Tick(3,at with {Authorized=false})==TravelStep.Wait && !revoked.Running,"permission revoked after login");
        Console.WriteLine("Title login OK: fresh reads, single dispatch, identity, revoked access, timeout");
        foreach(uint house in new uint[]{282,283,284,342,343,344,345,346,347,649,650,651,980,981,982})
        foreach(bool test in new[]{false,true})
        {
            var inside=new WorkshopTrip(7,target,12,0,test);
            var room=at with { Zone=house };
            Check(inside.Tick(1,room)==TravelStep.Entrance,"direct interior path");
            Check(inside.Tick(2,room)==TravelStep.Wait,"no second command");
            Check(inside.Tick(3000,room with {Loading=true,Character=0})==TravelStep.Wait,"door loading");
            inside.Tick(5000,room with {Zone=423});
            Check(inside.Phase==TravelPhase.Done,"door arrival");
        }
        Check(New().Tick(1,at with { Inside=true })==TravelStep.Entrance,"renovated interior never teleports");
        Check(WorkshopEntrance.Matches(123,123) && !WorkshopEntrance.Matches(0,0) &&
            !WorkshopEntrance.Matches(123,321) && !WorkshopEntrance.Matches(ulong.MaxValue,ulong.MaxValue),"house ownership");
        Check(WorkshopEntrance.Find(["Kammer","Werkstatt","Zurück"],"Werkstatt")==1 &&
            WorkshopEntrance.Find(["Kammer"],"Werkstatt")==-1 &&
            WorkshopEntrance.Find(["Werkstatt","Werkstatt"],"Werkstatt")==-1,"unique workshop option");
        var guard=new AutomationSafety();
        var roundGuard=new LocalRound();
        Check(guard.Begin(0,2,300) && roundGuard.Begin(42),"local start");
        guard.Fail(SafetyFault.Werkstatt);
        roundGuard.End();
        Check(!guard.Locked && guard.Failures==1 && guard.Begin(1,2,300) && roundGuard.Begin(42),"retry without FC timeout");
        var late=New();
        late.Tick(1,at);
        late.Dispatched(1,false);
        Check(late.ObservingTravel(250),"delayed busy response");
        late.EndObservation();
        Check(!late.ObservingTravel(3000),"later foreign request");
        Console.WriteLine("Interior OK: 15 houses x 2 modes, ownership, no teleport, menu, local retry, delayed busy");
        foreach(uint district in new uint[]{339,340,341,641,979})
        foreach(bool test in new[]{true,false})
        {
            var walk=new WorkshopTrip(7,target,12,0,test);
            var front=at with {Zone=district,Plot=PlotProximity.Near};
            Check(walk.Tick(1,front)==TravelStep.FrontDoor,"no teleport near FC door");
            Check(walk.Tick(3000,front)==TravelStep.Wait && walk.Tick(6000,front)==TravelStep.Wait,"single door");
            walk.Tick(7000,front with {Character=0,Loading=true});
            var hall=at with {Zone=342,Inside=true};
            Check(walk.Tick(8000,hall)==TravelStep.Wait && walk.Tick(10500,hall)==TravelStep.Entrance,"direct workshop after entry");
            walk.Tick(13500,at with {Zone=425});
            Check(walk.Phase==TravelPhase.Done,"workshop reached");
            var remote=New();
            Check(remote.Tick(0,at)==TravelStep.Travel,"external travel");
            Check(remote.Tick(10000,front with {Busy=true})==TravelStep.Wait,"respect Lifestream");
            Check(remote.Tick(11000,front)==TravelStep.Wait && remote.Tick(13100,front)==TravelStep.FrontDoor,"take over only after idle");
            Check(New().Tick(0,front with {Plot=PlotProximity.Unknown})==TravelStep.Wait,"unknown plot cannot teleport");
            Check(New().Tick(0,front with {Plot=PlotProximity.Far})==TravelStep.Travel,"distant plot");
        }
        Check(EstateDoor.Locate(340,22,3,340,22,3,2,-1,22)==PlotProximity.Near,"outside plot");
        Check(EstateDoor.Locate(340,22,4,340,22,3,2,-1,1)==PlotProximity.Far,"different ward");
        Check(EstateDoor.Locate(340,22,3,340,22,3,2,2,float.NaN)==PlotProximity.Unknown,"missing entrance marker");
        Check(EstateDoor.Locate(340,22,3,340,23,3,2,2,1)==PlotProximity.Unknown,"wrong world");
        Check(EstateDoor.FromGate(PlotProximity.Unknown,true,false,65)==PlotProximity.Unknown &&
            EstateDoor.FromGate(PlotProximity.Unknown,true,true,100)==PlotProximity.Unknown &&
            EstateDoor.FromGate(PlotProximity.Near,true,false,100)==PlotProximity.Near &&
            EstateDoor.FromGate(PlotProximity.Unknown,true,false,float.NaN)==PlotProximity.Unknown,"no blind teleport");
        var away=at with {Zone=340,Plot=EstateDoor.FromGate(PlotProximity.Unknown,true,false,120)};
        var retry=New();
        Check(retry.Tick(0,away)==TravelStep.Travel && retry.Tick(50,away)==TravelStep.Wait,"one distant teleport");
        Console.WriteLine("Restart OK: six actions, idle release, active protection, distant ward 340, no repeat teleport");
        var door=new EstateDoor(1,2,3,new(5,1,1));
        Check(door.IsDoor(new(5,1,2)) && !door.IsDoor(new(18,1,1)),"no neighbour door");
        Check(EstateDoor.Confirm("Enter?", "Enter?") && !EstateDoor.Confirm("Enter?", "Buy?") &&
            !EstateDoor.Confirm("", ""), "exact house prompt");
        Console.WriteLine("Exterior OK: 5 districts x 2 modes, FC door, no duplicate, Lifestream fallback and dialog checks");
        var frontName=DoorGuide.Name("[der] Eingang");
        Check(DoorGuide.Matches(true,0,"Eingang",frontName,"Tür") &&
            DoorGuide.Matches(true,0,"tür",frontName,"Tür") &&
            DoorGuide.Matches(true,2002739,"",frontName,"") &&
            !DoorGuide.Matches(true,2004353,"Werkstatt",frontName,""),"front door identities");
        string rooms=DoorGuide.Name("Zugang[xx]   zu den Zimmern");
        Check(DoorGuide.Matches(false,0,"Zugang zu den Zimmern",rooms,"") &&
            DoorGuide.Matches(false,2004353,"",rooms,"") &&
            !DoorGuide.Matches(false,0,"Zugang",rooms,"") &&
            !DoorGuide.Matches(false,0,"",rooms,""),"indoor localized names");
        Check(DoorGuide.Destination(door,null)==door.Position &&
            DoorGuide.Destination(door,new System.Numerics.Vector3(18,1,1))==door.Position &&
            DoorGuide.Destination(null,null)==null,"walk to FC marker without picking a neighbour");
        Check(!DoorGuide.CanSelect(false,true,1) && !DoorGuide.CanSelect(true,false,1) &&
            !DoorGuide.CanSelect(true,true,6) && DoorGuide.CanSelect(true,true,3.2f),"approach before targeting");
        Console.WriteLine("Doors OK: marker before spawn, names, IDs, no neighbour selection, targetability and distance");
        var yard=new EstateDoor(4,0,15,new(20,1,1));
        var player=new System.Numerics.Vector3(1,1,1);
        var candidates=Enumerable.Range(0,HouseApproach.MaxQueries)
            .Select(i=>HouseApproach.Candidate(player,yard.Position,i)).ToArray();
        Check(candidates.Distinct().Count()==3 && candidates.All(p=>HouseApproach.Check([p],yard.Position)==null),"three distinct approaches");
        Check(HouseApproach.Check([],yard.Position)!=null &&
            HouseApproach.Check([player],yard.Position)!=null &&
            HouseApproach.Check([new(float.NaN,1,1)],yard.Position)!=null,"reject empty, partial or invalid paths");
        Check(HouseApproach.Choose(candidates[0],player,yard.Position)==candidates[0] &&
            HouseApproach.Choose(candidates[0],candidates[1],yard.Position)==candidates[1],"bounded mesh projection");
        Check(HouseApproach.Retry(true,1,true) && !HouseApproach.Retry(true,3,true) &&
            !HouseApproach.Retry(false,1,true) && !HouseApproach.Retry(true,1,false),"bounded exterior only");
        var saved=new EstatePath {CID=12,Ward=0,Plot=15,ResidentialDistrict=2,IsPrivate=false,
            PathToEntrance=[player,candidates[0]]};
        Check(saved.Fits(12,340,yard,player) && !saved.Fits(13,340,yard,player) &&
            !saved.Fits(12,339,yard,player) && !saved.Fits(12,340,yard with {Index=14},player) &&
            !saved.Fits(12,340,yard with {Ward=1},player) && !saved.Fits(12,340,yard,yard.Position),"FC saved path identity");
        saved.IsPrivate=true;
        Check(!saved.Fits(12,340,yard,player),"private route blocked");
        Console.WriteLine("Approach OK: area 340 ward 1 plot 16, mesh projection, alternatives, fallback");
        var far16=yard with {Position=new(29,9.2f,1)};
        var range16=HouseApproach.Horizontal(player,far16.Position);
        var choice16=HouseApproach.TravelChoice(PlotProximity.Near,false,false,range16);
        var trip16=New();
        var frame16=at with {Zone=340,Plot=choice16};
        Check(choice16==PlotProximity.Far && trip16.Tick(0,frame16)==TravelStep.Travel,"28 m outside plot 16");
        var arrived16=frame16 with {Plot=HouseApproach.TravelChoice(PlotProximity.Near,false,true,range16)};
        Check(trip16.Tick(5000,arrived16)==TravelStep.Wait && trip16.Tick(7500,arrived16)==TravelStep.FrontDoor,"no repeat teleport");
        Check(HouseApproach.TravelChoice(PlotProximity.Near,true,false,range16)==PlotProximity.Near &&
              HouseApproach.TravelChoice(PlotProximity.Near,false,false,22)==PlotProximity.Near &&
              HouseApproach.TravelChoice(PlotProximity.Near,false,false,11.9f)==PlotProximity.Near &&
              HouseApproach.TravelChoice(PlotProximity.Unknown,false,false,28)==PlotProximity.Unknown,"near and unknown");
        var leg16=GardenRoute.FirstLeg(player,far16.Position,p=>p.Y,(_,_)=>true,out _);
        Check(leg16 is {Count:1} && leg16[0].Y==player.Y && HouseApproach.Horizontal(leg16[0],far16.Position)<=13 &&
            GardenRoute.FirstLeg(player,far16.Position,p=>null,(_,_)=>true,out _)==null &&
            GardenRoute.FirstLeg(player,far16.Position,p=>p.Y,(_,_)=>false,out _)==null,"plot 16 verified leg");
        Console.WriteLine("Plot 16 OK: 28 m, 8.2 m marker, once only, verified leg");
        var yardStart=new System.Numerics.Vector3(4.9f,1,1);
        var straight=GardenRoute.Plan(yardStart,yard.Position,p=>p.Y,(_,_)=>true,out _);
        Check(straight?.Count==1 && PanelReach.Close(System.Numerics.Vector3.Distance(straight[0],yard.Position)),"15.1m yard");
        var detour=GardenRoute.Plan(yardStart,yard.Position,p=>p.Y,(_,b)=>Math.Abs(b.X-11)>1 || Math.Abs(b.Z-1)>1,out _);
        Check(detour?.Count==2,"bend around obstruction");
        Check(GardenRoute.Plan(yardStart,yard.Position,p=>null,(_,_)=>true,out _)==null &&
            GardenRoute.Plan(yardStart,yard.Position,p=>p.Y+1,(_,_)=>true,out _)==null &&
            GardenRoute.Plan(yardStart,yard.Position,p=>p.Y,(_,_)=>false,out _)==null &&
            GardenRoute.Plan(yardStart,yard.Position,p=>float.NaN,(_,_)=>true,out _)==null &&
            GardenRoute.Plan(new(-10,1,1),yard.Position,p=>p.Y,(_,_)=>true,out _)==null,"no blind yard movement");
        Console.WriteLine("Garden OK: 15.1m, detour, missing floor, step, wall, invalid height and distance");
        // Ward 29, plot 52: 11.6 m to the door with a 1.7 m rise. Rotate and mirror the obstructed landing.
        var start52=new System.Numerics.Vector3(34,5,-12);
        foreach(var axis52 in new[]{System.Numerics.Vector3.UnitX,System.Numerics.Vector3.UnitZ,-System.Numerics.Vector3.UnitX,-System.Numerics.Vector3.UnitZ})
        foreach(int sign52 in new[]{-1,1})
        {
            var side52=new System.Numerics.Vector3(-axis52.Z,0,axis52.X);
            var door52=start52+axis52*11.47f+System.Numerics.Vector3.UnitY*1.7f;
            int probes52=0;
            var route52=GardenRoute.Plan(start52,door52,p=>{
                probes52++;
                return start52.Y+System.Numerics.Vector3.Dot(p-start52,axis52)*0.15f;
            },(_,b)=>System.Numerics.Vector3.Dot(b-start52,axis52)<8.7f ||
                sign52*System.Numerics.Vector3.Dot(b-start52,side52)>0.8f,out _);
            Check(route52 is {Count:1} && HouseApproach.Check(route52,door52)==null &&
                sign52*System.Numerics.Vector3.Dot(route52[0]-start52,side52)>1 && probes52<=100,"plot 52 side landing");
        }
        Console.WriteLine("Plot 52: rotated and mirrored uphill landings OK");
        // 12 horizontal and 6 vertical give 13.4 m in the previous 3D log.
        var elevated=yard with {Position=new(13,7,1)};
        Check(GardenRoute.Plan(player,elevated.Position,p=>p.Y,(_,_)=>true,out var heightError)==null &&
            heightError.Contains("Höhenunterschied"),"height is not distance");
        foreach(float dy in new float[]{6,-6})
        {
            var raw=elevated with {Position=new(13,player.Y+dy,1)};
            var fixedPlot=HouseApproach.ApproachMarker(raw,player,p=>p.Y,out var source);
            Check(fixedPlot.Position.Y==player.Y && fixedPlot.Position.X==13 && fixedPlot.Position.Z==1 &&
                fixedPlot.Id==raw.Id && raw.Position.Y==player.Y+dy && source.StartsWith("Boden"),"keep identity and raw height");
            Check(fixedPlot.IsDoor(new(13,1,1)) && !fixedPlot.IsDoor(new(19,1,1)) &&
                !fixedPlot.IsDoor(new(13,9,1)),"actual door and neighbour");
            Check(GardenRoute.Plan(player,fixedPlot.Position,p=>p.Y,(_,_)=>true,out _)?.Count==1,"13.4 m garden");
            var uncertain=HouseApproach.ApproachMarker(raw,player,p=>null,out _);
            Check(GardenRoute.Plan(player,uncertain.Position,p=>null,(_,_)=>true,out _)==null,"no blind floor fallback");
        }
        Check(HouseApproach.ApproachMarker(yard,player,p=>throw new Exception(),out _)==yard,"normal plot unchanged");
        Check(HouseApproach.ApproachMarker(elevated,new(-11,1,1),p=>throw new Exception(),out _)==elevated,"distant plot unchanged");
        Check(GardenRoute.Plan(new(-10,1,1),yard.Position,p=>p.Y,(_,_)=>true,out var farError)==null &&
            farError.Contains("22 m"),"distance reason");
        Console.WriteLine("Height OK: 13.4m 3D, high/low markers, no floor, neighbour, limits");
        var before=at with { Character=99,Company=9 };
        Check(target.ValidFor(12,7) && !target.ValidFor(12,9) && !target.ValidFor(99,7),"identity");
        var change=New(99);
        Check(change.Tick(1,before with { Verified=false })==TravelStep.Wait,"fresh read required");
        Check(change.Tick(2,before)==TravelStep.Switch,"one change");
        Check(change.Tick(3,before)==TravelStep.Wait,"no duplicate change");
        Check(change.Tick(4,before with {Character=0})==TravelStep.Wait,"logout");
        Check(change.Tick(5,at with {Busy=true})==TravelStep.Wait,"login not settled");
        Check(change.Tick(6,at)==TravelStep.Refresh,"force post-login sync");
        Check(change.Tick(7,at with {Verified=false})==TravelStep.Wait,"wait for refresh");
        Check(change.Tick(8,at)==TravelStep.Travel,"start route");
        Check(change.Tick(9,at with {Busy=true,Zone=339})==TravelStep.Wait,"district");
        Check(change.Tick(10,at with {Busy=true,Zone=282})==TravelStep.Wait,"house");
        Check(change.Tick(11,at with {Zone=423})==TravelStep.Wait && change.Phase==TravelPhase.Done,"workshop");
        Check(change.Tick(12,at)==TravelStep.Wait,"finished");
        foreach (uint zone in new uint[]{423,424,425,653,984})
        {
            var present=New();
            Check(present.Tick(1,at with { Zone=zone })==TravelStep.Wait && present.Phase==TravelPhase.Done,"already there");
        }
        foreach (var bad in new[]{at with {Authorized=false},at with {Restricted=true},at with {Character=42},
            at with {Company=8},at with {Home=false},at with {Busy=true}})
        {
            var trip=New();
            Check(trip.Tick(1,bad)==TravelStep.Wait && !trip.Running,"blocked");
        }
        var wrong=New(99);
        wrong.Tick(0,before);
        wrong.Tick(1,at with {Character=0});
        wrong.Tick(2,before);
        Check(!wrong.Running,"wrong login after logout");
        var same=New();
        Check(same.Tick(1,at)==TravelStep.Travel,"no unnecessary switch");
        same.Tick(2,at with {Zone=340,Busy=true});
        same.Tick(3,at with {Zone=1280,Busy=true});
        Check(!same.Running,"unexpected zone");
        var load=New();
        load.Tick(0,at);
        load.Tick(10,at with {Loading=true,Character=0,Company=0});
        Check(load.Running,"temporary missing player during loading");
        load.Tick(11,at with {Authorized=false});
        Check(!load.Running,"permission revoked in transit");
        var denied=New(99);
        denied.Tick(0,before);
        denied.Tick(1,at);
        denied.Tick(2,at with {Company=8});
        Check(!denied.Running,"wrong FC after switch");
        var declined=New();
        declined.Tick(1,at); declined.Tick(2,at); declined.Tick(12003,at);
        Check(!declined.Running,"no path");
        var timeout=New(99);
        timeout.Tick(0,before); timeout.Tick(180000,before);
        Check(!timeout.Running,"timeout");
        var stopped=New(99);
        stopped.Tick(0,before); stopped.Stop("manual");
        Check(stopped.Tick(10,at)==TravelStep.Wait && !stopped.Running,"manual stop");
        Console.WriteLine("Workshop travel checks OK");
    }
}
