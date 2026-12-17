using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class TurnFeedback
    {
        public const string VibrationPreference = "Feedback.MultiplayerTurnVibration";
        public const long VibrationMilliseconds = 250;
        public const long VibrationGapMilliseconds = 120;
        public static bool VibrationEnabled
        {
            get => PlayerPrefs.GetInt(VibrationPreference, 1) != 0;
            set { PlayerPrefs.SetInt(VibrationPreference, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        // Preview only an explicit off-to-on tap, never a settings load or restore.
        public static void ToggleVibration()
        {
            bool enabled = !VibrationEnabled;
            VibrationEnabled = enabled;
            if (enabled) Vibrate("settings");
        }

        public static void Notify(bool ownTurn, bool multiplayer)
        {
            GameAudio.Play(ownTurn ? SoundCue.TurnLocal : SoundCue.TurnOther, ownTurn ? .55f : .4f);
            if (multiplayer && ownTurn) Vibrate("turn");
        }

        static void Vibrate(string source)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!VibrationEnabled || !Application.isPlaying || !Application.isFocused)
            {
                Debug.Log($"[TurnFeedback] {source} skipped: enabled={VibrationEnabled} playing={Application.isPlaying} focused={Application.isFocused}");
                return;
            }
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null)
                {
                    Debug.LogWarning($"[TurnFeedback] {source} skipped: no Android activity");
                    return;
                }
                using var haptics = new AndroidJavaClass("com.starloft.magic.TurnHaptics");
                haptics.CallStatic("pulse", activity, VibrationMilliseconds, VibrationGapMilliseconds, source);
            }
            catch (System.Exception error)
            {
                // JNI failures must not interrupt the match or the settings switch.
                Debug.LogWarning($"[TurnFeedback] {source} failed: {error}");
            }
#endif
        }
    }
}
