using Assets.Scripts.Exert.Match;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Pavilion;
using Assets.Scripts.Sight.Vital.Pavilion;
using Photon.Pun;
using UnityEngine;

namespace Assets.Scripts.Exert.Network
{
    public partial class PunNetwork
    {
        MultiplayerTurnClock turnClock = new MultiplayerTurnClock();
        Impulse acceptedImpulse;
        int introReadySeats;
        MatchReturnWindow localReturn = new MatchReturnWindow(), peerReturn = new MatchReturnWindow();
        bool applicationPaused;

        void ResetTurnClock()
        {
            turnClock = new MultiplayerTurnClock();
            introReadySeats = 0;
            acceptedImpulse = default;
            localReturn = new MatchReturnWindow();
            peerReturn = new MatchReturnWindow();
        }

        bool IsTurnParticipant(string id, PhotonMessageInfo info)
        {
            return HasLegacyMatch && !historyEnded && id == LegacyMatchId && info.Sender != null &&
                (info.Sender.ActorNumber == historyOffer.actor0 || info.Sender.ActorNumber == historyOffer.actor1);
        }

        public void BeginTurnClock(float seconds)
        {
            if (!HasLegacyMatch || historyEnded || timeoutPreparing || (!historyActivated && turnClock.Revision != 0)) return;
            int shooter = PoolLogic.controlInNetwork ? LegacyLocalSeat : 1 - LegacyLocalSeat;
            turnClock.Begin(shooter, Mathf.RoundToInt(seconds * 1000));
            if (!turnClock.Running)
                view.RPC(nameof(TurnOpenedRPC), RpcTarget.AllViaServer, LegacyMatchId, turnClock.Revision, shooter, turnClock.DurationMs);
        }

        int TurnSender(PhotonMessageInfo info) => info.Sender.ActorNumber == historyOffer.actor0 ? 0 : 1;

        [PunRPC] void TurnOpenedRPC(string id, int revision, int shooter, int duration, PhotonMessageInfo info)
        {
            if (!IsTurnParticipant(id, info) || shooter < 0 || shooter > 1 || duration <= 0 || duration > 300000) return;
            // The opening animation can finish on different frames. Subsequent
            // turns already start inside the same ordered expiry or finish event.
            if (revision == 1)
            {
                introReadySeats |= 1 << TurnSender(info);
                if (introReadySeats != 3) return;
            }
            turnClock.Open(revision, shooter, info.SentServerTimestamp, duration);
            if (revision == 1 && turnClock.Running) StartConfirmedTable();
        }

        public float TurnProgress => turnClock.DurationMs > 0
            ? (float)turnClock.DisplayElapsedMs(PhotonNetwork.ServerTimestamp) / turnClock.DurationMs : 0;
        public bool WaitingForTurnShot => HasLegacyMatch && !BlockLegacyShots && turnClock.ReleasePending;
        public bool HasTurnClock => HasLegacyMatch && turnClock.Revision > 0;
        internal bool IsPlayingTurnShot(MultiplayerTurnClock clock, int revision) =>
            HasLegacyMatch && !historyEnded && !timeoutCommitted && clock == turnClock &&
            clock.Revision == revision && clock.ShotInProgress &&
            (clock.Shooter == LegacyLocalSeat) == PoolLogic.controlInNetwork;

        bool MatchExpiredAt(int stamp) => matchDeadline > 0 &&
            unchecked(stamp - (int)(long)System.Math.Round(matchDeadline * 1000)) >= 0;

        // Submit the exact impulse with the decision. Neither client can start
        // physics from an independent, unversioned StartSimulate message.
        public void RequestTurnShot(Impulse shot)
        {
            int now = PhotonNetwork.ServerTimestamp;
            if (!HasLegacyMatch || BlockLegacyShots || applicationPaused || !PoolLogic.controlInNetwork ||
                turnClock.Shooter != LegacyLocalSeat || !PoolCoach.Instance.calculateTime ||
                PoolLogic.gameState.gameIsComplete || MatchExpiredAt(now) || !turnClock.Request(now, true)) return;
            SendTurnDecision(true, shot);
        }

        void SendTurnDecision(bool release, Impulse shot)
        {
            view.RPC(nameof(TurnDecisionRPC), RpcTarget.AllViaServer, LegacyMatchId, turnClock.Revision,
                release, shot.point, shot.impulse, shot.id, shot.followThrough, shot.spinPersistence);
        }

        [PunRPC] void TurnDecisionRPC(string id, int revision, bool release, Vector3 point, Vector3 force,
            int ball, float follow, float spin, PhotonMessageInfo info)
        {
            if (!IsTurnParticipant(id, info) || BlockLegacyShots || MatchExpiredAt(info.SentServerTimestamp)) return;
            if (release && (ball < 0 || ball >= historyOffer.match.MatchBall ||
                !float.IsFinite(point.sqrMagnitude) || !float.IsFinite(force.sqrMagnitude) ||
                !float.IsFinite(follow) || !float.IsFinite(spin))) return;
            var decision = turnClock.Resolve(revision, TurnSender(info), release, info.SentServerTimestamp);
            if (decision == MultiplayerTurnClock.Result.Released)
            {
                acceptedImpulse = new Impulse(point, force, Vector3.zero, ball, follow, spin);
                CaptureQuickShotRelease(turnClock.ReleaseMs);
                PoolCoach.Instance.StopTimerAtShotRelease();
            }
            else if (decision == MultiplayerTurnClock.Result.Expired)
            {
                Debug.Log($"[TurnClock] expired turn={revision} shooter={turnClock.Shooter} release={release}");
                PoolCoach.Instance.ExpireNetworkTurn();
            }
        }

        public void NotifyTurnFinished(bool changeTurn)
        {
            if (!HasLegacyMatch || historyEnded || !turnClock.ShotStarted || !turnClock.ShotInProgress) return;
            view.RPC(nameof(TurnFinishedRPC), RpcTarget.AllViaServer, LegacyMatchId, turnClock.Revision, changeTurn);
        }

        [PunRPC] void TurnFinishedRPC(string id, int revision, bool changeTurn, PhotonMessageInfo info)
        {
            if (!IsTurnParticipant(id, info) ||
                !turnClock.FinishShot(revision, TurnSender(info), changeTurn, out bool switchPlayers) ||
                BlockLegacyShots || PoolLogic.gameState.gameIsComplete) return;
            opponenWaitingForYourTurn = true;
            var panel = PnlMatch.Instance;
            if (panel) panel.CompleteNetworkTurn(switchPlayers);
        }

        void TickTurnClock()
        {
            if (!HasLegacyMatch || historyEnded || applicationPaused) return;
            if (peerReturn.CanConfirmTimeout(PhotonNetwork.ServerTimestamp))
            {
                FinishPeerDeparture();
                return;
            }
            if (turnClock.ShotInProgress && !turnClock.ShotStarted)
            {
                // The previous animation may be completing on this frame. Keep
                // the accepted shot until the table is able to consume it once.
                var panel = PnlMatch.Instance;
                if (panel && panel.isActiveAndEnabled && !panel.LegacyShotBusy)
                    panel.PlayTurnShot(this, turnClock, acceptedImpulse);
            }
            int now = PhotonNetwork.ServerTimestamp;
            if (!BlockLegacyShots && turnClock.Running && PoolCoach.Instance.calculateTime &&
                !MatchExpiredAt(now) && turnClock.Request(now, false))
                SendTurnDecision(false, default);
        }

        // Photon can keep the socket alive while Unity no longer runs game frames.
        void OnApplicationPause(bool paused)
        {
            if (applicationPaused == paused) return;
            applicationPaused = paused;
            if (!HasLegacyMatch || historyEnded || turnClock.Revision == 0) return;
            bool allowed = localReturn.SetAway(paused, PhotonNetwork.ServerTimestamp);
            if (paused || allowed)
                view.RPC(nameof(MatchActivityRPC), RpcTarget.Others, LegacyMatchId, paused);
            if (!allowed) LeaveMatch();
            PhotonNetwork.SendAllOutgoingCommands();
        }

        [PunRPC] void MatchActivityRPC(string id, bool away, PhotonMessageInfo info)
        {
            if (!IsTurnParticipant(id, info) || info.Sender.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber) return;
            if (!peerReturn.SetAway(away, info.SentServerTimestamp)) FinishPeerDeparture();
        }

        void FinishPeerDeparture()
        {
            // Use the existing departure flow. Only the backend settles a ranked match.
            AbortLegacyHistory("OpponentLeft");
            CallNetworkState(NetworkState.OpponentLeftRoom);
        }

        public bool TryGetReturnNotice(out int returnSeconds, out int turnSeconds, out bool ownTurn, out int departures)
        {
            returnSeconds = turnSeconds = -1;
            ownTurn = false;
            departures = peerReturn.Departures;
            if (!peerReturn.Away || !HasLegacyMatch || BlockLegacyShots) return false;
            int now = PhotonNetwork.ServerTimestamp;
            returnSeconds = peerReturn.Remaining(now);
            ownTurn = turnClock.Shooter == LegacyLocalSeat;
            if (turnClock.Running) turnSeconds = turnClock.RemainingSeconds(now);
            if (matchDeadline > 0) turnSeconds = Mathf.Min(turnSeconds, Mathf.CeilToInt((float)LegacySecondsRemaining));
            return true;
        }
    }
}
