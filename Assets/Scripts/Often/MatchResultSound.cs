namespace Assets.Scripts.Often
{
    public static class MatchResultSound
    {
        public const float Duration = 3.5f;
        public static bool IsMusic(string clip) => clip == nameof(SoundCue.ResultVictoryMusic) ||
            clip == nameof(SoundCue.ResultDefeatMusic) || clip == nameof(SoundCue.ResultDrawMusic);

        // The result comes from the confirmed outcome, never from the displayed points.
        public static SoundCue Line(int outcome, InningScoreHistory history, int target, int self, bool forfeit)
        {
            if (outcome == 0) return SoundCue.ResultDrawLine;
            bool win = outcome > 0;
            var normal = win ? SoundCue.ResultWinNormal : SoundCue.ResultLossNormal;
            if (forfeit || target <= 0 || history == null || self < 0 || self > 1) return normal;
            int winner = win ? self : 1-self, loser = 1-winner;
            int won = history.Total(winner), lost = history.Total(loser);
            if (won < lost || won <= 0) return normal;
            // Both players reached the four-ball finishing mission. Extra finish
            // points may be hidden from the HUD or included in practice totals.
            bool close = lost >= target-1;
            if (lost >= target) return win ? SoundCue.ResultWinClose : SoundCue.ResultLossClose;

            // Walk backwards in actual visit order, including games where seat 1 broke.
            int w = history.Count(winner), l = history.Count(loser);
            int seat = history.Active;
            while (w+l > 0 && (seat == 0 || seat == 1))
            {
                if (seat == winner && w > 0) won -= history.Score(winner,--w).GetValueOrDefault();
                else if (seat == loser && l > 0) lost -= history.Score(loser,--l).GetValueOrDefault();
                else break;
                if (lost > won && lost*10 >= target*7)
                    return win ? SoundCue.ResultWinReversal : SoundCue.ResultLossReversal;
                seat = 1-seat;
            }
            if (close) return win ? SoundCue.ResultWinClose : SoundCue.ResultLossClose;
            if (history.Total(loser)*10 <= target*4) return win ? SoundCue.ResultWinWide : SoundCue.ResultLossWide;
            return normal;
        }
    }
}
