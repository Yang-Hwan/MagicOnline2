using System;
using System.Globalization;
using Assets.Scripts.Prack.BackSys.ChartData;

namespace Assets.Scripts.Often
{
    public static class MatchmakingCompatibility
    {
        // Isolate upgraded clients from older clients that join rooms by name only.
        public static readonly string Protocol = "pavilion-practice-physics-6-rules2-timeout4-charttarget1-contacts1-startorder2-cushionfx1-scorefx1-coins1-finishfoul1-equipment1-intro1-motion1" +
            Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.FollowThroughProfile.ProtocolSuffix;
        // The first Play build renames the existing APK version without changing the wire protocol.
        public static string GameVersion(string appVersion) =>
            (appVersion == "0.1.0" ? "0.1.01.20.02" : appVersion) + "." + Protocol;

        public static int SelectStartingSeat(bool rematch, int previousLoserSeat, int randomSeat)
        {
            if (randomSeat != 0 && randomSeat != 1) throw new ArgumentOutOfRangeException(nameof(randomSeat));
            return rematch && (previousLoserSeat == 0 || previousLoserSeat == 1)
                ? previousLoserSeat : randomSeat;
        }

        public static string RulesKey(SkillMatchData hall)
        {
            if (hall == null) throw new ArgumentNullException(nameof(hall));
            if (hall.HallIdx < 1 || (hall.MatchBall != 3 && hall.MatchBall != 4) ||
                hall.TargetHit < 1 || hall.MatchTotMin < 1 || hall.MatchCushion < 0 || hall.MatchCushion > 3)
                throw new ArgumentException("Invalid matchmaking room settings.");
            return string.Join(":", Array.ConvertAll(new long[] { hall.HallIdx, hall.MatchBall,
                hall.TargetHit, hall.MatchCushion, hall.MatchTotMin, hall.FinishMission, hall.PrizeCoin, hall.MaxCoin },
                value => value.ToString(CultureInfo.InvariantCulture)));
        }
    }
}
