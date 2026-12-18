#if DEVELOPMENT_BUILD && !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
using UnityEngine;
using UnityEngine.Rendering;

namespace Assets.Scripts.Often
{
    internal static class MobileRenderingDebugger
    {
        // Disable the three-finger shortcut before URP registers its input handler.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void DisableRuntimeUI()
        {
            var manager = DebugManager.instance;
            if (!manager.enableRuntimeUI) return;
#if UNITY_6000_5 && ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
            // Core RP 17.5 tears down a null persistent window in the public setter.
            // At BeforeSceneLoad there is no updater yet. Set only the flag its
            // AfterSceneLoad callback checks, without constructing any debug UI.
            var startupFlag = typeof(DebugManager).GetField("m_EnableRuntimeUI",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (startupFlag != null && !manager.displayPersistentRuntimeUI)
            {
                startupFlag.SetValue(manager, false);
                Debug.Log($"[MobileRenderingDebugger] enableRuntimeUI={manager.enableRuntimeUI}");
                return;
            }
#endif
            manager.enableRuntimeUI = false;
        }
    }
}
#endif
