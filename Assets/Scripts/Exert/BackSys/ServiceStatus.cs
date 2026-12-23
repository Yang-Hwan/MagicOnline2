using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    // Shared by the login, menu and table views. Never infer an end from the device clock.
    public static class ServiceStatus
    {
        [Serializable] public sealed class Window
        {
            public long Id;
            public int Revision;
            public bool Emergency, Active;
            public string Scope, Message, StartsAt, EndsAt, StopMatchesAt;
            public string Label => Scope=="Shop" ? "상점" : Scope=="NewMatch" ? "신규 대전" : "전체 서비스";
        }
        [Serializable] public sealed class Snapshot
        {
            public string State,ServerTime;
            public string[] BlockedFeatures;
            public Window[] Windows;
            public int RetryAfterSeconds;
            public PlayUpdatePolicy AndroidPlayUpdate;
        }
        [Serializable] public sealed class Notice
        {
            public long Id;
            public int Priority, Version;
            public string Title, Body, StartsAt, EndsAt, UpdatedAt;
            public bool Read, LoginPopup, Pinned;
        }
        [Serializable] public sealed class Notices { public Notice[] Rows; }

        static Snapshot cached;
        static string endpoint;
        static Task<Snapshot> pending;
        static float next;
        static int generation;
        public static Snapshot Current => endpoint==GameApiClient.BaseUrl ? cached : null;
        public static bool Due => Time.realtimeSinceStartup>=next || endpoint!=GameApiClient.BaseUrl;
        public static bool Blocks(string key) => Current?.BlockedFeatures!=null && Array.IndexOf(cached.BlockedFeatures,key)>=0;
        public static void Invalidate() { next=0; generation++; pending=null; }
        public static DateTimeOffset Korea(string s) =>
            DateTimeOffset.Parse(s,CultureInfo.InvariantCulture).ToOffset(TimeSpan.FromHours(9));
        public static string TimeText(string s) => Korea(s).ToString("MM.dd HH:mm");
        public static string Range(string a,string b) => TimeText(a)+" ~ "+Korea(b).ToString(Korea(a).Date==Korea(b).Date?"HH:mm":"MM.dd HH:mm");
        public static Task<Snapshot> Refresh(bool force=false)
        {
            if(endpoint!=GameApiClient.BaseUrl){Invalidate();endpoint=GameApiClient.BaseUrl;cached=null;}
            if(pending!=null && !pending.IsCompleted)return pending;
            if(!force&&!Due)return Task.FromResult(cached);
            return pending=Fetch(generation);
        }
        static async Task<Snapshot> Fetch(int version)
        {
            try{
                var s=await GameApiClient.Request<Snapshot>("/api/operations/status",authenticated:false,timeoutSeconds:6);
                if(version!=generation)return null;
                if(s==null || s.Windows==null || s.BlockedFeatures==null ||
                   (s.State!="Normal" && s.State!="Scheduled" && s.State!="Partial" && s.State!="Maintenance") ||
                   (Array.IndexOf(s.BlockedFeatures,"All")>=0 && !Array.Exists(s.Windows,w=>w.Scope=="All"&&w.Active)))
                    throw new FormatException("Invalid service status");
                Korea(s.ServerTime);
                foreach(var w in s.Windows){Korea(w.StartsAt);Korea(w.EndsAt);Korea(w.StopMatchesAt);}
                next=Time.realtimeSinceStartup+Mathf.Clamp(s.RetryAfterSeconds,1,30);
                return cached=s;
            }
            catch(Exception){
                if(version==generation){cached=null;next=Time.realtimeSinceStartup+5;}
                return null;
            }
        }
        public static string MatchBanner()
        {
            if(Due)_=Refresh();
            var s=Current;
            if(s==null)return null;
            foreach(var w in s.Windows)
                if(w.Scope!="Shop"&&(w.Active||Blocks("NewMatch")))
                    return (w.Emergency?"긴급 점검 중":w.Active?"점검 중":"점검 예정")+"   |   진행 중인 경기는 끝까지 플레이할 수 있습니다.";
            return null;
        }
    }
}
