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

    internal static bool Matches(CompanyBuff[]? known,CompanyBuff[] sample,int tolerance) =>
        known!=null && known.Length==sample.Length &&
        sample.All(x=>known.Any(y=>x.Id==y.Id && Math.Abs(x.End-y.End)<=tolerance));
}
