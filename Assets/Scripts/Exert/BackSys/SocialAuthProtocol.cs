#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Assets.Scripts.Exert.BackSys
{
    // Shared by the Unity client and API. The app verifier never enters a browser URL.
    public static class SocialAuthProtocol
    {
        public const int Version = 2, LifetimeSeconds = 300;
        public const string Scheme = "app.railway.up.gameapi-production-f56e5269";
        public const string Path = "/social/complete";
        public const string AppReturn = Scheme + ":" + Path;
        public static string Secret()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            var text = new StringBuilder(64);
            foreach (byte value in bytes) text.Append(value.ToString("x2"));
            return text.ToString();
        }
        public static string Challenge(string verifier)
        {
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
        public static bool IsSecret(string? value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char c in value) if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            return true;
        }
        public static bool IsChallenge(string? value)
        {
            if (value == null || value.Length != 43) return false;
            foreach (char c in value)
                if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            return true;
        }
        public static bool IsReturnUrl(string? value)
        {
            if (value == AppReturn) return true;
            return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "http" &&
                uri.Host == "127.0.0.1" && uri.Port >= 1024 && uri.AbsolutePath == Path &&
                uri.UserInfo == "" && uri.Query == "" && uri.Fragment == "" &&
                value == "http://127.0.0.1:" + uri.Port + Path;
        }
        public static bool TryReadReturn(string? value, string returnUrl, string state, out string? code, out string? error)
        {
            code = error = null;
            if (!IsReturnUrl(returnUrl) || !IsSecret(state) || value == null || value.Length > 1024 ||
                !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Fragment != "") return false;
            if (value.Split('?')[0] != returnUrl || uri.Query.Length < 2) return false;
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (var part in uri.Query.Substring(1).Split('&'))
                {
                    var pair = part.Split('=');
                    if (pair.Length != 2) return false;
                    string key = Uri.UnescapeDataString(pair[0]), data = Uri.UnescapeDataString(pair[1]);
                    if (fields.ContainsKey(key) || (key != "state" && key != "code" && key != "error")) return false;
                    fields.Add(key, data);
                }
            }
            catch (UriFormatException) { return false; }
            if (fields.Count != 2 || !fields.TryGetValue("state", out var actual) || actual != state) return false;
            if (fields.TryGetValue("code", out var result) && IsSecret(result)) { code = result; return true; }
            if (fields.TryGetValue("error", out result) && (result == "SocialCancelled" || result == "SocialFailed"))
            { error = result; return true; }
            return false;
        }
    }
}
