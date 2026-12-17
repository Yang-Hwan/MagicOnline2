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
            DebugManager.instance.enableRuntimeUI = false;
        }
    }
}
#endif
