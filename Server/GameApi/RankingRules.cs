namespace MagicOnline.GameApi;

public sealed record TierPoints(int Win, int Draw, int Lose);
public sealed record StreakBonus(int Wins, int Points);
public sealed record RankingPolicy(TierPoints[] Tiers, StreakBonus[] Bonuses, int DailyLimit, Guid[] ExcludedUsers)
{
    public void Validate()
    {
        if (Tiers is not { Length: 5 } || Tiers.Any(t => t.Win is < 0 or > 10000 ||
            t.Draw is < 0 or > 10000 || t.Lose is > 0 or < -10000))
            throw new ArgumentException("등급별 승·무는 0~10,000, 패는 -10,000~0 사이로 입력해 주세요.");
        if (Bonuses is not { Length: 4 } || Bonuses.Any(b => b.Wins is < 2 or > 10000 || b.Points is < 0 or > 10000)
            || Bonuses.Zip(Bonuses.Skip(1)).Any(p => p.First.Wins >= p.Second.Wins))
            throw new ArgumentException("연승 기준은 2~10,000 사이에서 오름차순으로, 보너스는 0~10,000으로 입력해 주세요.");
        if (DailyLimit is < 1 or > 1000) throw new ArgumentException("하루 반영 경기 수는 1~1,000 사이로 입력해 주세요.");
        if (ExcludedUsers.Length > 500 || ExcludedUsers.Contains(Guid.Empty))
            throw new ArgumentException("제외할 회원은 최대 500명입니다.");
    }
}

public readonly record struct RankingWindow(string Period, DateTimeOffset Start, DateTimeOffset? End)
{
    public static DateTimeOffset DayStart(DateTimeOffset now) =>
        new DateTimeOffset(now.ToOffset(TimeSpan.FromHours(9)).Date, TimeSpan.FromHours(9)).ToUniversalTime();

    public static RankingWindow At(string period, DateTimeOffset now)
    {
        var day = DayStart(now).ToOffset(TimeSpan.FromHours(9));
        var start = period switch {
            "weekly" => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
            "monthly" => day.AddDays(1 - day.Day),
            "alltime" => DateTimeOffset.UnixEpoch,
            _ => throw new ApiFault(400, "InvalidRankingPeriod")
        };
        return new(period, start.ToUniversalTime(), period switch {
            "weekly" => start.AddDays(7).ToUniversalTime(),
            "monthly" => start.AddMonths(1).ToUniversalTime(),
            _ => null
        });
    }
}

public readonly record struct RankingScore(long Rp, int Wins, int Draws, int Losses, int Streak, int BestStreak)
{
    public RankingChange Apply(RankingPolicy policy, int tier, string result)
    {
        checked {
            var points = policy.Tiers[tier];
            var basePoints = result switch {
                "Win" => points.Win, "Draw" => points.Draw, "Lose" => points.Lose,
                _ => throw new ArgumentException("Invalid ranking result.")
            };
            int streak = result == "Win" ? Streak + 1 : 0;
            int bonus = policy.Bonuses.LastOrDefault(b => b.Wins <= streak)?.Points ?? 0;
            var next = new RankingScore(Math.Max(0, Rp + basePoints + bonus),
                Wins + (result == "Win" ? 1 : 0), Draws + (result == "Draw" ? 1 : 0),
                Losses + (result == "Lose" ? 1 : 0), streak, Math.Max(streak, BestStreak));
            return new RankingChange(Rp, basePoints, bonus, next);
        }
    }
}
public readonly record struct RankingChange(long Before, int BasePoints, int Bonus, RankingScore After)
{
    public long Delta => After.Rp - Before;
}
