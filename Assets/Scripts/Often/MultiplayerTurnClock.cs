using System;

namespace Assets.Scripts.Often
{
    // The first opening message in Photon delivery order fixes the clock for both
    // players. No progress packet, focus change or repeated opening can restart it.
    public sealed class MultiplayerTurnClock
    {
        public enum Result { Ignored, Released, Expired }
        public int Revision { get; private set; }
        public int Shooter { get; private set; }
        public int DurationMs { get; private set; }
        public int ReleaseMs { get; private set; }
        public bool Running { get; private set; }
        public bool Requested { get; private set; }
        public Result Decision { get; private set; }
        public bool ShotStarted { get; private set; }
        public bool ShotInProgress => Decision == Result.Released && finishedSeats != 3;
        public bool ReleasePending => Running && Requested && requestedRelease;
        int startedAt, elapsed, pendingStart, pendingDuration, pendingSeat = -1;
        int requestedAt, requestedElapsed, finishedSeats;
        bool requestedRelease, shooterChangesTurn;

        public void Begin(int shooter, int durationMs)
        {
            Revision++;
            Shooter = shooter;
            DurationMs = Math.Max(1, durationMs);
            Decision = Result.Ignored;
            Running = Requested = ShotStarted = false;
            elapsed = ReleaseMs = finishedSeats = 0;
            if (pendingSeat == shooter) Open(Revision, shooter, pendingStart, pendingDuration);
            pendingSeat = -1;
        }

        public void Open(int revision, int shooter, int sentAt, int durationMs = 0)
        {
            // A peer can finish the previous shot's presentation first.
            if (revision == Revision + 1 && pendingSeat < 0)
            {
                pendingSeat = shooter;
                pendingStart = sentAt;
                pendingDuration = durationMs;
                return;
            }
            if (revision != Revision || shooter != Shooter || Running || Decision != Result.Ignored) return;
            startedAt = sentAt;
            if (durationMs > 0) DurationMs = durationMs;
            Running = true;
        }

        // Photon timestamps wrap. Only subtract two timestamps from the same turn.
        public int ElapsedMs(int now)
        {
            if (Running) elapsed = Math.Max(elapsed, Math.Min(DurationMs, unchecked(now - startedAt)));
            return elapsed;
        }

        // Do not announce a foul while an on-time release may still be in flight.
        // The real cutoff below always uses the unrounded clock.
        public int DisplayElapsedMs(int now)
        {
            int value = ElapsedMs(now);
            if (!Running) return value;
            return ReleasePending ? requestedElapsed : Math.Min(value, DurationMs - 1);
        }

        public int RemainingSeconds(int now) => (DurationMs - DisplayElapsedMs(now) + 999) / 1000;

        public bool Request(int now, bool release)
        {
            if (!Running || release != (ElapsedMs(now) < DurationMs)) return false;
            // A clock correction between sampling and PUN stamping a timeout can
            // make it premature. Never let a rejected request strand both clocks.
            if (Requested && (release || unchecked(now - requestedAt) < 1000)) return false;
            Requested = true;
            requestedRelease = release;
            requestedAt = now;
            requestedElapsed = elapsed;
            return true;
        }

        public Result Resolve(int revision, int senderSeat, bool release, int sentAt)
        {
            if (!Running || revision != Revision || (release && senderSeat != Shooter)) return Result.Ignored;
            int age = unchecked(sentAt - startedAt);
            if (!release && age < DurationMs) return Result.Ignored;
            Running = false;
            ReleaseMs = Math.Max(0, Math.Min(age, DurationMs));
            elapsed = ReleaseMs;
            Decision = release && age < DurationMs ? Result.Released : Result.Expired;
            return Decision;
        }

        public bool StartShot(int revision)
        {
            if (revision != Revision || !ShotInProgress || ShotStarted) return false;
            ShotStarted = true;
            return true;
        }

        // The observing device may still be replaying the shot when the shooter
        // reports its result. Advance once, after both have judged the same shot.
        public bool FinishShot(int revision, int seat, bool changeTurn, out bool switchPlayers)
        {
            switchPlayers = false;
            if (revision != Revision || !ShotInProgress || (seat != 0 && seat != 1)) return false;
            int bit = 1 << seat;
            if ((finishedSeats & bit) != 0) return false;
            if (seat == Shooter) shooterChangesTurn = changeTurn;
            finishedSeats |= bit;
            if (finishedSeats != 3) return false;
            switchPlayers = shooterChangesTurn;
            return true;
        }
    }
}
