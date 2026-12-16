using System.Security.Claims;
using System.Text.Json;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed record RankingVersion(int Version, DateTimeOffset StartsAt, RankingPolicy Rules, string Editor, string Reason);
public sealed record RankingEntry(string Match, DateTimeOffset Time, int Ball, int? Tier, int? Version, string? Note,
    string? Exclusion, string Reason, Guid Player, string Name, string Result, long? Before, int? Points,
    int? Bonus, long? Delta, long? After, int? Streak);

public sealed partial class PlayerRanking
{
    public const int AuditPageSize = 25;

    public async Task<List<RankingEntry>> Entries(string period, string ball, DateTimeOffset anchor,
        Guid? member, string? match, int page)
    {
        var window = RankingWindow.At(period, anchor);
        int sport = BallNumber(ball);
        await using var c = await db.Source.OpenConnectionAsync();
        // Page by match so that the two players always appear together, including excluded matches.
        await using var query = Database.Command(c, """
            WITH events AS (
                SELECT * FROM ranking_match_events
                WHERE settled_at >= $1 AND settled_at < $2 AND ($3=0 OR ball=$3)
                AND ($4::uuid IS NULL OR user_a=$4 OR user_b=$4)
                AND ($5::text IS NULL OR match_id=$5)
                ORDER BY settled_at DESC,match_id LIMIT $6 OFFSET $7
            )
            SELECT e.match_id,e.settled_at,e.ball,e.tier,e.version,e.note,e.exclusion,e.reason,
                u.id,u.nickname,CASE WHEN u.id=e.user_a THEN e.result_a ELSE e.result_b END,
                t.before_rp,t.base_points,t.bonus,t.delta,t.after_rp,t.streak
            FROM events e JOIN users u ON u.id IN (e.user_a,e.user_b)
            LEFT JOIN ranking_changes t ON t.match_id=e.match_id AND t.user_id=u.id
                AND t.period=$8 AND t.starts_at=$1 AND t.ball=$3
            ORDER BY e.settled_at DESC,e.match_id,(u.id=e.user_a) DESC
            """,window.Start,window.End ?? DateTimeOffset.MaxValue,sport,(object?)member ?? DBNull.Value,
            (object?)match ?? DBNull.Value,AuditPageSize+1,checked((page-1)*AuditPageSize),period);
        await using var r = await query.ExecuteReaderAsync();
        var entries = new List<RankingEntry>();
        while (await r.ReadAsync())
            entries.Add(new(r.GetString(0),r.GetDateTime(1),r.GetInt32(2),r[3] as int?,r[4] as int?,
                r[5] as string,r[6] as string,r.GetString(7),r.GetGuid(8),r.GetString(9),r.GetString(10),
                r[11] as long?,r[12] as int?,r[13] as int?,r[14] as long?,r[15] as long?,r[16] as int?));
        return entries;
    }

    public async Task<List<RankingVersion>> Policies()
    {
        await using var c = await db.Source.OpenConnectionAsync();
        return await ReadPolicies(c, 50);
    }

    static async Task<List<RankingVersion>> ReadPolicies(NpgsqlConnection c, int limit)
    {
        await using var query = Database.Command(c, """
            SELECT p.version,p.starts_at,p.rules::text,coalesce(a.login_id,'시스템'),coalesce(l.reason,'초기 설정')
            FROM ranking_policies p LEFT JOIN admin_users a ON a.id=p.changed_by
            LEFT JOIN admin_audit_logs l ON l.action='ranking.policy' AND l.target=p.version::text
            ORDER BY p.version DESC LIMIT $1
            """,limit);
        var versions = new List<RankingVersion>();
        await using var r = await query.ExecuteReaderAsync();
        while (await r.ReadAsync()) versions.Add(new(r.GetInt32(0),r.GetDateTime(1),
            JsonSerializer.Deserialize<RankingPolicy>(r.GetString(2))!,r.GetString(3),r.GetString(4)));
        return versions;
    }

    public static bool CanEdit(ClaimsPrincipal actor) => actor.IsInRole("Owner") || actor.IsInRole("Operator");

    public async Task<int> SavePolicy(ClaimsPrincipal actor, int revision, RankingPolicy policy, string reason, string requestId)
    {
        if (!CanEdit(actor) || !Guid.TryParse(actor.FindFirstValue(ClaimTypes.NameIdentifier), out var admin))
            throw new ApiFault(403, "RankingEditDenied");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ArgumentException("변경 사유를 1~500자로 입력해 주세요.");
        policy.Validate();
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        await using (var gate = Database.Command(c,"SELECT pg_advisory_xact_lock(687451039)"))
            await gate.ExecuteNonQueryAsync();
        var previous = (await ReadPolicies(c,1)).Single();
        if (previous.Version != revision) throw new ApiFault(409, "RankingPolicyChanged");
        if (policy.ExcludedUsers.Length > 0) {
            await using var exists = Database.Command(c,"SELECT count(*) FROM users WHERE id=ANY($1)",policy.ExcludedUsers);
            if ((long)(await exists.ExecuteScalarAsync())! != policy.ExcludedUsers.Length)
                throw new ArgumentException("제외 회원 ID가 중복되었거나 존재하지 않습니다.");
        }
        int version;
        DateTimeOffset startsAt;
        await using (var save = Database.Command(c, """
            INSERT INTO ranking_policies(starts_at,rules,changed_by)
            VALUES(date_trunc('milliseconds',clock_timestamp()),$1::jsonb,$2) RETURNING version,starts_at
            """,JsonSerializer.Serialize(policy),admin))
        await using (var result = await save.ExecuteReaderAsync()) {
            await result.ReadAsync();
            version = result.GetInt32(0);
            startsAt = result.GetDateTime(1);
        }
        await using var audit = Database.Command(c, """
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,before_value,after_value,reason)
            VALUES($1,'ranking.policy',$2,$3,$4::jsonb,$5::jsonb,$6)
            """,admin,version.ToString(),requestId,
            JsonSerializer.Serialize(new { previous.Version, previous.StartsAt, previous.Rules }),
            JsonSerializer.Serialize(new { Version=version, StartsAt=startsAt, Rules=policy }),reason.Trim());
        await audit.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        return version;
    }
}
