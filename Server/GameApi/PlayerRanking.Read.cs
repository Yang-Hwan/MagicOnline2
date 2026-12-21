namespace MagicOnline.GameApi;

public sealed record RankingRow(long Rank, Guid PlayerId, string NickName, int AvatarIdx,
    int Wins, int Draws, int Losses, decimal WinRate, long Rp, int Streak, int BestStreak, string Portrait, int? Movement = null);
public sealed record RankingBoard(string Period, string Ball, DateTimeOffset Start, DateTimeOffset? End,
    DateTimeOffset AsOf, IReadOnlyList<RankingRow> Top, RankingRow? Me);

public sealed partial class PlayerRanking
{
    // Exercise the same read path as the clients without logging any player data.
    internal async Task LogStartup(GameData data, ILogger logger)
    {
        var board = await Board("alltime", "all", 1, null, DateTimeOffset.UtcNow);
        var halls = await data.Chart("SkillMatch");
        var counts = new int[5];
        int defaults = 0;
        foreach (var hall in halls.EnumerateArray()) {
            int tier = ReadTier(hall.GetRawText(), out var note);
            counts[tier]++;
            if (note == "DefaultTier") defaults++;
        }
        logger.LogInformation("Player ranking ready. Start UTC {Start}, halls by tier 0-4 [{Tiers}], fallback to tier 0: {Defaults}",
            board.Start.ToString("O"), string.Join(",", counts), defaults);
    }

    public static int BallNumber(string ball) => ball switch {
        "all" => 0, "3" => 3, "4" => 4, _ => throw new ApiFault(400, "InvalidRankingBall")
    };

    public async Task<RankingBoard> Board(string period, string ball, int limit, Guid? member, DateTimeOffset now)
    {
        if (limit is < 1 or > 100) throw new ApiFault(400, "InvalidRankingLimit");
        var window = RankingWindow.At(period,now);
        int number = BallNumber(ball);
        await using var c = await db.Source.OpenConnectionAsync();
        var start = window.Start;
        if (period == "alltime") {
            await using var launch = Database.Command(c,"SELECT min(starts_at) FROM ranking_policies");
            start = new DateTimeOffset((DateTime)(await launch.ExecuteScalarAsync())!);
        }

        // Rank the full participant set before selecting the first page and the caller.
        await using var query = Database.Command(c, """
            WITH ranked AS (
                SELECT row_number() OVER (ORDER BY t.rp DESC,t.wins DESC,
                    t.wins::numeric/(t.wins+t.draws+t.losses) DESC,t.reached_at,t.user_id) AS place,
                    t.user_id,t.wins,t.draws,t.losses,t.rp,t.streak,t.best_streak
                FROM ranking_totals t JOIN users u ON u.id=t.user_id
                WHERE period=$1 AND starts_at=$2 AND ball=$3 AND NOT u.disabled AND u.deleted_at IS NULL
            )
            SELECT r.place,r.user_id,u.nickname,u.avatar_idx,r.wins,r.draws,r.losses,
                round(100.0*r.wins/(r.wins+r.draws+r.losses),1),r.rp,r.streak,r.best_streak,
                coalesce(nullif(em.asset_key,''),p.thumbnail,'')
            FROM ranked r JOIN users u ON u.id=r.user_id
            LEFT JOIN shop_available_equipment e ON e.user_id=u.id AND e.slot='Character'
            LEFT JOIN shop_products p ON p.id=e.product_id
            LEFT JOIN shop_character_emotions em ON em.product_id=e.product_id AND em.emotion='기본'
            WHERE r.place<=$4 OR r.user_id=$5 ORDER BY r.place
            """,period,window.Start,number,limit,member ?? Guid.Empty);
        var rows = new List<RankingRow>();
        RankingRow? me = null;
        await using var reader = await query.ExecuteReaderAsync();
        while (await reader.ReadAsync()) {
            var row = new RankingRow(reader.GetInt64(0),reader.GetGuid(1),reader.GetString(2),reader.GetInt32(3),
                reader.GetInt32(4),reader.GetInt32(5),reader.GetInt32(6),reader.GetDecimal(7),
                reader.GetInt64(8),reader.GetInt32(9),reader.GetInt32(10),reader.GetString(11));
            if (row.Rank <= limit) rows.Add(row);
            if (row.PlayerId == member) me = row;
        }
        return new(period,ball,start,window.End,now,rows,me);
    }
}
