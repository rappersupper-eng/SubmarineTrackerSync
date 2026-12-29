namespace SubmarineTrackerSync;

internal sealed record CompanyBuff(uint Id,string Name,long End);

internal static class CompanyActionClock
{
    internal static string Normalize(string label) =>
        string.Join(" ",label.Replace("\u200B","").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
            .Replace("Ⅲ","III").Replace("Ⅱ","II").Replace("Ⅰ","I");

    // The stock list may contain the same actions at other ranks. Only a
    // displayed countdown on the same row identifies an active list entry.
    internal static string? ActiveLabel(IEnumerable<string> cells,IReadOnlyDictionary<string,uint> catalog)
    {
        string? match=null;
        bool timed=false;
        foreach (var cell in cells)
        {
            var label=Normalize(cell);
            if (catalog.ContainsKey(label))
            {
                if (match!=null && match!=label) return null;
                match=label;
            }
            else if (label.Length is >0 and <=24 && System.Text.RegularExpressions.Regex.IsMatch(label,
                @"^\d{1,2}\s*(?:st(?:d)?|h|m(?:in)?|s(?:ek)?|sec|時間|分|秒)\.?$|^\d{1,2}:\d{2}(?::\d{2})?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                timed=true;
        }
        return timed ? match : null;
    }

    internal static string BaseName(string name) =>
        name.EndsWith(" III",StringComparison.Ordinal) ? name[..^4] :
        name.EndsWith(" II",StringComparison.Ordinal) ? name[..^3] :
        name.EndsWith(" I",StringComparison.Ordinal) ? name[..^2] : name;

    internal static CompanyBuff[]? Read(long utc, string[] effects,
        (uint Id,string Name)[] rows, uint[] remaining)
    {
        if (rows.Length>2 || effects.Length!=rows.Length || remaining.Length!=2 ||
            rows.Select(r=>r.Id).Distinct().Count()!=rows.Length ||
            !rows.Select(r=>BaseName(r.Name)).Order().SequenceEqual(effects.Order())) return null;
        var sample=new List<CompanyBuff>();
        for (int i=0;i<2;i++)
        {
            if (i>=rows.Length)
            {
                if (remaining[i]!=0) return null;
                continue;
            }
            if (remaining[i] is 0 or >86400 || rows[i].Id is 0 or >99999 ||
                rows[i].Name.Length is 0 or >120) return null;
            sample.Add(new(rows[i].Id,rows[i].Name,utc+remaining[i]));
        }
        return sample.ToArray();
    }

    // The character effects prove membership, but their order and timers are unrelated
    // to the FC slots. Keep each deadline attached to its own game slot.
    internal static CompanyBuff[]? Background(long utc,string[] effects,uint[] timer,
        (uint Id,string Name)[] live, CompanyBuff[]? known, (uint Id,string Name,long At)[] activations)
    {
        if(timer.Length!=2 || effects.Length>2 || timer.Any(t=>t>86400) ||
           timer.Count(t=>t>0)!=effects.Length || effects.Distinct().Count()!=effects.Length) return null;
        if(effects.Length==0) return null; // uninitialized arrays are not a confirmed empty FC
        var seconds=timer.Where(t=>t>0).ToArray();
        var rows=new (uint Id,string Name)[effects.Length];
        var used=new HashSet<string>();
        bool Assign(int i,uint id,string name)
        {
            var key=BaseName(name);
            if(!effects.Contains(key) || !used.Add(key)) return false;
            rows[i]=(id,name);
            return true;
        }

        if(known!=null && known.Length==seconds.Length && activations.Length==0 &&
           known.Select((x,i)=>x.End>utc && Math.Abs(x.End-(utc+seconds[i]))<=1).All(x=>x) &&
           known.Select(x=>BaseName(x.Name)).Order().SequenceEqual(effects.Order()))
            return Read(utc,effects,known.Select(x=>(x.Id,x.Name)).ToArray(),timer[0]==0?[timer[1],0]:timer);

        // Match unchanged deadlines first, including after relog, slot compaction
        // or a swap. Do not copy a rank from an expired slot onto a new action.
        for(int i=0;i<seconds.Length;i++)
        {
            long end=utc+seconds[i];
            var matches=known?.Where(x=>x.End>utc && Math.Abs(x.End-end)<=1 &&
                effects.Contains(BaseName(x.Name))).ToArray();
            if(matches is {Length:1} && (seconds.Length==1 ||
               Math.Abs(matches[0].End-end)<Math.Abs(matches[0].End-(utc+seconds[1-i]))))
                Assign(i,matches[0].Id,matches[0].Name);
        }
        // An activation is a name/rank hint only. The actual deadline must
        // come from the agent, never from a 24h estimate or a status timer.
        var recent=activations.Where(x=>effects.Contains(BaseName(x.Name)) &&
            !used.Contains(BaseName(x.Name))).OrderBy(x=>x.At).ToArray();
        var fresh=Enumerable.Range(0,seconds.Length).Where(i=>rows[i].Id==0 && seconds[i]>=86310)
            .OrderBy(i=>seconds[i]).ToArray();
        if(recent.Length>0 && fresh.Length==recent.Length &&
           (recent.Length==1 || recent[0].At!=recent[1].At || seconds[0]==seconds[1]))
        {
            for(int j=0;j<fresh.Length;j++)
                if(!Assign(fresh[j],recent[j].Id,recent[j].Name)) return null;
        }
        if(live.Length==rows.Length)
        {
            for(int i=0;i<rows.Length;i++)
            {
                if(rows[i].Id==0 && !Assign(i,live[i].Id,live[i].Name)) return null;
            }
        }
        if(rows.Any(r=>r.Id==0)) return null;
        foreach(var a in recent)
            if(!rows.Any(r=>r.Id==a.Id)) return null;
        return Read(utc,effects,rows,[seconds[0],seconds.Length==2?seconds[1]:0]);
    }

    internal static bool Matches(CompanyBuff[]? known,CompanyBuff[] sample,int tolerance) =>
        known!=null && known.Length==sample.Length &&
        sample.All(x=>known.Any(y=>x.Id==y.Id && Math.Abs(x.End-y.End)<=tolerance));
}

internal sealed class BuffSchedule
{
    private static readonly int[] offsets=[10000,30000,60000];
    private long started=-1;
    private int retry;
    private bool wasOpen;
    internal bool Confirming { get; private set; }
    internal long Due { get; private set; }
    internal string Cause { get; private set; }="Anmeldung / FC-Wechsel";

    internal void Trigger(string cause="Anmeldung / FC-Wechsel")
    {
        Due=0;
        started=-1;
        retry=0;
        Confirming=false;
        Cause=cause;
    }

    internal bool Ready(long now,bool open)
    {
        if(open && !wasOpen && !Confirming) Trigger("Kommandofenster");
        wasOpen=open;
        return now>=Due;
    }

    // Offsets are relative to the first eligible read, not the last retry.
    // A plausible sample always gets a separate confirmation, even at +60s.
    internal void Measured(long now,bool available,bool confirmed)
    {
        if(started<0) started=now;
        if(available && !confirmed && !Confirming)
        {
            Confirming=true;
            Due=now+2000;
            return;
        }
        Confirming=false;
        if(!confirmed)
        {
            while(retry<offsets.Length && started+offsets[retry]<=now) retry++;
            if(retry<offsets.Length)
            {
                Due=started+offsets[retry++];
                return;
            }
        }
        retry=offsets.Length;
        Due=now+300000;
        Cause="Regelprüfung";
    }
}

internal sealed class BuffHistory
{
    private readonly Queue<string> lines=new();
    private string? pause;
    internal string[] Entries { get; private set; }=[];
    internal void Record(string message,bool paused=false)
    {
        if(paused && pause==message) return;
        pause=paused?message:null;
        if(lines.Count>=12) lines.Dequeue();
        lines.Enqueue($"{DateTime.Now:HH:mm:ss} • {message}");
        Entries=lines.Reverse().ToArray();
    }
}
