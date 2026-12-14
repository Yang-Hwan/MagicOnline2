using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Assets.Scripts.Often;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    internal static class StageSync
    {
        [Serializable] sealed class Entry { public string Key; public int Best, Spent, Revision; }
        [Serializable] sealed class Batch { public Entry[] Entries; public bool Full; }
        static readonly SemaphoreSlim pending = new SemaphoreSlim(1,1);

        internal static async void Changed(string key)
        {
            if (string.IsNullOrEmpty(GameApiClient.UserId)) return;
            try { await Sync(key); }
            catch (Exception) { Debug.LogWarning("스테이지 기록을 기기에 보관했습니다. 다음 로그인 때 다시 동기화합니다."); }
        }

        // Serialize rapid attempt/win saves. Only acknowledge the snapshot actually sent.
        internal static async Task Sync(string key = null)
        {
            string user = GameApiClient.UserId;
            await pending.WaitAsync();
            try
            {
                if (string.IsNullOrEmpty(user) || user != GameApiClient.UserId) throw new InvalidOperationException("AccountChanged");
                string prefix = StageMissions.ProgressPrefix;
                var changes = new List<Entry>();
                var snapshot = new Dictionary<string,int>();
                IEnumerable<string> keys = key == null ? StageMissions.ProgressKeys() : new[] { key };
                foreach (string id in keys)
                {
                    string local = prefix + id;
                    int value = PlayerPrefs.GetInt(local);
                    snapshot[id] = value;
                    if (PlayerPrefs.HasKey(local) && value != PlayerPrefs.GetInt(local+".synced",-1))
                        changes.Add(new Entry { Key=id, Best=value/10, Spent=value%10, Revision=PlayerPrefs.GetInt(local+".rev") });
                }
                if (key != null && changes.Count == 0) return;
                var result = await GameApiClient.Request<Batch>("/api/me/stages/sync","POST",
                    new Batch { Entries=changes.ToArray(), Full=key==null });
                if (user != GameApiClient.UserId) throw new InvalidOperationException("AccountChanged");
                foreach (var entry in result.Entries)
                {
                    if (!snapshot.TryGetValue(entry.Key,out int before)) continue;
                    string local = prefix + entry.Key;
                    int now = PlayerPrefs.GetInt(local);
                    int saved = entry.Best*10 + entry.Spent;
                    PlayerPrefs.SetInt(local+".rev",entry.Revision);
                    PlayerPrefs.SetInt(local+".synced",saved);
                    PlayerPrefs.SetInt(local,now==before ? saved : Mathf.Max(now/10,entry.Best)*10 + now%10);
                }
                PlayerPrefs.Save();
            }
            finally { pending.Release(); }
        }
    }
}
