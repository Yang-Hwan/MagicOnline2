namespace Assets.Scripts.Often
{
    // Restores and repeated HUD/network updates establish state without announcing a new turn.
    public sealed class TurnChangeGate
    {
        int previous = -1;
        public void Reset(int seat) { previous = seat; }
        public bool Observe(int seat, bool live)
        {
            bool changed = previous >= 0 && previous <= 1 && previous != seat && seat >= 0 && seat <= 1;
            previous = seat;
            return live && changed;
        }
    }
}
