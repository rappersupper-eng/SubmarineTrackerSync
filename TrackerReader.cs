using System.Data.SQLite;
using MessagePack;

namespace SubmarineTrackerSync;


internal record Report(ulong Fc,uint Boat,long At);

internal record Reply(string Status, Dictionary<ulong, Group> Fleet, string TeamName, Dictionary<string,string>? Members=null, Dictionary<string,string>? Notes=null,TeamAccess? Access=null,Dictionary<ulong,Stock>? Stock=null,Ledger? Ledger=null,bool CheckedPages=false);

internal static class TrackerReader
{
    // Row IDs are local cursors. No inventory or item data is read.
    internal static (long Cursor,List<Report> Reports) ReportsAfter(string path,long? cursor)
    {
        using var db=new SQLiteConnection(new SQLiteConnectionStringBuilder
            {DataSource=path,ReadOnly=true,FailIfMissing=true,Pooling=false}.ConnectionString);
        db.Open();
        using var cmd=db.CreateCommand();
        cmd.CommandTimeout=2;
        cmd.CommandText="SELECT coalesce(max(rowid),0) FROM loot";
        var end=Convert.ToInt64(cmd.ExecuteScalar());
        var reports=new List<Report>();
        if (cursor==null || end<=cursor.Value) return (end,reports);
        cmd.CommandText="SELECT FreeCompanyId,SubmarineId,max([Date]) FROM loot WHERE rowid>@start AND rowid<=@end GROUP BY FreeCompanyId,SubmarineId";
        cmd.Parameters.AddWithValue("@start",cursor.Value);
        cmd.Parameters.AddWithValue("@end",end);
        using var reader=cmd.ExecuteReader();
        while (reader.Read()) reports.Add(new Report(MessagePackSerializer.Deserialize<ulong>((byte[])reader.GetValue(0)),
            checked((uint)reader.GetInt64(1)),reader.GetInt64(2)));
        return (end,reports);
    }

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
        cmd.CommandText="select count(*) from pragma_table_info('submarine') where lower(name) in ('hulldurability','sterndurability','bowdurability','bridgedurability')";
        var parts=Convert.ToInt32(cmd.ExecuteScalar())==4 ? ",s.HullDurability,s.SternDurability,s.BowDurability,s.BridgeDurability" : ",NULL,NULL,NULL,NULL";
        var components=new Dictionary<ulong,Dictionary<uint,int?[]>>();
        var condition=new Dictionary<ulong,Dictionary<uint,int>>();
        cmd.CommandText = $"SELECT s.FreeCompanyId,s.SubmarineId,s.Rank,s.[Return],s.Name,f.FreeCompanyTag,f.World{parts} FROM submarine s LEFT JOIN freecompany f ON f.FreeCompanyId=s.FreeCompanyId ORDER BY s.SubmarineId";
        using var r = cmd.ExecuteReader();
        var rows = new Dictionary<ulong,List<Boat>>();
        var labels = new Dictionary<ulong,Dictionary<uint,string>>();
        while (r.Read())
        {
            var id = MessagePackSerializer.Deserialize<ulong>((byte[])r.GetValue(0));
            if (!rows.TryGetValue(id, out var list)) rows[id] = list = new();
            list.Add(new Boat(checked((uint)r.GetInt64(1)), checked((ushort)r.GetInt64(2)), checked((uint)r.GetInt64(3))));
            long? Part(int index)=>r.IsDBNull(index)?null:r.GetInt64(index);
            if(!components.TryGetValue(id,out var details)) components[id]=details=new();
            long?[] readings=[Part(7),Part(8),Part(9),Part(10)];
            details[list[^1].Id]=readings.Select(v=>v is >=0 and <=30000 ? (int?)v:null).ToArray();
            if (Durability.Lowest(readings) is int raw)
            {
                if (!condition.TryGetValue(id,out var values)) condition[id]=values=new();
                values[list[^1].Id]=raw;
            }
            if (!labels.TryGetValue(id,out var names)) labels[id]=names=new();
            if (!r.IsDBNull(5) && !string.IsNullOrWhiteSpace(r.GetString(5)))
                names[0]=r.GetString(5)+(r.IsDBNull(6)?"":"@"+r.GetString(6));
            if (!r.IsDBNull(4)) names[list[^1].Id]=r.GetString(4);
        }
        return rows.Where(x => x.Value.Count is >=1 and <=4).ToDictionary(x=>x.Key,x=>new Group(0,x.Value.ToArray(),labels[x.Key],Condition:condition.GetValueOrDefault(x.Key)){Components=components[x.Key]});
    }
}
