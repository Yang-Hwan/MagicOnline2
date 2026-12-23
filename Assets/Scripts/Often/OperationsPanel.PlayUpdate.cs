using Assets.Scripts.Exert.BackSys;
using UnityEngine;
using Prompt = Assets.Scripts.Exert.BackSys.PlayUpdatePolicy.Prompt;

namespace Assets.Scripts.Often
{
    public sealed partial class OperationsPanel
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // A new app process prompts again. Logging out and retrying in this process do not.
        static int deferredPlayCode;
#endif
        bool ShowPlayUpdate(PlayUpdatePolicy policy)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Application.identifier != PlayUpdatePolicy.Package || policy == null) return false;
            int installed = 0;
            try { installed = DevicePresence.AndroidVersionCode(); }
            catch (System.Exception) { Debug.LogWarning("설치된 Android 버전 코드를 확인하지 못했습니다."); }
            var prompt = PlayUpdatePolicy.Evaluate(policy, Application.identifier, installed, deferredPlayCode);
            if (prompt == Prompt.None) return false;

            string key = $"Play/{installed}/{policy.LatestCode}/{policy.MinimumCode}/{policy.Message}";
            if (cover && stamp == key) return true;
            Remove(ref reader);
            Remove(ref cover);
            stamp = key;
            cover = Layer("PlayUpdate");
            bool optional = prompt == Prompt.Optional;
            bool unknown = prompt == Prompt.CheckFailed;
            string title = unknown ? "설치 버전을 확인할 수 없습니다" :
                optional ? "새 버전이 있습니다" : "필수 업데이트";
            string guide = unknown ? "다시 확인해 주세요. 문제가 계속되면 게임을 다시 실행해 주세요." :
                optional ? "지금 업데이트하거나 현재 버전으로 계속 플레이할 수 있습니다." :
                "게임을 계속하려면 Google Play에서 업데이트해 주세요.";
            bool details = !string.IsNullOrWhiteSpace(policy.Message);
            float height = details ? 584 : 414;
            float y = (H - height) / 2;
            Panel(cover, "Frame", 258, y, 1156, height, Edge);
            Panel(cover, "Inner", 264, y + 6, 1144, height - 12, Ink);
            Label(cover, "Title", title, 306, y + 32, 1060, 78, 52, Gold);
            Label(cover, "Guide", guide, 306, y + 121, 1060, 62, 34, Color.white);
            string current = unknown ? "확인 불가" : installed.ToString();
            var status = Label(cover, "Version", $"현재 버전 코드 {current}    /    최신 버전 코드 {policy.LatestCode}",
                306, y + 190, 1060, 54, 30, Ice);
            if (details) Paragraph(cover, policy.Message, 347, y + 262, 978, 146, 31);
            float buttons = y + height - 132;
            ButtonAt(cover, "Continue", optional ? "나중에" : "다시 확인", 461, buttons, 340, 88, () => {
                if (optional) deferredPlayCode = policy.LatestCode;
                stamp = null;
                status.text = "버전을 다시 확인하고 있습니다.";
                RefreshView(true);
            }, false);
            ButtonAt(cover, "Update", "업데이트", 831, buttons, 380, 88, () => {
                status.text = "Google Play에서 매직쿠션을 업데이트해 주세요.";
                Application.OpenURL(PlayUpdatePolicy.StoreUrl);
            });
            return true;
#else
            return false;
#endif
        }
    }
}
