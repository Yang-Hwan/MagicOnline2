using System.Security.Claims;
using System.Text.Json;

namespace MagicOnline.GameApi;

public sealed record ChristmasSettings(int Revision, bool Enabled, DateOnly Starts, DateOnly Ends,
    bool Lights, bool Snow, bool Practice, bool AllHalls, int[] Halls)
{
    public bool Active(DateOnly today) => Enabled && Starts <= today && today <= Ends;
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(9));

    public static async Task<ChristmasSettings> Load(Database db)
    {
        await using var cmd = db.Source.CreateCommand("""
            SELECT revision,enabled,starts,ends,lights,snow,practice,all_halls,halls FROM christmas_settings
            """);
        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new(reader.GetInt32(0),reader.GetBoolean(1),reader.GetFieldValue<DateOnly>(2),
            reader.GetFieldValue<DateOnly>(3),reader.GetBoolean(4),reader.GetBoolean(5),
            reader.GetBoolean(6),reader.GetBoolean(7),reader.GetFieldValue<int[]>(8));
    }

    public static async Task<object> Protocol(Database db, ClaimsPrincipal user)
    {
        var s = await Load(db);
        await using var access = db.Source.CreateCommand("""
            SELECT game_admin OR store_reviewer FROM users
            WHERE id=$1 AND NOT disabled AND deleted_at IS NULL
            """);
        access.Parameters.AddWithValue(Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!));
        return new {
            BypassArenaMaxCoin = await access.ExecuteScalarAsync() is true,
            Version = Assets.Scripts.Prack.BackSys.GameData.MatchRulesContract.CurrentVersion,
            Christmas = new { Enabled = s.Active(Today), s.Lights, s.Snow, s.Practice, s.AllHalls, s.Halls }
        };
    }

    public async Task<bool> Save(Database db, ClaimsPrincipal user, string request)
    {
        var before = await Load(db);
        if (before.Revision != Revision) return false;
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        await using var update = Database.Command(c, """
            UPDATE christmas_settings SET revision=revision+1,enabled=$1,starts=$2,ends=$3,
              lights=$4,snow=$5,practice=$6,all_halls=$7,halls=$8 WHERE revision=$9
            """,Enabled,Starts,Ends,Lights,Snow,Practice,AllHalls,Halls,Revision);
        if (await update.ExecuteNonQueryAsync()!=1) return false;
        await using var audit = Database.Command(c, """
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,before_value,after_value,reason)
            VALUES($1,'SeasonChanged','Christmas',$2,$3::jsonb,$4::jsonb,'크리스마스 시즌 설정 변경')
            """, Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),request,
            JsonSerializer.Serialize(before),JsonSerializer.Serialize(this with { Revision=Revision+1 }));
        await audit.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        return true;
    }
}
