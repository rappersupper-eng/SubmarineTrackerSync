using System.Data.SQLite;
using MessagePack;

namespace SubmarineTrackerSync;

internal record Boat(uint Id, ushort Rank, uint Return);
internal record Group(int Rev, Boat[] Boats, Dictionary<uint,string>? Labels=null);
internal record Reply(string Status, Dictionary<ulong, Group> Fleet, string TeamName);

internal static class TrackerReader
{
    internal static Dictionary<ulong, Group> Read(string path)
    {
        var settings = new SQLiteConnectionStringBuilder
        {
            DataSource = path, ReadOnly = true, FailIfMissing = true, Pooling = false
        };
        using var db = new SQLiteConnection(settings.ConnectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandTimeout = 2;
        cmd.CommandText = "SELECT s.FreeCompanyId,s.SubmarineId,s.Rank,s.[Return],s.Name,f.FreeCompanyTag,f.World FROM submarine s LEFT JOIN freecompany f ON f.FreeCompanyId=s.FreeCompanyId ORDER BY s.SubmarineId";
        using var r = cmd.ExecuteReader();
        var rows = new Dictionary<ulong,List<Boat>>();
        var labels = new Dictionary<ulong,Dictionary<uint,string>>();
        while (r.Read())
        {
            var id = MessagePackSerializer.Deserialize<ulong>((byte[])r.GetValue(0));
            if (!rows.TryGetValue(id, out var list)) rows[id] = list = new();
            list.Add(new Boat(checked((uint)r.GetInt64(1)), checked((ushort)r.GetInt64(2)), checked((uint)r.GetInt64(3))));
            if (!labels.TryGetValue(id,out var names)) labels[id]=names=new();
            if (!r.IsDBNull(5) && !string.IsNullOrWhiteSpace(r.GetString(5)))
                names[0]=r.GetString(5)+(r.IsDBNull(6)?"":"@"+r.GetString(6));
            if (!r.IsDBNull(4)) names[list[^1].Id]=r.GetString(4);
        }
        return rows.Where(x => x.Value.Count is >=1 and <=4).ToDictionary(x=>x.Key,x=>new Group(0,x.Value.ToArray(),labels[x.Key]));
    }
}
