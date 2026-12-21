using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Assets.Scripts.Prack.BackSys.ChartData;
using Assets.Scripts.Prack.BackSys.GameData;
using UnityEngine;
namespace Assets.Scripts.Exert.BackSys
{
    public class BackendChart
    {
        public static List<CommonCodeData> commonCodeData = new List<CommonCodeData>();
        public static List<SkillMatchData> skillMatchData = new List<SkillMatchData>();
        public static List<AttendanceData> attendanceData = new List<AttendanceData>();
        [Serializable] sealed class Rows<T> { public T[] Items; }
        [Serializable] public sealed class Season
        {
            public bool Enabled, Lights, Snow, Practice, AllHalls;
            public int[] Halls;
            public bool Applies(bool single, int hall) => Enabled && (single ? Practice :
                AllHalls || (Halls != null && Array.IndexOf(Halls, hall) >= 0));
        }
        public static Season Christmas { get; private set; }
        [Serializable] sealed class Protocol { public int Version; public Season Christmas; public bool BypassArenaMaxCoin; }
        static string arenaExemptUser;
        public static bool BypassArenaMaxCoin => !string.IsNullOrEmpty(arenaExemptUser) && arenaExemptUser == GameApiClient.UserId;
        internal static void ClearArenaAccess() => arenaExemptUser = null;
        public static bool CanEnterArena(SkillMatchData hall, long balance) =>
            hall != null && hall.AllowsBalance(balance, BypassArenaMaxCoin);
        static async Task<List<T>> Load<T>(string name, Action<string> progress)
        {
            var json = await GameApiClient.GetLoginData<string>("/api/charts/" + name, progress);
            return new List<T>(JsonUtility.FromJson<Rows<T>>("{\"Items\":" + json + "}").Items);
        }
        public static async Task LoadAllAsync(Action<string> progress = null)
        {
            var account = GameApiClient.UserId;
            Protocol protocol;
            try { protocol = await GameApiClient.GetLoginData<Protocol>("/api/match-protocol", progress); }
            catch (GameApiException e) when (e.Status == 404) { throw new GameApiException(409, "MatchProtocolMismatch"); }
            if (protocol == null || protocol.Version != MatchRulesContract.CurrentVersion)
                throw new GameApiException(409, "MatchProtocolMismatch");
            var codes = await Load<CommonCodeData>("CommonCode", progress);
            var halls = await Load<SkillMatchData>("SkillMatch", progress);
            halls.Sort((a, b) => a.HallIdx.CompareTo(b.HallIdx));
            var attendance = await Load<AttendanceData>("Attendance", progress);
            await Assets.Scripts.Exert.Network.MatchEquipmentRuntime.RefreshLocalAsync(progress);
            if (account != GameApiClient.UserId) throw new InvalidOperationException("AccountChanged");
            arenaExemptUser = protocol.BypassArenaMaxCoin ? account : null;
            Christmas = protocol.Christmas;
            commonCodeData = codes; skillMatchData = halls; attendanceData = attendance;
        }
        public static async void LoadAllChart() { try { await LoadAllAsync(); } catch(Exception e) { Debug.LogWarning(e.Message); } }
        public static void LoadCommonCode() => LoadAllChart();
        public static void LoadSkillMatch() => LoadAllChart();
        public static void LoadAttendance() => LoadAllChart();
    }
}
