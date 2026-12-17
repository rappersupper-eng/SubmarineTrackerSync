using System.Data.SQLite;
using MessagePack;

namespace SubmarineTrackerSync;

internal record Boat(uint Id, ushort Rank, uint Return);
internal record Group(int Rev, Boat[] Boats);
internal record Reply(string Status, Dictionary<ulong, Group> Fleet);

internal static class TrackerReader
{
    internal static Dictionary<ulong, Boat[]> Read(string path)
    {
        var settings = new SQLiteConnectionStringBuilder
        {
            DataSource = path, ReadOnly = true, FailIfMissing = true, Pooling = false
        };
        using var db = new SQLiteConnection(settings.ConnectionString);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandTimeout = 2;
        cmd.CommandText = "SELECT FreeCompanyId, SubmarineId, Rank, [Return] FROM submarine ORDER BY SubmarineId";
        using var r = cmd.ExecuteReader();
        var rows = new Dictionary<ulong,List<Boat>>();
        while (r.Read())
        {
            var id = MessagePackSerializer.Deserialize<ulong>((byte[])r.GetValue(0));
            if (!rows.TryGetValue(id, out var list)) rows[id] = list = new();
            list.Add(new Boat(checked((uint)r.GetInt64(1)), checked((ushort)r.GetInt64(2)), checked((uint)r.GetInt64(3))));
        }
        return rows.Where(x => x.Value.Count is >=1 and <=4).ToDictionary(x=>x.Key,x=>x.Value.ToArray());
    }
}
