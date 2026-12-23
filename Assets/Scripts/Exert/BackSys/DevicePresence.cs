using System;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    public sealed class DevicePresence : MonoBehaviour
    {
        [Serializable] sealed class Report
        {
            public string Installation, Platform, Manufacturer="", Model, OS, Version, Build="", GPU, Graphics;
            public int Width, Height, Memory;
        }

        static DevicePresence instance;
        Report report;
        string owner;
        bool sending,paused;
        float next;

        public static void StartReporting()
        {
            try
            {
                if (!instance)
                {
                    instance=new GameObject("Device presence").AddComponent<DevicePresence>();
                    DontDestroyOnLoad(instance.gameObject);
                }
                instance.owner=GameApiClient.UserId;
                instance.report=Capture();
                instance.next=0;
            }
            catch (Exception) { Debug.LogWarning("기기 정보 수집을 건너뜁니다."); }
        }

        static string Clean(string value)
        {
            var text=new string(Array.FindAll((value??"").ToCharArray(),c=>!char.IsControl(c))).Trim();
            return text.Length<=180 ? text : text.Substring(0,180);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        internal static int AndroidVersionCode()
        {
            using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var manager=activity.Call<AndroidJavaObject>("getPackageManager");
            using var info=manager.Call<AndroidJavaObject>("getPackageInfo",Application.identifier,0);
            return info.Get<int>("versionCode");
        }
#endif

        static Report Capture()
        {
            const string key="MagicCushion.Installation.v1";
            var id=PlayerPrefs.GetString(key);
            if (!Guid.TryParseExact(id,"N",out _))
            {
                id=Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(key,id);
                PlayerPrefs.Save();
            }
            var data=new Report { Installation=id, Platform=Application.platform.ToString(),
                Model=Clean(SystemInfo.deviceModel),OS=Clean(SystemInfo.operatingSystem),
                Version=Clean(Application.version),Memory=Math.Max(0,SystemInfo.systemMemorySize),
                GPU=Clean(SystemInfo.graphicsDeviceName),Graphics=Clean(SystemInfo.graphicsDeviceVersion) };
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var hardware=new AndroidJavaClass("android.os.Build");
                data.Manufacturer=Clean(hardware.GetStatic<string>("MANUFACTURER"));
                data.Model=Clean(hardware.GetStatic<string>("MODEL"));
                data.Build=AndroidVersionCode().ToString();
            }
            catch (Exception) { /* Keep Unity's device information when native fields are unavailable. */ }
#elif UNITY_IOS && !UNITY_EDITOR
            data.Manufacturer="Apple";
#endif
            return data;
        }

        void OnApplicationPause(bool value) { paused=value; if (!value) next=0; }
        void Update()
        {
            if (paused || sending || report==null || Time.realtimeSinceStartup<next ||
                string.IsNullOrEmpty(owner) || owner!=GameApiClient.UserId) return;
            next=Time.realtimeSinceStartup+60;
            Send();
        }
        async void Send()
        {
            sending=true;
            try
            {
                report.Width=Screen.width;
                report.Height=Screen.height;
                await GameApiClient.Request<object>("/api/me/device","POST",report);
            }
            catch (Exception) { /* Optional telemetry must not interrupt login or play. */ }
            finally { sending=false; }
        }
    }
}
