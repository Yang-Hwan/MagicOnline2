using System.Text.Json;
using Assets.Scripts.Prack.BackSys.GameData;
using MagicOnline.MatchSettlement;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed partial class PlayerRanking(Database db)
{
    internal static void Bind(NpgsqlConnection c, RegisteredMatch match)
    {
        // Only Matches.Register constructs the hall snapshot for a network request.
        var registration = match.Registration;
        using var command = Database.Command(c, """
            UPDATE matches SET ranking_version=(
                SELECT version FROM ranking_policies WHERE starts_at <= $2 ORDER BY version DESC LIMIT 1),
                ranking_tier=$3,ranking_note=$4
            WHERE id=$1
            """, registration.MatchId, DateTimeOffset.FromUnixTimeMilliseconds(match.RegisteredAt),
            ReadTier(registration.RulesSnapshot, out var note), note);
        command.ExecuteNonQuery();
    }

    static int ReadTier(string snapshot, out string note)
    {
        note = "DefaultTier";
        try {
            using var hall = JsonDocument.Parse(snapshot);
            if (hall.RootElement.ValueKind == JsonValueKind.Object &&
                hall.RootElement.TryGetProperty("ArenaTier", out var value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var tier) && tier is >= 0 and <= 4) {
                note = "";
                return tier;
            }
        } catch (JsonException) { /* A legacy chart without a tier is introductory. */ }
        return 0;
    }

    internal static void Apply(NpgsqlConnection c, RegisteredMatch match, SettlementReceipt receipt)
    {
        var a = Guid.Parse(receipt.UserA);
        var b = Guid.Parse(receipt.UserB);
        var now = DateTimeOffset.FromUnixTimeMilliseconds(receipt.SettledAt);
        RankingPolicy? policy;
        int tier;
        using (var query = Database.Command(c, """
            SELECT m.ranking_tier,p.rules::text FROM matches m
            LEFT JOIN ranking_policies p ON p.version=m.ranking_version WHERE m.id=$1
            """,receipt.MatchId))
        using (var reader = query.ExecuteReader()) {
            if (!reader.Read()) throw new InvalidOperationException("Ranking registration missing.");
            tier = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
            policy = reader.IsDBNull(1) ? null : JsonSerializer.Deserialize<RankingPolicy>(reader.GetString(1));
        }

        // The store has locked both wallets in a stable order. The pair count and all
        // user totals are serialized even when different matches swap the two seats.
        string? exclusion = receipt.Match?.MatchMode switch {
            "GuildWar" => "GuildWar",
            "Friendly" => "Friendly",
            _ when match.Registration.Rules?.Runtime != MatchRulesContract.Pavilion => "NonCompetitive",
            _ when policy == null => "BeforeLaunch",
            _ when policy.ExcludedUsers.Contains(a) || policy.ExcludedUsers.Contains(b) => "TestAccount",
            _ when receipt.Reason is not ("MutualConfirmation" or "Surrender" or "DisconnectForfeit")
                || receipt.ResultA == "Void" || receipt.ResultB == "Void" => "Void",
            _ => null
        };
        if (exclusion == null) {
            var day = RankingWindow.DayStart(now);
            using var count = Database.Command(c, """
                SELECT count(*) FROM ranking_match_events WHERE exclusion IS NULL
                AND least(user_a,user_b)=least($1::uuid,$2::uuid) AND greatest(user_a,user_b)=greatest($1,$2)
                AND settled_at >= $3 AND settled_at < $4
                """, a,b,day,day.AddDays(1));
            if ((long)count.ExecuteScalar()! >= policy!.DailyLimit) exclusion = "DailyLimit";
        }
        using var insert = Database.Command(c, """
            INSERT INTO ranking_match_events(match_id,user_a,user_b,ball,tier,version,settled_at,
                result_a,result_b,reason,exclusion,note)
            SELECT id,user_a,user_b,$2,ranking_tier,ranking_version,$3,$4,$5,$6,$7::text,nullif(ranking_note,'')
            FROM matches WHERE id=$1 ON CONFLICT (match_id) DO NOTHING
            """,receipt.MatchId,receipt.Ball,now,receipt.ResultA,receipt.ResultB,receipt.Reason,(object?)exclusion ?? DBNull.Value);
        if (insert.ExecuteNonQuery() == 0 || exclusion != null) return;

        var windows = new[] { RankingWindow.At("weekly", now), RankingWindow.At("monthly", now), RankingWindow.At("alltime", now) };
        var scores = new Dictionary<(Guid,string,int),RankingScore>();
        using (var query = Database.Command(c, """
            SELECT user_id,period,ball,rp,wins,draws,losses,streak,best_streak FROM ranking_totals
            WHERE user_id IN ($1,$2) AND ball IN (0,$3)
            AND (period,starts_at) IN (('weekly',$4),('monthly',$5),('alltime',$6))
            ORDER BY user_id,period,ball FOR UPDATE
            """,a,b,receipt.Ball,windows[0].Start,windows[1].Start,windows[2].Start))
        using (var reader = query.ExecuteReader()) {
            while (reader.Read())
                scores[(reader.GetGuid(0),reader.GetString(1),reader.GetInt32(2))] =
                    new(reader.GetInt64(3),reader.GetInt32(4),reader.GetInt32(5),reader.GetInt32(6),reader.GetInt32(7),reader.GetInt32(8));
        }

        using var batch = new NpgsqlBatch(c);
        foreach (var user in new[]{a,b}.Order())
        foreach (var window in windows)
        foreach (var ball in new[]{0,receipt.Ball}) {
            var before = scores.GetValueOrDefault((user,window.Period,ball));
            var change = before.Apply(policy!,tier,user == a ? receipt.ResultA : receipt.ResultB);
            var score = change.After;
            var update = new NpgsqlBatchCommand("""
                WITH updated AS (
                    INSERT INTO ranking_totals(period,starts_at,ball,user_id,rp,wins,draws,losses,streak,best_streak,reached_at)
                    VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11)
                    ON CONFLICT (period,starts_at,ball,user_id) DO UPDATE SET
                        rp=excluded.rp,wins=excluded.wins,draws=excluded.draws,losses=excluded.losses,
                        streak=excluded.streak,best_streak=excluded.best_streak,
                        reached_at=CASE WHEN ranking_totals.rp=excluded.rp THEN ranking_totals.reached_at ELSE excluded.reached_at END
                    RETURNING user_id,period,starts_at,ball,rp,streak
                )
                INSERT INTO ranking_changes(match_id,user_id,period,starts_at,ball,before_rp,base_points,bonus,delta,after_rp,streak)
                SELECT $12,user_id,period,starts_at,ball,$13,$14,$15,$16,rp,streak FROM updated
                """);
            foreach (var value in new object[]{window.Period, window.Start, ball, user, score.Rp, score.Wins,
                score.Draws,score.Losses,score.Streak,score.BestStreak,now,receipt.MatchId,
                change.Before,change.BasePoints,change.Bonus,change.Delta})
                update.Parameters.Add(new NpgsqlParameter { Value = value });
            batch.BatchCommands.Add(update);
        }
        batch.ExecuteNonQuery();
    }
}
