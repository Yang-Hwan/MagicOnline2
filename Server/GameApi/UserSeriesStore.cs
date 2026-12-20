using System.Text.Json;
using Assets.Scripts.Prack.BackSys.GameData;

namespace MagicOnline.GameApi;

public static class UserSeriesStore
{
    const string Columns = "s.id,s.owner_id,u.nickname,s.title,s.published,s.mission_count,s.revision";
    const string Visible = " FROM user_series s JOIN users u ON u.id=s.owner_id WHERE (s.owner_id=$1 OR (s.published AND NOT u.disabled))";
    static MissionSeries Header(Npgsql.NpgsqlDataReader r) => new() {
        Id=r.GetGuid(0).ToString("N"),Owner=r.GetGuid(1).ToString(),Author=r.GetString(2),
        Title=r.GetString(3),Public=r.GetBoolean(4),Count=r.GetInt32(5),Revision=r.GetInt32(6)
    };

    public static async Task<SeriesPage> List(Database db,Guid user)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"SELECT "+Columns+Visible+" ORDER BY (s.owner_id=$1) DESC,s.owner_id,s.sort_order,s.id",user);
        await using var r=await cmd.ExecuteReaderAsync();
        var result=new List<MissionSeries>();
        while(await r.ReadAsync())result.Add(Header(r));
        return new SeriesPage{Items=result.ToArray()};
    }

    public static async Task<MissionSeries> Read(Database db,Guid user,Guid id)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"SELECT "+Columns+",s.missions"+Visible+" AND s.id=$2",user,id);
        await using var r=await cmd.ExecuteReaderAsync();
        if(!await r.ReadAsync())throw new ApiFault(404,"SeriesNotFound");
        var result=Header(r);
        result.Missions=JsonSerializer.Deserialize<List<SeriesEntry>>(r.GetString(7),Database.Json)!;
        return result;
    }

    static bool Valid(string title)=>!string.IsNullOrWhiteSpace(title)&&title.Length<=40&&!title.Any(char.IsControl);
    public static async Task<MissionSeries> Save(Database db,Guid user,MissionSeries input)
    {
        if(!Guid.TryParseExact(input.Id,"N",out var id)||!Valid(input.Title)||input.Revision<0||
           input.Missions is not { Count: >0 and <=100 } || input.Missions.Any(m=>m==null||!Valid(m.Title)||
             !Guid.TryParseExact(m.Id,"N",out _)||string.IsNullOrEmpty(m.Data)) ||
           input.Missions.Select(m=>m.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=input.Missions.Count)
            throw new ApiFault(400,"InvalidSeries");
        if(input.Missions.Sum(m=>m.Data.Length)>20000000)throw new ApiFault(413,"SeriesSize");
        try {
            foreach(var m in input.Missions)UserMissionReplay.Analyze(Convert.FromBase64String(m.Data));
        } catch(Exception e) when(e is FormatException or InvalidDataException or EndOfStreamException) {
            throw new ApiFault(400,"InvalidMission");
        }
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using(var gate=Database.Command(c,"SELECT id FROM users WHERE id=$1 FOR UPDATE",user))await gate.ExecuteScalarAsync();
        var payload=JsonSerializer.Serialize(input.Missions,Database.Json);
        string sql=input.Revision==0 ? """
            INSERT INTO user_series(id,owner_id,title,published,mission_count,missions,sort_order)
            SELECT $1,$2,$3,$4,$5,$6::jsonb,COALESCE(MAX(sort_order),0)+1 FROM user_series WHERE owner_id=$2
            ON CONFLICT DO NOTHING RETURNING revision
            """ : """
            UPDATE user_series SET title=$3,published=$4,mission_count=$5,missions=$6::jsonb,revision=revision+1
            WHERE id=$1 AND owner_id=$2 AND revision=$7 RETURNING revision
            """;
        await using var cmd=Database.Command(c,sql,id,user,input.Title.Trim(),input.Public,input.Missions.Count,payload);
        if(input.Revision>0)cmd.Parameters.AddWithValue(input.Revision);
        if(await cmd.ExecuteScalarAsync() is not int revision)throw new ApiFault(409,"SeriesConflict");
        if(input.OrderIds is {Length:>0})await ApplyOrder(c,user,input.OrderIds);
        await tx.CommitAsync();
        return new MissionSeries{Id=input.Id,Revision=revision,Count=input.Missions.Count,Public=input.Public};
    }

    public static async Task<SeriesOrder> Sort(Database db,Guid user,SeriesOrder input)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using(var gate=Database.Command(c,"SELECT id FROM users WHERE id=$1 FOR UPDATE",user))await gate.ExecuteScalarAsync();
        await ApplyOrder(c,user,input.Ids);
        await tx.CommitAsync();
        return input;
    }
    static async Task ApplyOrder(Npgsql.NpgsqlConnection c,Guid user,string[] keys)
    {
        if(keys==null||keys.Any(s=>!Guid.TryParseExact(s,"N",out _)))throw new ApiFault(400,"InvalidOrder");
        var ids=keys.Select(Guid.Parse).ToArray();
        await using var cmd=Database.Command(c,"""
            UPDATE user_series s SET sort_order=o.pos::int FROM unnest($2::uuid[]) WITH ORDINALITY AS o(id,pos)
            WHERE s.owner_id=$1 AND s.id=o.id
            """,user,ids);
        if(await cmd.ExecuteNonQueryAsync()!=ids.Length)throw new ApiFault(409,"SeriesConflict");
    }
}
