using System;

namespace Assets.Scripts.Often
{
    // Each participant gets a separate allowance for this match, not each turn.
    public sealed class MatchReturnWindow
    {
        public const int LimitSeconds = 10;
        public const int AllowedReturns = 2;
        // Let a return sent just before the deadline arrive. SetAway still checks
        // its send timestamp against the original ten seconds.
        const int DeliveryAllowanceMs = 500;
        public int Departures { get; private set; }
        public bool Away { get; private set; }
        int since;

        public int Remaining(int now)
        {
            if (!Away) return -1;
            if (Departures > AllowedReturns) return 0;
            return Math.Max(0, LimitSeconds - Math.Max(0, unchecked(now - since)) / 1000);
        }

        public bool CanConfirmTimeout(int now) => Away &&
            unchecked(now - since) >= LimitSeconds * 1000 + DeliveryAllowanceMs;

        public bool SetAway(bool away, int now)
        {
            if (Remaining(now) == 0) return false;
            if (Away == away) return true;
            Away = away;
            if (away)
            {
                since = now;
                Departures++;
            }
            return Departures <= AllowedReturns;
        }
    }
}
