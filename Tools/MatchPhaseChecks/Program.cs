using System;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.ChartData;

static class Program
{
    static int checks;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
    static MatchStartSession Session(int seat)
    {
        var hall = new SkillMatchData { HallIdx = 1, MatchBall = 3, TargetHit = 5, MatchCushion = 3, MatchTotMin = 5 };
        var s = new MatchStartSession("match", "rules", MatchConfiguration.Online(hall, "A", "B", 0, seat, 30), 1, 2, 0);
        s.AcceptConfiguration(1, "match", "rules"); s.AcceptConfiguration(2, "match", "rules");
        return s;
    }
    static void Main()
    {
        var host = Session(0); var peer = Session(1);
        foreach (var s in new[] { host, peer })
        {
            s.MarkSceneReady(1, "match", "rules");
            Check(!s.CommitStart(1, "match", 100.5), "Cannot begin before peer loads");
            s.MarkSceneReady(2, "match", "rules");
            Check(!s.CommitStart(2, "match", 100.5), "Only authority schedules presentation");
            Check(!s.CommitStart(1, "stale", 100.5), "Reject stale match clock");
            Check(!s.CommitStart(1, "match", double.NaN), "Reject NaN");
            Check(!s.CommitStart(1, "match", double.PositiveInfinity), "Reject infinity");
            Check(s.Phase == MatchStartPhase.Ready, "Rejected commits leave session ready");
            Check(s.CommitStart(1, "match", 100.5), "Valid schedule rejected");
            Check(!s.CommitStart(1, "match", 200), "Duplicate commit restarts READY");
            Check(s.PresentationStartTime == 100.5, "Clock changed after duplicate");
        }
        Check(host.PresentationStartTime == peer.PresentationStartTime, "Replicas use different start clocks");
        Check(host.Suspend() && host.Resume(1, "match") && host.PresentationStartTime == 100.5,
            "Reconnect must preserve original presentation schedule");
        var rematch = Session(0);
        Check(rematch.PresentationStartTime == 0, "New session inherited previous intro");
        rematch.Abort("cancelled");
        Check(!rematch.CommitStart(1, "match", 300), "Cancelled session began playback");
        Console.WriteLine("PASS " + checks + " match start protocol checks");
    }
}
