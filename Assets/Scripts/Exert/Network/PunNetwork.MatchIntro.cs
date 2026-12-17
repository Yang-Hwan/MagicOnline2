using System;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Photon.Pun;

namespace Assets.Scripts.Exert.Network
{
    public partial class PunNetwork
    {
        bool localIntroReady, peerIntroReady;
        double introAt;
        Action introComplete;
        void ResetMatchIntro()
        {
            localIntroReady = peerIntroReady = false; introAt = 0; introComplete = null;
        }
        public void BeginMatchIntro(Action complete)
        {
            if (localIntroReady || historyEnded) return;
            localIntroReady = true; introComplete = complete;
            view.RPC(nameof(MatchIntroReadyRPC), RpcTarget.Others, LegacyMatchId);
            TryCommitMatchIntro();
        }
        [PunRPC] void MatchIntroReadyRPC(string id, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId ||
                info.Sender.ActorNumber != (historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0)) return;
            peerIntroReady = true; TryCommitMatchIntro();
        }
        void TryCommitMatchIntro()
        {
            if (!localIntroReady || !peerIntroReady || introAt > 0 || historyPlayer.SeatNo != 0) return;
            introAt = PhotonNetwork.Time + .5;
            view.RPC(nameof(MatchIntroCommitRPC), RpcTarget.Others, LegacyMatchId, introAt);
            PlayMatchIntro();
        }
        [PunRPC] void MatchIntroCommitRPC(string id, double at, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || !localIntroReady || introAt > 0 || id != LegacyMatchId ||
                info.Sender.ActorNumber != historyOffer.actor0 || double.IsNaN(at) || double.IsInfinity(at) ||
                at > PhotonNetwork.Time + 10 || at < PhotonNetwork.Time - 30) return;
            introAt = at; PlayMatchIntro();
        }
        void PlayMatchIntro()
        {
            string id = LegacyMatchId;
            MatchPhaseMotion.StartOpening(() => {
                if (historyEnded || LegacyMatchId != id) return;
                var done = introComplete; introComplete = null;
                if (done == null) return;
                if (IsFriendly) done();
                else ConfirmTableEntry(historyOffer, done);
            }, introAt, () => PhotonNetwork.Time);
        }

        // Both table scenes, the ball scatter and the synchronized introduction
        // must finish before either seat can confirm entry to the game server.
        async void ConfirmTableEntry(HistoryStartOffer offer, Action begin)
        {
            string id = offer.match.MatchId;
            var history = BackendMatchHistory.Instance;
            try
            {
                var state = await history.EnterTableAsync(id, () => Preparing(offer) && !applicationPaused);
                if (!Preparing(offer)) return;
                LoadScoreCoins(id, state);
                // This device has the approved wallet snapshot. Wait for the
                // other device's first TurnOpenedRPC before sending heartbeats.
                BeginQuickShotWindow();
            }
            catch (Exception e)
            {
                if (!this || historyOffer != offer || historyEnded || historyActivated) return;
                UnityEngine.Debug.LogWarning($"[MatchStart] table entry {id}: {e.Message}");
                FailPreparation("TableEntryFailed");
                return;
            }
            begin();
        }

        void StartConfirmedTable()
        {
            if (historyActivated || historyEnded || !HasLegacyMatch) return;
            historyActivated = true;
            historyOffer.match.Status = "Playing";
            historyOffer.match.StartedAt = BackendMatchHistory.Now;
            BackendMatchHistory.Instance.Track(LegacyMatchId);
            StartLegacyClock(Assets.Scripts.Exert.Match.PoolCoach.Instance.timeMatchSec);
        }
    }
}
