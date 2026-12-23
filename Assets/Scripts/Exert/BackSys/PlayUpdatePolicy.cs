using System;

namespace Assets.Scripts.Exert.BackSys
{
    [Serializable]
    public sealed class PlayUpdatePolicy
    {
        public const string Package = "com.starloft.magiccushion";
        public const string StoreUrl = "https://play.google.com/store/apps/details?id=" + Package;
        public int LatestCode, MinimumCode;
        public string Message = "";

        public enum Prompt { None, Optional, Required, CheckFailed }

        // A missing policy (older API) or an empty Unity JSON object must not gate login.
        public static Prompt Evaluate(PlayUpdatePolicy policy, string package, int installed, int deferred)
        {
            if (package != Package || policy == null || policy.MinimumCode < 1 ||
                policy.LatestCode < policy.MinimumCode || policy.LatestCode > 2100000000)
                return Prompt.None;
            if (installed <= 0) return policy.MinimumCode > 1 ? Prompt.CheckFailed : Prompt.None;
            if (installed < policy.MinimumCode) return Prompt.Required;
            if (installed >= policy.LatestCode || deferred == policy.LatestCode) return Prompt.None;
            return Prompt.Optional;
        }
    }
}
