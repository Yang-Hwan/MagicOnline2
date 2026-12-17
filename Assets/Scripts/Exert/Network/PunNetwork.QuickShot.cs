using Assets.Scripts.Exert.Match;
using Assets.Scripts.Prack.BackSys.GameData;
using UnityEngine;

namespace Assets.Scripts.Exert.Network
{
    public partial class PunNetwork
    {
        int pendingQuickSerial, pendingQuickElapsed = -1, pendingQuickTurn;
        int quickShotElapsedMs = -1, quickShotTurnMs, quickMotionSerial = -1;
        bool quickWindowOpen;
        public bool HasQuickShotBonus => HasScoreCoins && !IsFriendly && !IsGuildWar &&
            historyOffer.match.Rules.Version >= 4;
        int QuickShotElapsedForAward => HasQuickShotBonus &&
            ScoreCoinLedger.QualifiesQuickShot(quickShotElapsedMs, quickShotTurnMs) ? quickShotElapsedMs : -1;
        int QuickShotTurnForAward => QuickShotElapsedForAward >= 0 ? quickShotTurnMs : 0;

        void ResetQuickShot()
        {
            pendingQuickSerial = pendingQuickTurn = quickShotTurnMs = 0;
            pendingQuickElapsed = quickShotElapsedMs = quickMotionSerial = -1;
            quickWindowOpen = false;
        }
        public void BeginQuickShotWindow()
        {
            pendingQuickSerial = pendingQuickTurn = 0; pendingQuickElapsed = -1;
            quickShotElapsedMs = -1; quickShotTurnMs = 0;
            quickWindowOpen = HasQuickShotBonus && !historyEnded;
        }
        // Both players use the accepted release timestamp, not their local HUD frame.
        void CaptureQuickShotRelease(int elapsed)
        {
            var coach = PoolCoach.Instance;
            if (!quickWindowOpen || !HasQuickShotBonus || historyEnded || !coach.isMatchTimePlay) return;
            int turn = Mathf.RoundToInt(coach.maxPlayTime * 1000);
            ReceiveQuickShotTiming(legacyShotSerial + 1, elapsed, turn);
            quickWindowOpen = false;
        }
        void LatchQuickShotTiming(int serial)
        {
            quickShotElapsedMs = pendingQuickSerial == serial ? pendingQuickElapsed : -1;
            quickShotTurnMs = pendingQuickSerial == serial ? pendingQuickTurn : 0;
            quickWindowOpen = false;
        }
        // Photon authenticates the shooting peer. Terminal contact replay carries the same facts
        // so scoring cannot race a late presentation RPC. Settlement replays the exact integer rule.
        bool ReceiveQuickShotTiming(int serial, int elapsed, int turn)
        {
            if (!HasQuickShotBonus || historyEnded || serial < legacyShotSerial || serial > legacyShotSerial + 1 ||
                elapsed < 0 || elapsed > 300000 || turn <= 0 || turn > 300000) return false;
            if (pendingQuickSerial == serial && (pendingQuickElapsed != elapsed || pendingQuickTurn != turn)) return false;
            pendingQuickSerial = serial; pendingQuickElapsed = elapsed; pendingQuickTurn = turn;
            if (serial == legacyShotSerial) { quickShotElapsedMs = elapsed; quickShotTurnMs = turn; }
            return true;
        }
        void PresentQuickShotBonus(int playerId, long bonus)
        {
            if (!HasQuickShotBonus || bonus <= 0 || quickMotionSerial == legacyShotSerial) return;
            quickMotionSerial = legacyShotSerial;
            var panel = Assets.Scripts.Sight.Surface.Pavilion.PnlMatch.Instance;
            if (panel && panel.isActiveAndEnabled) panel.ShowQuickShotBonus(playerId, bonus);
        }
    }
}
