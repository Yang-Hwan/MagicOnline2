using System;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Match;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Photon.Pun;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace Assets.Scripts.Exert.Network
{
    public partial class PunNetwork
    {
        [Serializable] sealed class HistoryStartOffer
        {
            public string requestId, rulesKey, name0, name1;
            public int actor0, actor1;
            public int startingSeat = -1;
            public MatchHistoryData match;
        }
        HistoryStartOffer historyOffer;
        string friendlyHostWinner;
        UserMatchHistoryData historyPlayer;
        string historyStartRequest;
        // The table scene must load before the server can start a counted game.
        bool historyStarted, historyActivated, historyEnded;
        public bool AwaitingTableEntry => historyStarted && !historyActivated && historyOffer != null;
        public string StartNotice => BackendMatchHistory.Instance.StartRetryNotice ??
            (AwaitingTableEntry && !historyEnded && localIntroReady && introComplete == null ? "상대의 경기 시작을 기다리고 있습니다" : null);
        ScoreCoinLedger scoreCoins;
        ScoreCoinLedger previewScoreCoins;
        ScoreCoinLedger DisplayedScoreCoins => previewScoreCoins ?? scoreCoins;
        public bool HasScoreCoins => HasLegacyMatch && scoreCoins != null;
        public long SelfCoinBalance => historyPlayer.SeatNo == 0 ? DisplayedScoreCoins.BalanceA : DisplayedScoreCoins.BalanceB;
        public long OtherCoinBalance => historyPlayer.SeatNo == 0 ? DisplayedScoreCoins.BalanceB : DisplayedScoreCoins.BalanceA;
        public long SelfCoinGain => historyPlayer.SeatNo == 0 ? DisplayedScoreCoins.NetA : -DisplayedScoreCoins.NetA;
        public string ScoringCoinEvents => scoreCoins?.Events ?? "";
        public int CoinWinnerPlayer => !HasScoreCoins || scoreCoins.BustWinner < 0 ? -1 :
            scoreCoins.BustWinner == historyPlayer.SeatNo ? PoolPlayer.mainPlayer.playerId : PoolPlayer.otherPlayer.playerId;
        public void AddScoringCoins(int playerId, int scoreBefore, int firstStreak, int points)
        {
            if (!HasScoreCoins || historyEnded || points <= 0 || scoreCoins.LastShot == legacyShotSerial || scoreCoins.BustWinner >= 0) return;
            // Three-ball banks retain their full bonus; preserve the existing four-ball cap.
            if (historyOffer.match.MatchBall != 3) points = Math.Min(points, Math.Max(0, historyOffer.match.Rules.TargetScore - scoreBefore));
            if (points <= 0 || scoreBefore >= historyOffer.match.Rules.TargetScore) return; // Finish missions do not award scoring coins.
            int seat = playerId == PoolPlayer.mainPlayer.playerId ? historyPlayer.SeatNo : 1 - historyPlayer.SeatNo;
            scoreCoins.Add(legacyShotSerial, seat, firstStreak, points, historyOffer.match.MatchBall == 3 && points == 2,
                QuickShotElapsedForAward, QuickShotTurnForAward);
            PresentQuickShotBonus(playerId, scoreCoins.LastQuickBonus);
            previewScoreCoins = null;
            BackendMatchHistory.Instance.QueueCoinCheckpoint(LegacyMatchId, scoreCoins.Events);
        }
        void LoadScoreCoins(string id, BackendMatchHistory.State state)
        {
            if (historyOffer?.match.MatchId != id || historyEnded) throw new InvalidOperationException("Match changed during coin setup.");
            if (historyActivated) return;
            if (state.Phase != "Playing" || state.Rules == null || !state.Rules.SameAs(historyOffer.match.Rules))
                throw new InvalidOperationException("경기 코인 정보를 확인할 수 없습니다.");
            scoreCoins = state.Rules.CoinPolicy == 2 ? new ScoreCoinLedger(state.StartCoinA, state.StartCoinB,
                state.Rules.EntryCoin, state.Rules.TargetScore) : null;
        }
        float historyStartDeadline;
        int seriesWinsA, seriesWinsB;
        bool seriesRematch;
        string seriesCountedMatch;
        int confirmedLoserSeat = -1;
        public long? ResultPrizeCoin { get; private set; }
        public string SeriesSelfWinsText => HasLegacyMatch && seriesRematch ?
            (historyPlayer.SeatNo == 0 ? seriesWinsA : seriesWinsB).ToString() : "";
        public string SeriesOtherWinsText => HasLegacyMatch && seriesRematch ?
            (historyPlayer.SeatNo == 0 ? seriesWinsB : seriesWinsA).ToString() : "";

        public string ResultSeriesScore => HasLegacyMatch ?
            (historyPlayer.SeatNo == 0 ? $"{seriesWinsA} : {seriesWinsB}" : $"{seriesWinsB} : {seriesWinsA}") : "0 : 0";
        public string ResultDurationText => HasLegacyMatch ?
            TimeSpan.FromSeconds(Math.Max(0, historyOffer.match.DurationSec)).ToString(@"mm\:ss") : "--:--";

        public void RecordConfirmedSeriesWin(BackendMatchHistory.State state)
        {
            var receipt = state?.Receipt;
            if (!HasLegacyMatch || state == null || state.Disputed || state.Phase != "Applied" || state.MatchId != LegacyMatchId ||
                receipt == null || receipt.MatchId != LegacyMatchId || seriesCountedMatch == LegacyMatchId ||
                receipt.UserA != historyOffer.match.PlayerAUserId || receipt.UserB != historyOffer.match.PlayerBUserId) return;
            if (receipt.ResultA == "Win" && receipt.ResultB == "Lose" && receipt.WinnerUserId == receipt.UserA)
            {
                ResultPrizeCoin = receipt.RewardA - receipt.EntryA;
                seriesWinsA++;
                confirmedLoserSeat = 1;
            }
            else if (receipt.ResultB == "Win" && receipt.ResultA == "Lose" && receipt.WinnerUserId == receipt.UserB)
            {
                ResultPrizeCoin = receipt.RewardB - receipt.EntryB;
                seriesWinsB++;
                confirmedLoserSeat = 0;
            }
            else if (receipt.ResultA != "Draw" || receipt.ResultB != "Draw") return;
            else { confirmedLoserSeat = -1; ResultPrizeCoin = 0; }
            seriesCountedMatch = LegacyMatchId;
        }
        int legacyShotSerial, receivedShotSerial;
        int lastCushionMotion;
        bool cushionMotionClosed;
        int sentimentMask;
        bool sentimentShotAuthority;
        public int LegacyLocalSeat => historyPlayer.SeatNo;
        public int LegacyShotSerial => legacyShotSerial;
        public int LegacyPeerActor => historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0;
        public int LoungeLocalSeat => historyPlayer?.SeatNo ?? (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient ? 1 : 0);
        public int BeginLegacyShot()
        {
            Assets.Scripts.Sight.Surface.Pavilion.ThreeCushionTechniqueMotion.Hide();
            legacyShotSerial++;
            LatchQuickShotTiming(legacyShotSerial);
            sentimentMask=0;
            sentimentShotAuthority=PoolLogic.controlInNetwork;
            previewScoreCoins = null;
            lastCushionMotion=0;
            cushionMotionClosed=false;
            Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Hide();
            var physics = UnityEngine.Object.FindFirstObjectByType<Assets.Scripts.Sight.Vital.Pavilion.PhysicsMng>();
            if (physics) Assets.Scripts.Sight.Vital.Pavilion.LegacyBallMotion.Install(physics).Begin(this, legacyShotSerial);
            return legacyShotSerial;
        }

        int scoreMotionSerial = -1;
        public int ShotClockPlacementSeed=>unchecked(legacyShotSerial*7919+PoolPlayer.turnId*104729);
        public void PublishShotClockAnchor(Vector2 anchor,bool fallback)
        {
            if(!HasLegacyMatch||historyEnded||!PoolLogic.controlInNetwork||float.IsNaN(anchor.sqrMagnitude)||float.IsInfinity(anchor.sqrMagnitude))return;
            view.RPC(nameof(ShotClockAnchorRPC),RpcTarget.Others,LegacyMatchId,legacyShotSerial,PoolPlayer.turnId,anchor,fallback);
        }
        [PunRPC] void ShotClockAnchorRPC(string id,int serial,int turn,Vector2 anchor,bool fallback,PhotonMessageInfo info)
        {
            if(!HasLegacyMatch||historyEnded||id!=LegacyMatchId||serial!=legacyShotSerial||turn!=PoolPlayer.turnId||PoolLogic.controlInNetwork||
                info.Sender.ActorNumber!=(historyPlayer.SeatNo==0?historyOffer.actor1:historyOffer.actor0)||
                float.IsNaN(anchor.sqrMagnitude)||float.IsInfinity(anchor.sqrMagnitude)||Mathf.Abs(anchor.x)>.46f||Mathf.Abs(anchor.y)>.46f)return;
            var alarm=Assets.Scripts.Sight.Surface.Pavilion.ShotClockAlarm.MultiplayerInstance;if(alarm)alarm.ReceiveAnchor(anchor,fallback);
        }
        int techniqueMotionSerial = -1;

        public void PublishSentiment(int category,Vector3 shotPosition)
        {
            if(!HasLegacyMatch || historyEnded || !sentimentShotAuthority || category<1 || category>9)return;
            int seed=unchecked(legacyShotSerial*7919+category*104729);
            ApplySentiment(category,seed,shotPosition);
            view.RPC(nameof(SentimentMotionRPC),RpcTarget.Others,LegacyMatchId,legacyShotSerial,category,seed,shotPosition);
        }
        void ApplySentiment(int category,int seed,Vector3 shotPosition)
        {
            int bit=1<<category;
            if((sentimentMask&bit)!=0)return;
            var presenter=Assets.Scripts.Sight.Surface.Pavilion.MultiplayerSentimentController.Instance;
            if(!presenter || !presenter.isActiveAndEnabled)return;
            sentimentMask|=bit;
            presenter.Present(category,seed,shotPosition);
        }
        [PunRPC] async void SentimentMotionRPC(string id,int serial,int category,int seed,Vector3 shotPosition,PhotonMessageInfo info)
        {
            if(!HasLegacyMatch || historyEnded || id!=LegacyMatchId || category<1 || category>9 ||
                float.IsNaN(shotPosition.sqrMagnitude) || float.IsInfinity(shotPosition.sqrMagnitude) ||
                info.Sender.ActorNumber!=(historyPlayer.SeatNo==0 ? historyOffer.actor1 : historyOffer.actor0) ||
                serial<legacyShotSerial || serial>legacyShotSerial+1)return;
            float deadline=Time.realtimeSinceStartup+5;
            while(HasLegacyMatch && LegacyMatchId==id && !historyEnded && legacyShotSerial<serial &&
                Time.realtimeSinceStartup<deadline)await UniTask.Yield();
            if(!HasLegacyMatch || historyEnded || LegacyMatchId!=id || serial!=legacyShotSerial ||
                sentimentShotAuthority)return;
            ApplySentiment(category,seed,shotPosition);
        }

        // Presentation only. Remote scoring still uses the authoritative end-of-shot contacts.
        public void PresentThreeBallScore(int streak, ThreeCushionTechnique technique = ThreeCushionTechnique.None, int points = 1)
        {
            if (!HasLegacyMatch || historyEnded || historyOffer.match.MatchBall != 3 || streak < 1 ||
                scoreMotionSerial == legacyShotSerial) return;
            // The shooter alone has the physical trajectory. Peers never reclassify snapshot interpolation.
            if (!PoolLogic.controlInNetwork) technique = ThreeCushionTechnique.None;
            ApplyThreeBallScore(streak, technique, points);
            if (PoolLogic.controlInNetwork)
                view.RPC(nameof(ThreeBallScoreMotionRPC), RpcTarget.Others, LegacyMatchId, legacyShotSerial, streak, (int)technique, points);
        }

        void ApplyThreeBallScore(int streak, ThreeCushionTechnique technique, int points)
        {
            var panel = Assets.Scripts.Sight.Surface.Pavilion.PnlMatch.Instance;
            if (!panel || !panel.isActiveAndEnabled) return;
            // A delayed title can arrive after the peer's terminal contact replay presented the score.
            if(technique!=ThreeCushionTechnique.None && techniqueMotionSerial!=legacyShotSerial)
            {
                panel.ShowTechnique(technique);
                techniqueMotionSerial=legacyShotSerial;
            }
            if (scoreMotionSerial == legacyShotSerial) return;
            // Capture the displayed cue ball's position now; the label will not follow it.
            panel.ShowScoreFloat(points);
            panel.ShowPointAvatar();
            scoreMotionSerial = legacyShotSerial;
        }

        [PunRPC] async void ThreeBallScoreMotionRPC(string id, int serial, int streak, int technique, int award, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId || historyOffer.match.MatchBall != 3 ||
                streak < 1 || streak > 4096 || technique < 0 || technique > (int)ThreeCushionTechnique.ThreeBankReturn ||
                info.Sender.ActorNumber != (historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0) ||
                serial < legacyShotSerial || serial > legacyShotSerial + 1) return;
            float deadline = Time.realtimeSinceStartup + 5;
            while (HasLegacyMatch && LegacyMatchId == id && !historyEnded && legacyShotSerial < serial &&
                Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId || serial != legacyShotSerial ||
                !PoolLogic.controlFromNetwork) return;
            // Immediate opponent UI only; settlement still waits for contact replay.
            var scorer = PoolPlayer.otherPlayer;
            int points = streak - scorer.hitInning;
            if (HasScoreCoins && scorer.hitCnt < historyOffer.match.Rules.TargetScore && scoreCoins.LastShot < serial && scoreCoins.BustWinner < 0 && points > 0 && points <= 2)
            {
                try {
                    // Reconstruct initial balances from the current net movement.
                    long entry = historyOffer.match.Rules.EntryCoin;
                    previewScoreCoins = ScoreCoinLedger.Replay(scoreCoins.BalanceA - scoreCoins.NetA + entry,
                        scoreCoins.BalanceB + scoreCoins.NetA + entry, entry, historyOffer.match.Rules.TargetScore, scoreCoins.Events);
                    previewScoreCoins.Add(serial, 1 - historyPlayer.SeatNo, scorer.hitInning + 1, points, historyOffer.match.MatchBall == 3 && points == 2,
                        QuickShotElapsedForAward, QuickShotTurnForAward);
                    PresentQuickShotBonus(scorer.playerId, previewScoreCoins.LastQuickBonus);
                } catch (ArgumentException) { previewScoreCoins = null; }
            }
            ApplyThreeBallScore(streak, (ThreeCushionTechnique)technique, Math.Max(1, Math.Min(2, award)));
        }

        public void PublishCushionMotion(int count)
        {
            if (!HasLegacyMatch || historyEnded || !PoolLogic.controlInNetwork || cushionMotionClosed) return;
            if (count > 0 && count <= lastCushionMotion) return;
            ApplyCushionMotion(count);
            view.RPC(nameof(CushionMotionRPC), RpcTarget.Others, LegacyMatchId, legacyShotSerial, count);
        }

        void ApplyCushionMotion(int count)
        {
            if (count == 0)
            {
                cushionMotionClosed=true;
                Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Hide();
            }
            else
            {
                lastCushionMotion=count;
                Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Show(count);
            }
        }

        [PunRPC] async void CushionMotionRPC(string id, int serial, int count, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId || count < 0 || count > 4096 ||
                info.Sender.ActorNumber != (historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0) ||
                serial < legacyShotSerial || serial > legacyShotSerial + 1) return;
            float deadline=Time.realtimeSinceStartup+5;
            while (HasLegacyMatch && LegacyMatchId == id && !historyEnded && legacyShotSerial < serial &&
                Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId || serial != legacyShotSerial ||
                !PoolLogic.controlFromNetwork || cushionMotionClosed || (count > 0 && count <= lastCushionMotion)) return;
            ApplyCushionMotion(count);
        }
        public bool SendLegacyShotEnd(float seconds)
        {
            if (!HasLegacyMatch || !PoolLogic.controlInNetwork) return false;
            var physics = UnityEngine.Object.FindFirstObjectByType<Assets.Scripts.Sight.Vital.Pavilion.PhysicsMng>();
            var finalPose = physics ? Assets.Scripts.Sight.Vital.Pavilion.LegacyBallMotion.Install(physics).CaptureState() : null;
            view.RPC(nameof(LegacyShotEndRPC), RpcTarget.Others, LegacyMatchId, legacyShotSerial,
                seconds, PoolCoach.Instance.ShotContacts, quickShotElapsedMs, quickShotTurnMs, finalPose);
            Debug.Log($"[ShotContacts] sent match={LegacyMatchId} shot={legacyShotSerial} contacts={PoolCoach.Instance.ShotContacts.Length}");
            return true;
        }

        [PunRPC] async void LegacyShotEndRPC(string id, int serial, float seconds, int[] contacts, int quickElapsed, int quickTurn, float[] finalPose, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId ||
                info.Sender.ActorNumber != (historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0) ||
                serial <= receivedShotSerial || serial < legacyShotSerial || serial > legacyShotSerial + 1 ||
                float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0 ||
                finalPose == null || finalPose.Length != historyOffer.match.MatchBall * 13 || finalPose.Any(v => float.IsNaN(v) || float.IsInfinity(v)) ||
                contacts == null || contacts.Length > 4096 ||
                contacts.Any(c => !(c >= 0 && c < historyOffer.match.MatchBall) && !(c >= 100 && c <= 103))) return;
            receivedShotSerial = serial;
            // The shot RPC may still be animating the cue. Do not stage contacts before its reset.
            while (HasLegacyMatch && LegacyMatchId == id && !historyEnded && legacyShotSerial < serial)
                await UniTask.Yield();
            if (!HasLegacyMatch || LegacyMatchId != id || historyEnded || legacyShotSerial != serial || !PoolLogic.controlFromNetwork) return;
            ReceiveQuickShotTiming(serial, quickElapsed, quickTurn);
            PoolCoach.Instance.StageRemoteShotContacts(contacts);
            ApplyCushionMotion(0);
            var physics = UnityEngine.Object.FindFirstObjectByType<Assets.Scripts.Sight.Vital.Pavilion.PhysicsMng>();
            if (physics) Assets.Scripts.Sight.Vital.Pavilion.LegacyBallMotion.Install(physics).AcceptFinal(seconds, finalPose);
            if (physics) physics.WaitAndStopMoveFromNetwork(seconds).Forget();
            Debug.Log($"[ShotContacts] received match={id} shot={serial} contacts={contacts.Length}");
        }
        double matchDeadline;
        bool timeoutPrepareSent, timeoutPreparing, timeoutReady, peerTimeoutReady, timeoutCommitted;
        bool localTableReady, peerTableReady, openingScatterStarted;

        public void MarkTableReady()
        {
            if (!HasLegacyMatch || historyEnded || !HistoryPeerPresent || localTableReady) return;
            localTableReady = true;
            view.RPC(nameof(TableReadyRPC), opponentPlayer, LegacyMatchId);
        }

        [PunRPC] void TableReadyRPC(string matchId, PhotonMessageInfo info)
        {
            // The peer can finish loading while this client still awaits the commit's API requests.
            if (!HistoryPeerPresent || historyEnded || historyOffer.match.MatchId != matchId) return;
            int peer = historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0;
            if (info.Sender.ActorNumber == peer) peerTableReady = true;
        }

        public bool TryBeginOpeningScatter(string matchId)
        {
            if (!HasLegacyMatch || historyEnded || !HistoryPeerPresent || LegacyMatchId != matchId ||
                historyPlayer.SeatNo != historyOffer.startingSeat || !localTableReady || !peerTableReady || openingScatterStarted)
                return false;
            openingScatterStarted = true;
            return true;
        }
        public bool HasLegacyMatch => LegacyHistoryEnabled && historyStarted && historyOffer != null;
        public bool BlockLegacyShots => HasLegacyMatch && (timeoutPreparing || historyEnded || !historyActivated);
        public bool CanPrepareTable => HasLegacyMatch && !historyEnded && HistoryPeerPresent;
        public string BallSkinMatchId => historyOffer?.match?.MatchId;
        public string LegacyMatchId => HasLegacyMatch ? historyOffer.match.MatchId : null;
        public string ConfirmedResultText { get; set; }
        public double LegacySecondsRemaining => matchDeadline > 0 ? Math.Max(0, matchDeadline - PhotonNetwork.Time) : -1;

        // Only the original host starts the clock, after the opening scatter.
        public void StartLegacyClock(int seconds)
        {
            if (!HasLegacyMatch || !historyActivated || historyEnded || matchDeadline > 0 || historyPlayer.SeatNo != 0) return;
            matchDeadline = PhotonNetwork.Time + seconds;
            view.RPC(nameof(HistoryClockRPC), RpcTarget.Others, LegacyMatchId, matchDeadline);
        }

        [PunRPC] void HistoryClockRPC(string id, double deadline, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId || info.Sender.ActorNumber != historyOffer.actor0 ||
                matchDeadline > 0 || double.IsNaN(deadline) || double.IsInfinity(deadline)) return;
            matchDeadline = deadline;
        }

        [PunRPC] void HistoryTimeoutPrepareRPC(string id, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || id != LegacyMatchId || info.Sender.ActorNumber != historyOffer.actor0) return;
            timeoutPreparing = true;
        }

        [PunRPC] void HistoryTimeoutReadyRPC(string id, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || !timeoutPreparing || id != LegacyMatchId ||
                historyPlayer.SeatNo != 0 || info.Sender.ActorNumber != historyOffer.actor1) return;
            peerTimeoutReady = true;
        }

        [PunRPC] void HistoryTimeoutCommitRPC(string id, PhotonMessageInfo info)
        {
            if (!HasLegacyMatch || historyEnded || !timeoutPreparing || id != LegacyMatchId ||
                info.Sender.ActorNumber != historyOffer.actor0 || timeoutCommitted) return;
            timeoutCommitted = true;
        }

        void TickLegacyTimeout()
        {
            if (!HasLegacyMatch || historyEnded || !HistoryPeerPresent) return;
            var panel = Assets.Scripts.Sight.Surface.Pavilion.PnlMatch.Instance;
            if (!panel || !panel.isActiveAndEnabled) return;
            if (timeoutCommitted)
            {
                PoolCoach.Instance.SetCalculateTimeEnable(false);
                if (!panel.LegacyShotBusy) PoolCoach.Instance.CallMatchTimeout();
                return;
            }
            if (!timeoutPrepareSent && historyPlayer.SeatNo == 0 && MatchExpiredAt(PhotonNetwork.ServerTimestamp))
            {
                timeoutPrepareSent = true;
                view.RPC(nameof(HistoryTimeoutPrepareRPC), RpcTarget.AllViaServer, LegacyMatchId);
            }
            if (!timeoutPreparing) return;
            PoolCoach.Instance.SetCalculateTimeEnable(false);
            // The prepare RPC is ordered with TurnDecisionRPC. A shot accepted
            // first must finish on both clients, even before its animation starts.
            if (turnClock.ShotInProgress) return;
            if (!timeoutReady && !panel.LegacyShotBusy)
            {
                timeoutReady = true;
                if (historyPlayer.SeatNo == 1)
                    view.RPC(nameof(HistoryTimeoutReadyRPC), PhotonNetwork.MasterClient, LegacyMatchId);
            }
            if (historyPlayer.SeatNo == 0 && timeoutReady && peerTimeoutReady && !panel.LegacyShotBusy)
            {
                timeoutCommitted = true;
                view.RPC(nameof(HistoryTimeoutCommitRPC), RpcTarget.Others, LegacyMatchId);
                Debug.Log("[MatchTimeout] coordinated commit match=" + LegacyMatchId);
                PoolCoach.Instance.CallMatchTimeout();
            }
        }
        bool LegacyHistoryEnabled => !PracticeMatchTestRoute.Enabled && PhotonNetwork.InRoom;
        bool HistoryPeerPresent => historyOffer != null && PhotonNetwork.InRoom && PhotonNetwork.PlayerList.Length == 2 &&
            PhotonNetwork.PlayerList.All(p => !p.IsInactive && (p.ActorNumber == historyOffer.actor0 || p.ActorNumber == historyOffer.actor1));

        bool Preparing(HistoryStartOffer offer) => this && historyOffer == offer && !historyActivated &&
            !historyEnded && HistoryPeerPresent && Time.realtimeSinceStartup < historyStartDeadline;

        void FailPreparation(string reason)
        {
            AbortLegacyHistory(reason);
            CallNetworkState(NetworkState.JoinRoomFailed);
            if (PhotonNetwork.NetworkClientState == Photon.Realtime.ClientState.Joined) PhotonNetwork.LeaveRoom();
        }

        // A previous unentered registration can take 120s to expire. This
        // deadline is only for matchmaking, never for a live turn or table load.
        const float RegistrationTimeout = 155;
        async void RequestHistoryStart()
        {
            if (!LegacyHistoryEnabled || PhotonNetwork.IsMasterClient || opponentPlayer == null ||
                (!historyEnded && (historyStarted || historyStartRequest != null))) return;
            string request = historyStartRequest = Guid.NewGuid().ToString("N");
            historyStartDeadline = Time.realtimeSinceStartup + RegistrationTimeout;
            var room = PhotonNetwork.CurrentRoom;
            var host = PhotonNetwork.MasterClient;
            bool Current() => this && request == historyStartRequest && room == PhotonNetwork.CurrentRoom &&
                PhotonNetwork.InRoom && PhotonNetwork.MasterClient == host && host != null && !host.IsInactive &&
                PhotonNetwork.PlayerList.Length == 2 && Time.realtimeSinceStartup < historyStartDeadline;
            try
            {
                // Check guest before asking the host to reserve a new match. The
                // host checks its own slot atomically at registration as well.
                if (!IsFriendly)
                    await BackendMatchHistory.Instance.StartRequest<object>("/api/matches/check-availability", Current, "POST");
                if (Current()) view.RPC(nameof(HistoryStartRequestRPC), host, request);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (!Current()) return;
                Debug.LogWarning("[MatchStart] availability: " + e.Message);
                FailPreparation("RegistrationFailed");
            }
        }

        [PunRPC] async void HistoryStartRequestRPC(string requestId, PhotonMessageInfo info)
        {
            // A guest may finish its countdown while the host is unloading local practice.
            var requestedRoom = PhotonNetwork.CurrentRoom;
            while (WaitingRoomPractice.Active)
            {
                if (!PhotonNetwork.InRoom || !PhotonNetwork.PlayerList.Contains(info.Sender) || info.Sender.IsInactive) return;
                await UniTask.Delay(100, ignoreTimeScale: true);
            }
            if (PhotonNetwork.CurrentRoom != requestedRoom) return;
            if(IsGuildWar && historyOffer!=null)return; // A new official match requires a new server queue ticket.
            if (!LegacyHistoryEnabled || !PhotonNetwork.IsMasterClient || info.Sender != opponentPlayer ||
                PhotonNetwork.PlayerList.Length != 2 || !Guid.TryParseExact(requestId, "N", out _) ||
                historyOffer?.requestId == requestId || (historyOffer != null && !historyEnded)) return;
            if (historyOffer != null && historyEnded && !PoolPlayer.IsReMatch()) return;
            try
            {
                var hall = BackendChart.skillMatchData?.FirstOrDefault(h => h.HallIdx == NetworkManager.hallIdx);
                var self = NetworkManager.mainPlayer; var other = NetworkManager.opponentPlayer;
                if (self == null || other == null || self.uuid != GameApiClient.UserId ||
                    string.IsNullOrEmpty(other.uuid) || other.uuid == self.uuid) throw new InvalidOperationException("Invalid match participants.");
                var offer = new HistoryStartOffer {
                    requestId = requestId, actor0 = PhotonNetwork.LocalPlayer.ActorNumber, actor1 = info.Sender.ActorNumber,
                    name0 = self.nickName, name1 = other.nickName, rulesKey = MatchmakingCompatibility.RulesKey(hall),
                    match = new MatchHistoryData {
                        MatchId = IsGuildWar?guildWarMatchId:Guid.NewGuid().ToString("N"), MatchBall = hall.MatchBall, HallIdx = hall.HallIdx,
                        PlayerAUserId = self.uuid, PlayerBUserId = other.uuid,
                        Rules = MatchRulesContract.FromHall(hall, MatchRulesContract.Pavilion),
                        RulesSnapshot = JsonUtility.ToJson(new MatchRulesSnapshot {
                            HallIdx = hall.HallIdx, HallName = hall.HallName, MatchBall = hall.MatchBall,
                            TargetHit = hall.TargetHit, MatchTotMin = hall.MatchTotMin, MatchCushion = hall.MatchCushion,
                            FinishMission = hall.FinishMission, PrizeCoin = hall.PrizeCoin, MaxCoin = hall.MaxCoin
                        })
                    }
                };
                if (IsFriendly)
                {
                    offer.match.MatchMode = "Friendly";
                    offer.match.Rules.CoinPolicy = 0;
                    offer.match.Rules.EntryCoin = offer.match.Rules.MaxCoin = 0;
                    if (other.uuid != friendlyOpponent) throw new InvalidOperationException("친구 경기 상대가 일치하지 않습니다.");
                }
                if(IsGuildWar)
                {
                    offer.match.MatchMode="GuildWar";offer.match.Rules=GuildWarRules(hall);
                    if(other.uuid!=friendlyOpponent)throw new InvalidOperationException("길드전 상대가 일치하지 않습니다.");
                }
                bool rematch = IsSameSeriesRematch(offer);
                // Only the master draws; the offer carries the decision to both clients.
                offer.startingSeat = MatchmakingCompatibility.SelectStartingSeat(
                    rematch && seriesCountedMatch == LegacyMatchId, confirmedLoserSeat,
                    UnityEngine.Random.Range(0, 2));
                InstallHistoryOffer(offer, 0);
                if (IsFriendly)
                {
                    await LoadMatchEquipment(offer.match.MatchId, true);
                    if (historyOffer != offer || historyEnded || !HistoryPeerPresent) return;
                    view.RPC(nameof(HistoryOfferRPC), opponentPlayer, JsonUtility.ToJson(offer));
                    return;
                }
                await BackendMatchHistory.Instance.PrepareTableAsync(offer.match, true, () => Preparing(offer));
                if (!Preparing(offer) || PhotonNetwork.MasterClient.ActorNumber != offer.actor0) return;
                view.RPC(nameof(HistoryOfferRPC), opponentPlayer, JsonUtility.ToJson(offer));
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (historyOffer?.requestId == requestId && !historyEnded) { Debug.LogWarning(e.Message); FailPreparation("RegistrationFailed"); } }
        }

        bool IsSameSeriesRematch(HistoryStartOffer offer) =>
                historyOffer != null && historyEnded && PoolPlayer.IsReMatch() &&
                historyOffer.match.PlayerAUserId == offer.match.PlayerAUserId &&
                historyOffer.match.PlayerBUserId == offer.match.PlayerBUserId;

        void InstallHistoryOffer(HistoryStartOffer offer, int seat)
        {
            CloseMatchedRoom();
            seriesRematch = IsSameSeriesRematch(offer);
            if (!seriesRematch) { seriesWinsA = seriesWinsB = 0; seriesCountedMatch = null; }
            confirmedLoserSeat = -1;
            historyOffer = offer; historyStarted = historyActivated = historyEnded = false;
            localTableReady = peerTableReady = openingScatterStarted = false;
            ResetMatchIntro();
            ResetTurnClock();
            MatchEquipment = null; nextEquipmentSend = 0; nextEquipmentReceive[0] = nextEquipmentReceive[1] = 0;
            PoolCoach.Instance.ApplyBallSkin(offer.match.MatchId);
            scoreCoins = previewScoreCoins = null;
            legacyShotSerial = receivedShotSerial = 0;
            ResetQuickShot();
            scoreMotionSerial = -1;
            techniqueMotionSerial = -1;
            matchDeadline = 0;
            timeoutPrepareSent = timeoutPreparing = timeoutReady = peerTimeoutReady = timeoutCommitted = false;
            ConfirmedResultText = null;
            friendlyHostWinner = null;
            ResultPrizeCoin = null;
            historyStartDeadline = Time.realtimeSinceStartup + RegistrationTimeout;
            historyPlayer = new UserMatchHistoryData {
                MatchId = offer.match.MatchId, SeatNo = seat, MatchBall = offer.match.MatchBall, HallIdx = offer.match.HallIdx,
                UserId = seat == 0 ? offer.match.PlayerAUserId : offer.match.PlayerBUserId,
                OpponentUserId = seat == 0 ? offer.match.PlayerBUserId : offer.match.PlayerAUserId,
                NicknameSnapshot = seat == 0 ? offer.name0 : offer.name1,
                OpponentNicknameSnapshot = seat == 0 ? offer.name1 : offer.name0
            };
        }

        [PunRPC] async void HistoryOfferRPC(string json, PhotonMessageInfo info)
        {
            if (!LegacyHistoryEnabled || PhotonNetwork.IsMasterClient || info.Sender != PhotonNetwork.MasterClient ||
                historyStartRequest == null || json == null || json.Length > 16384 || (historyStarted && !historyEnded)) return;
            string request = historyStartRequest;
            try
            {
                var offer = JsonUtility.FromJson<HistoryStartOffer>(json);
                var hall = BackendChart.skillMatchData?.FirstOrDefault(h => h.HallIdx == NetworkManager.hallIdx);
                if (offer?.match == null || hall == null || offer.requestId != historyStartRequest ||
                    (offer.startingSeat != 0 && offer.startingSeat != 1) ||
                    !Guid.TryParseExact(offer.match.MatchId, "N", out _) ||
                    offer.actor0 != info.Sender.ActorNumber || offer.actor1 != PhotonNetwork.LocalPlayer.ActorNumber ||
                    offer.match.PlayerBUserId != GameApiClient.UserId || offer.match.PlayerAUserId != NetworkManager.opponentPlayer?.uuid ||
                    offer.match.HallIdx != hall.HallIdx || offer.match.MatchBall != hall.MatchBall ||
                    offer.rulesKey != MatchmakingCompatibility.RulesKey(hall)) return;
                if (IsFriendly && (offer.match.MatchMode != "Friendly" || offer.match.PlayerAUserId != friendlyOpponent ||
                    offer.match.Rules == null || offer.match.Rules.CoinPolicy != 0 || offer.match.Rules.EntryCoin != 0)) return;
                if(IsGuildWar && (offer.match.MatchId!=guildWarMatchId || offer.match.MatchMode!="GuildWar" || offer.match.PlayerAUserId!=friendlyOpponent || !GuildWarRules(hall).SameAs(offer.match.Rules)))return;
                if (historyOffer != null && !historyEnded) return;
                InstallHistoryOffer(offer, 1);
                await LoadMatchEquipment(offer.match.MatchId);
                // Readiness claims come from our own runtime/chart, never the peer's contract.
                if (!IsFriendly)
                {
                    var expected = IsGuildWar ? GuildWarRules(hall) : MatchRulesContract.FromHall(hall, MatchRulesContract.Pavilion);
                    if (!expected.SameAs(offer.match.Rules)) throw new InvalidOperationException("경기 규칙이 일치하지 않습니다.");
                    await BackendMatchHistory.Instance.PrepareTableAsync(offer.match, false, () => Preparing(offer));
                }
                if (historyEnded || historyOffer != offer || !HistoryPeerPresent) return;
                view.RPC(nameof(HistoryReadyRPC), info.Sender, offer.match.MatchId, offer.requestId);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (request != historyStartRequest || historyEnded) return;
                Debug.LogWarning(e is GameApiException api ? api.UserMessage : e.Message);
                FailPreparation("RegistrationFailed");
            }
        }

        [PunRPC] async void HistoryReadyRPC(string matchId, string requestId, PhotonMessageInfo info)
        {
            if (!LegacyHistoryEnabled || !PhotonNetwork.IsMasterClient || !HistoryPeerPresent || historyEnded || historyStarted ||
                info.Sender.ActorNumber != historyOffer.actor1 || historyOffer.match.MatchId != matchId || historyOffer.requestId != requestId) return;
            try
            {
                await LoadMatchEquipment(matchId);
                if (historyEnded || historyStarted || historyOffer?.match.MatchId != matchId || !HistoryPeerPresent) return;
                long startedAt = BackendMatchHistory.Now;
                view.RPC(nameof(HistoryCommitRPC), info.Sender, matchId, requestId, startedAt);
                CommitLegacyHistory(startedAt);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (historyOffer?.match.MatchId == matchId && !historyEnded) { Debug.LogWarning(e.Message); FailPreparation("ServerStartFailed"); } }
        }

        [PunRPC] void HistoryCommitRPC(string matchId, string requestId, long startedAt, PhotonMessageInfo info)
        {
            if (!LegacyHistoryEnabled || !HistoryPeerPresent || historyEnded || historyStarted || startedAt <= 0 ||
                info.Sender.ActorNumber != historyOffer.actor0 || matchId != historyOffer.match.MatchId ||
                requestId != historyStartRequest || requestId != historyOffer.requestId) return;
            // The guest already verified this frozen snapshot before acknowledging.
            if (MatchEquipment?.MatchId != matchId) { FailPreparation("EquipmentMissing"); return; }
            CommitLegacyHistory(startedAt);
        }

        void CommitLegacyHistory(long startedAt)
        {
            historyStarted = true;
            historyStartDeadline = Time.realtimeSinceStartup + 55;
            if (IsFriendly)
            {
                historyActivated = true;
                historyOffer.match.StartedAt = startedAt;
                historyOffer.match.Status = "Playing";
            }
            // Seat numbers remain stable for results; local player IDs are self=0/other=1.
            PoolPlayer.SetIdx(historyPlayer.SeatNo == historyOffer.startingSeat ? 0 : 1);
            Debug.Log($"[MatchStart] match={LegacyMatchId} startingSeat={historyOffer.startingSeat} localSeat={historyPlayer.SeatNo} rematch={seriesRematch}");
            CallNetworkState(NetworkState.StartToPlay);
        }

        void PublishHistoryResult(int isWin, bool secondChannel)
        {
            // Caller flags and peer RPCs are not evidence of a local terminal outcome.
            if (!CanReportLocalOutcome) return;
            RecordDisplayedLegacyOutcome();
        }

        bool CanReportLocalOutcome => LegacyHistoryEnabled && historyActivated && !historyEnded && historyOffer != null &&
            PoolLogic.gameState != null && PoolLogic.gameState.gameIsComplete &&
            PoolPlayer.mainPlayer != null && PoolPlayer.otherPlayer != null;

        // The public game normally opens PnlOutcome directly rather than calling BattleResult.
        public void RecordDisplayedLegacyOutcome()
        {
            if (!CanReportLocalOutcome) return;
            int winningPlayer = PoolPlayer.GetHitWin();
            string winner = winningPlayer == -1 ? "" : winningPlayer == PoolPlayer.mainPlayer.playerId ? historyPlayer.UserId : historyPlayer.OpponentUserId;
            int score0 = historyPlayer.SeatNo == 0 ? PoolPlayer.mainPlayer.DisplayedHitCount : PoolPlayer.otherPlayer.DisplayedHitCount;
            int score1 = historyPlayer.SeatNo == 0 ? PoolPlayer.otherPlayer.DisplayedHitCount : PoolPlayer.mainPlayer.DisplayedHitCount;
            view.RPC(nameof(HistoryResultRPC), RpcTarget.Others, historyOffer.match.MatchId, winner, score0, score1, false);
            EndLegacyHistory("Completed", "LegacyOutcome", winner, score0, score1);
        }

        [PunRPC] void HistoryResultRPC(string matchId, string winner, int score0, int score1, bool secondChannel, PhotonMessageInfo info)
        {
            if (!LegacyHistoryEnabled || historyOffer == null || !historyStarted || matchId != historyOffer.match.MatchId ||
                info.Sender.ActorNumber != (historyPlayer.SeatNo == 0 ? historyOffer.actor1 : historyOffer.actor0) ||
                (winner != "" && winner != historyPlayer.UserId && winner != historyPlayer.OpponentUserId) || score0 < 0 || score1 < 0) return;
            if (IsFriendly && historyPlayer.SeatNo == 1 && friendlyHostWinner == null)
            {
                friendlyHostWinner = winner;
                if (historyEnded) DisplayFriendlyResult(winner);
                return;
            }
            // Intentionally no local completion, UI transition, or authenticated report here.
            // Even a matching 0:0 draw can be forged while the game is still running.
            // Each replica reports only through its own terminal outcome path.
            if (Debug.isDebugBuild) Debug.Log("[MatchResultGuard] peer announcement ignored match=" + matchId);
        }

        void EndLegacyHistory(string status, string reason, string winner = "", int score0 = 0, int score1 = 0)
        {
            if (historyOffer == null || historyEnded) return;
            var match = historyOffer.match;
            match.EndedAt = BackendMatchHistory.Now; match.HistoryExpiresAt = BackendMatchHistory.Expires(match.EndedAt);
            match.DurationSec = historyStarted ? (int)Math.Max(0, (match.EndedAt - match.StartedAt) / 1000) : 0;
            match.Status = status; match.EndReason = reason; match.WinnerUserId = winner;
            historyPlayer.EndedAt = match.EndedAt; historyPlayer.HistoryExpiresAt = match.HistoryExpiresAt;
            historyPlayer.Score = historyPlayer.SeatNo == 0 ? score0 : score1;
            historyPlayer.OpponentScore = historyPlayer.SeatNo == 0 ? score1 : score0;
            historyPlayer.Result = string.IsNullOrEmpty(winner) ? (status == "Completed" ? "Draw" : "") : winner == historyPlayer.UserId ? "Win" : "Lose";
            historyEnded = true;
            historyStartRequest = null;
            if (IsFriendly)
            {
                if (reason.StartsWith("Opponent") || reason == "AuthorityChanged") DisplayFriendlyResult(historyPlayer.UserId);
                else if (historyPlayer.SeatNo == 0) DisplayFriendlyResult(winner);
                else if (friendlyHostWinner != null) DisplayFriendlyResult(friendlyHostWinner);
                return;
            }
            // Leave durable result/surrender writes intact. Being online in
            // another Photon room is not proof of presence in this match.
            if (reason == "OpponentLeft" || reason == "OpponentDisconnected" || reason == "AuthorityChanged")
                BackendMatchHistory.Instance.AwaitPeerDecision(match.MatchId);
            else
                BackendMatchHistory.Instance.StopHeartbeat(match.MatchId);
            try { if (historyPlayer.SeatNo == 0) BackendMatchHistory.Instance.RecordMatch(match); }
            catch (Exception e) { Debug.LogException(e); }
            try { BackendMatchHistory.Instance.RecordPlayer(historyPlayer); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void DisplayFriendlyResult(string winner)
        {
            if (seriesCountedMatch == historyOffer.match.MatchId) return;
            ConfirmedResultText = winner == "" ? "비겼습니다" : winner == historyPlayer.UserId ? "승리했습니다" : "패배하였습니다";
            if (winner != "")
            {
                confirmedLoserSeat = winner == historyOffer.match.PlayerAUserId ? 1 : 0;
                if (confirmedLoserSeat == 1) seriesWinsA++; else seriesWinsB++;
            }
            seriesCountedMatch = historyOffer.match.MatchId;
        }

        void AbortLegacyHistory(string reason)
        {
            if (historyOffer != null && !historyEnded)
            {
                if (!historyActivated)
                {
                    historyEnded = true;
                    historyStartRequest = null;
                    if (!IsFriendly) _ = BackendMatchHistory.Instance.CancelPreparationAsync(historyOffer.match.MatchId);
                    return;
                }
                if (!IsFriendly && reason == "Surrender") BackendMatchHistory.Instance.QueueSurrender(historyOffer.match.MatchId);
                int own = historyStarted ? PoolPlayer.mainPlayer?.DisplayedHitCount ?? 0 : 0;
                int other = historyStarted ? PoolPlayer.otherPlayer?.DisplayedHitCount ?? 0 : 0;
                EndLegacyHistory("Aborted", reason, "", historyPlayer.SeatNo == 0 ? own : other, historyPlayer.SeatNo == 0 ? other : own);
            }
            historyStartRequest = null;
        }

        void TickLegacyHistory()
        {
            TickLegacyTimeout();
            TickTurnClock();
            if (PracticeMatchTestRoute.Enabled || (historyActivated && !historyEnded) ||
                (historyOffer == null && historyStartRequest == null) ||
                (historyEnded && historyStartRequest == null) || Time.realtimeSinceStartup < historyStartDeadline) return;
            FailPreparation("StartTimeout");
        }

        void ResetLegacyHistory()
        {
            AbortLegacyHistory("RoomChanged");
            ResetTurnClock();
            seriesWinsA = seriesWinsB = 0; seriesRematch = false; seriesCountedMatch = null;
            confirmedLoserSeat = -1;
            historyOffer = null; historyPlayer = null; historyStartRequest = null;
            historyStarted = historyActivated = historyEnded = false;
        }

        public override void OnMasterClientSwitched(Photon.Realtime.Player newMaster)
        {
            PublishArenaPopulation();
            // The remaining player may be on the result/rematch screen already.
            // Authority changes must not make that room available to new opponents.
            if (historyOffer != null) CloseMatchedRoom();
            if (!LegacyHistoryEnabled || historyOffer == null || historyEnded || newMaster.ActorNumber == historyOffer.actor0) return;
            AbortLegacyHistory("AuthorityChanged");
            CallNetworkState(NetworkState.OpponentLeftRoom);
        }
    }
}
