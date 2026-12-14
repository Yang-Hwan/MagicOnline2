using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class TurnFeedback
    {
        public const string VibrationPreference = "Feedback.MultiplayerTurnVibration";
        public const long VibrationMilliseconds = 45;
        public static bool VibrationEnabled
        {
            get => PlayerPrefs.GetInt(VibrationPreference, 1) != 0;
            set { PlayerPrefs.SetInt(VibrationPreference, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static void Notify(bool ownTurn, bool multiplayer)
        {
            GameAudio.Play(ownTurn ? SoundCue.TurnLocal : SoundCue.TurnOther, ownTurn ? .55f : .4f);
            if (multiplayer && ownTurn && VibrationEnabled && Application.isPlaying && Application.isFocused)
                Vibrate();
        }
        static void Vibrate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) return;
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (version.GetStatic<int>("SDK_INT") >= 26)
                {
                    using var effectType = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effectType.CallStatic<AndroidJavaObject>("createOneShot", VibrationMilliseconds, -1);
                    vibrator.Call("vibrate", effect);
                }
                else vibrator.Call("vibrate", VibrationMilliseconds);
            }
            catch (AndroidJavaException) { /* Haptics must never interrupt a match. */ }
#endif
        }
    }
}
