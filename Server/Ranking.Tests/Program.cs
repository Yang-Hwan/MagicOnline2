using MagicOnline.GameApi;

var policy = new RankingPolicy([new(10,2,-3), new(15,3,-5), new(20,4,-8), new(30,5,-12), new(50,8,-20)],
    [new(2,2), new(3,5), new(5,10), new(10,20)], 3, []);
policy.Validate();
var score = new RankingScore(40,2,0,0,2,2);
var third = score.Apply(policy, 2, "Win");
Check(third.After.Rp == 65 && third.Delta == 25 && third.After.BestStreak == 3, "third win");
var loss = (score with { Rp = 3 }).Apply(policy, 2, "Lose");
Check(loss.Delta == -3 && loss.After.Rp == 0 && loss.After.Streak == 0 && loss.After.BestStreak == 2, "floor and loss");
Check(score.Apply(policy, 2, "Draw").After == new RankingScore(44,2,1,0,0,2), "draw resets streak");
score = default;
foreach (int expected in new[] {0,2,5,5,10,10,10,10,10,20,20}) {
    var change = score.Apply(policy, 0, "Win");
    Check(change.Bonus == expected, $"bonus at win {score.Wins + 1}");
    score = change.After;
}
var kst = new DateTimeOffset(2024,1,1,0,0,0,TimeSpan.FromHours(9));
foreach (string period in new[]{"weekly","monthly"}) {
    var before = RankingWindow.At(period, kst.AddMilliseconds(-1));
    var after = RankingWindow.At(period, kst);
    Check(before.End == kst && after.Start == kst && after.Start.Offset == TimeSpan.Zero, period+" KST year boundary");
}
Check(RankingWindow.At("monthly",kst.AddMonths(1)).End == kst.AddMonths(2), "leap month");
Check(RankingWindow.At("alltime",kst) == RankingWindow.At("alltime",kst.AddYears(10)), "fixed alltime key");
if (args.Contains("--integration")) await RankingIntegration.Run(Check);

static void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}
