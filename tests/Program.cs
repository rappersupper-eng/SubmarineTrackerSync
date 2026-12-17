using SubmarineTrackerSync;
Boat[] team = [new(1,90,120),new(2,70,200),new(3,60,0)];
Boat[] local = [new(2,80,100),new(1,80,220),new(4,55,80)];
Boat[] expected = [new(1,90,220),new(2,80,200),new(3,60,0),new(4,55,80)];
var merged = TimerMerge.Highest(team,local);
if (!merged.SequenceEqual(expected)) throw new Exception("IDs, level or maximum timer mismatch");
if (!TimerMerge.Highest(merged,local).SequenceEqual(expected)) throw new Exception("Repeated sync changed data");
if (!TimerMerge.Highest(merged,[new(5,1,999),new(1,90,0)]).SequenceEqual(expected))
    throw new Exception("Replaced a team slot or lowered a timer");
if (team[0].Return!=120) throw new Exception("Changed input");

var afterPickup=TimerMerge.Highest(merged,[new(1,95,0),new(2,75,300)]);
if (afterPickup[0]!=new Boat(1,95,220) || afterPickup[1]!=new Boat(2,80,300))
    throw new Exception("Pickup or redispatch did not preserve independent maxima");
