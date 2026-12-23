using System.Text.Json;
using Assets.Scripts.Exert.BackSys;
using Prompt = Assets.Scripts.Exert.BackSys.PlayUpdatePolicy.Prompt;

static class PlayUpdateChecks
{
    public static void Run(JsonElement status, Action<bool, string> check)
    {
        var live = status.GetProperty("AndroidPlayUpdate").Deserialize<PlayUpdatePolicy>(
            new JsonSerializerOptions { IncludeFields = true })!;
        check(live.MinimumCode >= 1 && live.MinimumCode <= live.LatestCode && live.Message != null,
            "anonymous status includes a valid Play policy matching the Unity field names");
        var policy = new PlayUpdatePolicy { LatestCode = 6, MinimumCode = 4 };
        Prompt For(int installed, int deferred = 0) =>
            PlayUpdatePolicy.Evaluate(policy, PlayUpdatePolicy.Package, installed, deferred);
        check(For(3) == Prompt.Required && For(4) == Prompt.Optional, "minimum code is inclusive");
        check(For(5) == Prompt.Optional && For(6) == Prompt.None && For(7) == Prompt.None,
            "current and newer Play builds do not prompt");
        check(For(4, 6) == Prompt.None && For(4, 5) == Prompt.Optional, "defer only the offered release");
        policy.MinimumCode = 5;
        check(For(4, 6) == Prompt.Required, "raising the minimum overrides a previous deferral");
        check(For(0) == Prompt.CheckFailed, "unreadable version cannot bypass a required update");
        check(PlayUpdatePolicy.Evaluate(policy, "com.UnityTechnologies.com.unity.template.urpblank", 2, 0)
            == Prompt.None, "standalone APK skips Play prompts");
        policy.MinimumCode = 1;
        check(For(4, 6) == Prompt.None && For(4) == Prompt.Optional, "rollback releases the gate");
        policy.MinimumCode = 7;
        check(For(4) == Prompt.None && PlayUpdatePolicy.Evaluate(null!, PlayUpdatePolicy.Package, 4, 0)
            == Prompt.None, "invalid or missing policy cannot lock out clients");
    }
}
