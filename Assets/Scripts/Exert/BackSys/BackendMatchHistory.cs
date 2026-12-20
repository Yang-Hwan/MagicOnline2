using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Prack.BackSys.GameData;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    // Scene-compatible name; persistence is exclusively through the authenticated local API.
    public sealed class BackendMatchHistory : MonoBehaviour
    {
        [Serializable] sealed class Registration { public string RequestId, OpponentUserId; public int HallId; public MatchRulesContract Rules; }
        [Serializable] sealed class ReadyBody { public MatchRulesContract Rules; }
        [Serializable] public sealed class ResultBody { public int ScoreA, ScoreB, WinnerSeat; public string CoinEvents; }
        [Serializable] sealed class CoinBody { public string CoinEvents; }
        [Serializable] public sealed class LevelUpAward { public int Level; public string Currency; public long Amount; }
        [Serializable] public sealed class Receipt
        {
            public string MatchId, Reason, WinnerUserId, UserA, UserB, ResultA, ResultB;
            public long EntryA, EntryB, RewardA, RewardB;
            public LevelUpAward LevelUpA, LevelUpB;
            public LevelUpAward AwardFor(string userId) =>
                userId == UserA ? LevelUpA : userId == UserB ? LevelUpB : null;
        }
        [Serializable] public sealed class State { public string MatchId, Phase; public bool Disputed, ReadyA, ReadyB; public long StartCoinA, StartCoinB; public MatchRulesContract Rules; public Receipt Receipt; }
        [Serializable] sealed class ReadyReply { public bool Playing; }
        [Serializable] public sealed class PendingWrite { public string MatchId; public ResultBody Report; public bool Surrender; }
        [Serializable] public sealed class Journal
        {
            public int Version = 1;
            public long Generation;
            public string Checksum;
            public List<PendingWrite> Writes = new List<PendingWrite>();
        }
        static BackendMatchHistory instance;
        public static BackendMatchHistory Instance
        {
            get { if (!instance) { var go = new GameObject("GameApiMatchHistory"); DontDestroyOnLoad(go); instance = go.AddComponent<BackendMatchHistory>(); } return instance; }
        }
        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        public static long Expires(long endedAt) => DateTimeOffset.FromUnixTimeMilliseconds(endedAt).AddMonths(6).ToUnixTimeMilliseconds();
        public string LastStatus { get; private set; } = "";
        public string LastMatchId { get; private set; } = "";
        public string LastStartError { get; private set; } = "";
        public string StartRetryNotice { get; private set; }
        int startOperation;
        public void ClearStartError() => LastStartError = "";
        Journal journal = new Journal();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Local integration tests can terminate after durable enqueue, before any send.
        public bool PauseWritesForDevelopmentTest { get; set; }
        public int PendingWritesForDevelopmentTest => LoadOwner() ? journal.Writes.Count : -1;
        public string JournalPathForDevelopmentTest => LoadOwner() ? path : null;
#endif
        readonly HashSet<string> active = new HashSet<string>();
        Photon.Realtime.Room trackedRoom;
        double peerDecisionDeadline;
        readonly HashSet<string> applied = new HashSet<string>();
        readonly Dictionary<string, string> coinCheckpoints = new Dictionary<string, string>();
        Task coinFlushTask;
        public void QueueCoinCheckpoint(string id, string events)
        {
            if (!LoadOwner()) return;
            coinCheckpoints[id] = events;
            _ = FlushCoinCheckpoints();
        }
        Task FlushCoinCheckpoints()
        {
            if (coinFlushTask != null && !coinFlushTask.IsCompleted) return coinFlushTask;
            return coinFlushTask = SendCoinCheckpoints();
        }
        async Task SendCoinCheckpoints()
        {
            string current = GameApiClient.UserId;
            try {
              while (coinCheckpoints.Count > 0) {
                foreach (var item in new List<KeyValuePair<string, string>>(coinCheckpoints)) {
                    if (current != GameApiClient.UserId) return;
                    await GameApiClient.Request<object>("/api/matches/" + item.Key + "/coins", "POST", new CoinBody { CoinEvents = item.Value });
                    if (current != GameApiClient.UserId) return;
                    if (coinCheckpoints.TryGetValue(item.Key, out var latest) && latest == item.Value) coinCheckpoints.Remove(item.Key);
                }
              }
            } catch (Exception e) { Debug.LogWarning("득점 코인 기록 재시도: " + e.Message); }
        }
        public bool IsSettled(string id) => owner == GameApiClient.UserId && !string.IsNullOrEmpty(id) && applied.Contains(id);
        string owner, path; bool busy; float nextTick;
        bool LoadOwner()
        {
            var current = GameApiClient.UserId;
            if (string.IsNullOrEmpty(current)) return false;
            if (current == owner) return true;
            if (busy) return false;
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(GameApiClient.BaseUrl + "|" + current));
            var newPath = Path.Combine(Application.persistentDataPath, "ApiResults-" + BitConverter.ToString(hash).Replace("-", "") + ".json");
            var loaded = MatchResultJournalStore.Load(newPath, out var recovery);
            owner = current; path = newPath; journal = loaded;
            active.Clear(); applied.Clear(); coinCheckpoints.Clear(); LastStatus = recovery; LastMatchId = "";
            if (!string.IsNullOrEmpty(recovery)) Debug.LogWarning(recovery);
            return true;
        }
        void Persist()
        {
            MatchResultJournalStore.Save(path, journal);
        }

        // Only idempotent setup requests use this policy. The same match ID and
        // payload survive a lost response. Never retry an account or rules error.
        public async Task<T> StartRequest<T>(string route, Func<bool> current, string method = "GET", object body = null)
        {
            string account = GameApiClient.UserId;
            int operation = ++startOperation;
            StartRetryNotice = null;
            bool Valid() => account == GameApiClient.UserId && current();
            try
            {
                int attempt = 0;
                double waitUntil = Time.realtimeSinceStartupAsDouble + 130;
                while (true)
                {
                    if (!Valid()) throw new OperationCanceledException();
                    try
                    {
                        var response = await GameApiClient.Request<T>(route, method, body, timeoutSeconds: 5);
                        if (!Valid()) throw new OperationCanceledException();
                        return response;
                    }
                    catch (GameApiException e) when (e.Status == 409 && e.Message == "PreviousMatchPending" &&
                        Valid() && Time.realtimeSinceStartupAsDouble < waitUntil)
                    {
                        if (operation == startOperation)
                            StartRetryNotice = "이전 경기 결과를 확인하고 있습니다.";
                        await Task.Delay(2000);
                    }
                    catch (GameApiException e) when (attempt < 3 && Valid() && e.Message!="Maintenance" &&
                        (e.Status <= 0 || e.Status == 408 || e.Status == 429 || e.Status >= 500 && e.Status < 600))
                    {
                        if (operation == startOperation)
                            StartRetryNotice = $"서버에 다시 연결하고 있습니다 ({attempt + 1}/3)";
                        Debug.LogWarning($"[MatchStart] {method} {route} status={e.Status} retry={attempt + 1}");
                        await Task.Delay(500 << attempt);
                        attempt++;
                    }
                }
            }
            finally { if (operation == startOperation) StartRetryNotice = null; }
        }

        public async Task PrepareTableAsync(MatchHistoryData match, bool host, Func<bool> current)
        {
            if (!LoadOwner() || (host ? match.PlayerAUserId : match.PlayerBUserId) != owner)
                throw new InvalidOperationException("Invalid match participant");
            LastStartError = "";
            LastMatchId = match.MatchId;
            try
            {
                if (host)
                    await StartRequest<object>("/api/matches/prepare", current, "POST",
                        new Registration { RequestId = match.MatchId, OpponentUserId = match.PlayerBUserId, HallId = match.HallIdx, Rules = match.Rules });
                var reply = await StartRequest<ReadyReply>("/api/matches/" + match.MatchId + "/ready", current, "POST",
                    new ReadyBody { Rules = match.Rules });
                if (reply == null || reply.Playing) throw new InvalidOperationException("Unexpected match start");
            }
            catch (GameApiException e) { if (current()) LastStartError = e.UserMessage; throw; }
        }

        public async Task<State> EnterTableAsync(string id, Func<bool> current)
        {
            string path = "/api/matches/" + id;
            await StartRequest<ReadyReply>(path + "/entered", current, "POST");
            while (current())
            {
                State state = await StartRequest<State>(path, current);
                if (state == null || state.MatchId != id || state.Disputed || state.Phase == "Applied")
                    throw new InvalidOperationException("경기 준비가 취소되었습니다.");
                if (state.Phase == "Playing") return state;
                await Task.Delay(500);
            }
            throw new OperationCanceledException();
        }

        public async Task CancelPreparationAsync(string id)
        {
            try { await GameApiClient.Request<object>("/api/matches/" + id + "/cancel-preparation", "POST", timeoutSeconds: 5); }
            // The other player can leave while availability is still pending,
            // before the server has created a reservation for this ID.
            catch (GameApiException e) when (e.Status == 404) { }
            catch (Exception e) { Debug.LogWarning($"[MatchStart] cancellation pending {id}: {e.Message}"); }
        }
        public async Task RegisterAsync(MatchHistoryData match)
        {
            if (!LoadOwner() || match.PlayerAUserId != owner) throw new InvalidOperationException("Invalid match owner");
            LastStartError = ""; LastMatchId = match.MatchId;
            try
            {
                await GameApiClient.Request<object>("/api/matches", "POST", new Registration { RequestId = match.MatchId, OpponentUserId = match.PlayerBUserId, HallId = match.HallIdx, Rules = match.Rules });
                await ReadyAsync(match.MatchId, match.Rules);
            }
            catch (GameApiException e) { LastStartError = e.UserMessage; throw; }
        }
        public async Task<bool> ReadyAsync(string id, MatchRulesContract rules)
        {
            LastStartError = ""; LastMatchId = id;
            try
            {
                var reply = await GameApiClient.Request<ReadyReply>("/api/matches/" + id + "/ready", "POST", new ReadyBody { Rules = rules });
                return reply.Playing;
            }
            catch (GameApiException e) { LastStartError = e.UserMessage; throw; }
        }
        public async Task WaitPlayingAsync(string id)
        {
            for (int i=0; i<25; i++)
            {
                try { if ((await GetState(id)).Phase == "Playing") { Track(id); return; } }
                catch (GameApiException e) when(e.Status == 404) { }
                await Task.Delay(400);
            }
            throw new InvalidOperationException("서버의 경기 시작 승인이 지연되었습니다.");
        }
        public async Task<State> GetState(string id) => await GameApiClient.Request<State>("/api/matches/" + id);
        public void Track(string id)
        {
            if (!LoadOwner()) return;
            active.Clear();
            active.Add(id);
            trackedRoom = Photon.Pun.PhotonNetwork.CurrentRoom;
            peerDecisionDeadline = 0;
            LastMatchId = id; LastStatus = "경기 진행 중";
        }
        public void AwaitPeerDecision(string id)
        {
            // A player still at the table must be distinguishable from a double
            // disconnect until the 15+30s server grace expires. Never follow them
            // into the lobby or a different room.
            if (active.Contains(id)) peerDecisionDeadline = Time.realtimeSinceStartupAsDouble + 55;
        }
        public void StopHeartbeat(string id) { active.Remove(id); }
        public void QueueSurrender(string id)
        {
            if (!LoadOwner()) return;
            active.Remove(id);
            if (journal.Writes.Find(w=>w.MatchId == id) == null)
                journal.Writes.Add(new PendingWrite { MatchId = id, Surrender = true });
            Persist(); nextTick = 0;
        }
        public async Task SurrenderAsync(string id)
        {
            await FlushCoinCheckpoints();
            await GameApiClient.Request<object>("/api/matches/"+id+"/surrender", "POST"); active.Remove(id);
            await BackendGame.Instance.LoadAsync();
        }
        public async void RecordMatch(MatchHistoryData match, Action onSaved = null, Action<Exception> onFailed = null)
        {
            try
            {
                if (match.Status == "Preparing") await RegisterAsync(match);
                else if (match.Status == "Playing") Track(match.MatchId);
                onSaved?.Invoke();
            }
            catch(Exception e) { LastStatus = "서버 저장 실패: " + (e is GameApiException api ? api.UserMessage : e.Message); Debug.LogWarning(LastStatus); onFailed?.Invoke(e); }
        }
        public void RecordPlayer(UserMatchHistoryData player)
        {
            if (!LoadOwner() || player.UserId != owner) throw new InvalidOperationException("Invalid report owner");
            LastMatchId = player.MatchId;
            if (string.IsNullOrEmpty(player.Result)) return;
            var report = new ResultBody { ScoreA = player.SeatNo == 0 ? player.Score : player.OpponentScore,
                ScoreB = player.SeatNo == 0 ? player.OpponentScore : player.Score,
                WinnerSeat = player.Result == "Draw" ? -1 : player.Result == "Win" ? player.SeatNo : 1 - player.SeatNo };
            if (Assets.Scripts.Exert.Network.NetworkManager.TryGetExistingNetwork(out var net) &&
                net is Assets.Scripts.Exert.Network.PunNetwork pun && pun.LegacyMatchId == player.MatchId)
                report.CoinEvents = pun.ScoringCoinEvents;
            var existing = journal.Writes.Find(w=>w.MatchId == player.MatchId);
            if(existing == null) journal.Writes.Add(new PendingWrite { MatchId = player.MatchId, Report = report });
            Persist(); LastStatus = "정산 대기 중"; nextTick = 0;
        }
        async void Update()
        {
            if (busy || Time.realtimeSinceStartup < nextTick || string.IsNullOrEmpty(GameApiClient.UserId)) return;
            busy = true;
            try
            {
                // Account changes are applied only between requests; never send an old journal as another user.
                busy = false; if (!LoadOwner()) return; busy = true;
                string current = owner;
                await FlushCoinCheckpoints();
                foreach(var id in new List<string>(active))
                {
                    // A locally disconnected Photon participant must not keep itself alive via HTTP.
                    if (!Photon.Pun.PhotonNetwork.IsConnectedAndReady || !Photon.Pun.PhotonNetwork.InRoom ||
                        trackedRoom == null || trackedRoom != Photon.Pun.PhotonNetwork.CurrentRoom ||
                        (peerDecisionDeadline > 0 && Time.realtimeSinceStartupAsDouble >= peerDecisionDeadline))
                    { active.Remove(id); continue; }
                    try
                    {
                        await GameApiClient.Request<object>("/api/matches/"+id+"/heartbeat", "POST");
                        if(current != GameApiClient.UserId) return;
                        await Observe(id);
                    }
                    catch (GameApiException e) when (e.Status == 403 || e.Status == 404)
                    {
                        active.Remove(id);
                        if (id == LastMatchId) LastStatus = "경기 상태 확인 필요: " + e.Message;
                    }
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (PauseWritesForDevelopmentTest) return;
#endif
                foreach(var write in new List<PendingWrite>(journal.Writes))
                {
                    if(current != GameApiClient.UserId) return;
                    try
                    {
                        // Reconnection may find a timeout receipt already applied by the server.
                        var state = await Observe(write.MatchId);
                        if(current != GameApiClient.UserId) return;
                        if(state.Phase != "Applied" && !state.Disputed)
                        {
                            await GameApiClient.Request<object>("/api/matches/"+write.MatchId+(write.Surrender ? "/surrender" : "/result"), "POST",write.Report);
                            if(current != GameApiClient.UserId) return;
                            state = await Observe(write.MatchId);
                        }
                        if(current != GameApiClient.UserId) return;
                        if(state.Phase == "Applied") { journal.Writes.Remove(write); Persist(); }
                    }
                    catch (GameApiException e) when (e.Status == 400 || e.Status == 403 || e.Status == 404 || e.Status == 409)
                    {
                        // Preserve the request for review without blocking unrelated valid results.
                        if (write.MatchId == LastMatchId) LastStatus = "결과 확인 필요 (" + write.MatchId + "): " + e.Message;
                    }
                }
            }
            catch(Exception e) { LastStatus = "저장 재시도 대기: " + e.Message; }
            finally { busy = false; nextTick = Time.realtimeSinceStartup + 4; }
        }
        async Task<State> Observe(string id)
        {
            var state = await GetState(id);
            if(state.Phase == "Applied") { active.Remove(id); applied.Add(id); if (id == LastMatchId) LastStatus = "정산 완료"; await BackendGame.Instance.LoadAsync(); }
            else if(state.Disputed) { active.Remove(id); if (id == LastMatchId) LastStatus = "결과 불일치: 확인 필요"; }
            return state;
        }
    }
}
