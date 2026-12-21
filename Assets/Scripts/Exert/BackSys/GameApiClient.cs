using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Assets.Scripts.Exert.BackSys
{
    public sealed class GameApiException : Exception
    {
        public readonly long Status;
        internal readonly string FailedPath;
        internal readonly UnityWebRequest.Result Result;
        internal readonly ulong ReceivedBytes;
        internal readonly bool TimedOut;
        public GameApiException(long status, string code) : base(code) { Status = status; }
        internal GameApiException(long status, string code, string path, UnityWebRequest.Result result,
            ulong receivedBytes, bool timedOut) : this(status, code)
        {
            FailedPath = path;
            Result = result;
            ReceivedBytes = receivedBytes;
            TimedOut = timedOut;
        }

        // A transfer can fail after the server has already returned HTTP 200.
        internal bool TransientReadFailure => Message != "Maintenance" &&
            (Status <= 0 || Status == 408 || Status == 500 || Status == 502 || Status == 503 || Status == 504 ||
             (Status >= 200 && Status < 300 &&
              (Result == UnityWebRequest.Result.ConnectionError || Result == UnityWebRequest.Result.DataProcessingError)));
        public string UserMessage => Status==503 && Message=="Maintenance" ? "점검 중인 기능입니다. 메인에서 종료 예정 시각을 확인해 주세요." :
            Message == "MatchProtocolMismatch" ? "게임과 서버 버전이 다릅니다. 게임을 업데이트한 후 다시 로그인해 주세요." :
            Message == "MatchRulesMismatch" ? "경기장 규칙이 변경됐습니다. 다시 로그인해 경기장 정보를 갱신해 주세요." :
            Message == "UnsupportedMatchRuntime" || Message == "UnsupportedMatchRules" ? "현재 게임에서 지원하지 않는 경기 규칙입니다." : Message;
    }
    public static class GameApiClient
    {
        [Serializable] public sealed class Config { public string BaseUrl = "http://127.0.0.1:5080"; }
        [Serializable] public sealed class Credentials { public string LoginId, Password; }
        [Serializable] public sealed class Tokens { public string UserId, AccessToken, RefreshToken, AccessExpiresAt; }
        [Serializable] sealed class TokenInput { public string RefreshToken; }
        [Serializable] sealed class GuestInput { public string Secret; public bool Create; }
        [Serializable] sealed class LinkInput { public string Secret, LoginId, Password; }
        [Serializable] sealed class SavedLogin { public string Login, Refresh, User; public bool Guest; }
        [Serializable] sealed class Error { public string Code; }
        static readonly SemaphoreSlim refreshing = new SemaphoreSlim(1, 1);
        static Tokens tokens;
        static int generation;
        static string baseUrl;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlaySession()
        {
            // Also reset when Enter Play Mode has domain reload disabled.
            Clear();
            baseUrl = null;
            LoginNotice=null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            OfflineForDevelopmentTest = false;
#endif
        }
#if UNITY_EDITOR
        public static void ReloadEndpointForEditor()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before switching API servers.");
            Clear();
            baseUrl = null;
        }
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Local integration fault injection; never compiled into release players.
        public static bool OfflineForDevelopmentTest { get; set; }
#endif
        public static string UserId => tokens?.UserId ?? "";
        public static string LoginId { get; private set; }
        public static string BaseUrl
        {
            get
            {
                if (baseUrl == null)
                {
                    var file = Resources.Load<TextAsset>("GameApiConfig");
                    var config = file ? JsonUtility.FromJson<Config>(file.text) : new Config();
                    var uri = new Uri(config.BaseUrl);
                    if (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback))
                        throw new InvalidOperationException("API에는 HTTPS 주소를 사용하세요. 로컬 루프백만 HTTP를 허용합니다.");
                    baseUrl = config.BaseUrl.TrimEnd('/');
                }
                return baseUrl;
            }
        }
        public static async Task Login(string login, string password, bool register = false)
        {
            Clear();
            int started = generation;
            var reply = await Request<Tokens>("/api/auth/" + (register ? "register" : "login"), "POST", new Credentials { LoginId = login, Password = password }, false);
            if (started != generation) throw new InvalidOperationException("AccountChanged");
            tokens = reply; LoginId = login;
            try { ForgetLinkedGuest(); }
            catch (Exception) { Debug.LogWarning("이 기기의 이전 게스트 정보를 지울 수 없습니다."); }
        }
        static void ForgetLinkedGuest()
        {
            if (LoginVault.Read("guest-owner") != UserId) return;
            LoginVault.Save("guest", "");
            LoginVault.Save("guest-owner", "");
        }

        public static async Task<bool> LinkGuest(string login, string password)
        {
            int started = generation;
            if (!IsGuest || !HasGuest || LoginVault.Read("guest-owner") != UserId)
                throw new GameApiException(403,"GuestLinkUnavailable");
            await StageSync.Sync();
            if (started != generation || !IsGuest) throw new InvalidOperationException("AccountChanged");
            var reply = await Request<Tokens>("/api/auth/guest/link","POST",
                new LinkInput { Secret=LoginVault.Read("guest"), LoginId=login, Password=password });
            if (started != generation || reply.UserId != UserId) throw new InvalidOperationException("AccountChanged");
            IsGuest = false;
            LoginId = login;
            UserInfo.userInfo.gamerId = login;
            try
            {
                SetAutoLogin(remember);
                ForgetLinkedGuest();
                return true;
            }
            catch (Exception) { return false; } // Server already committed. Direct login still works.
        }
        [Serializable] public sealed class SocialOptions { public bool Google,Naver; public int Protocol; }
        [Serializable] public sealed class SocialLinks { public string[] Providers; }
        [Serializable] public sealed class SocialStart { public string Url,Ticket; public int Protocol; [NonSerialized] public int Generation; }
        [Serializable] sealed class SocialBegin { public string CodeChallenge,ReturnUrl,ClientState; }
        [Serializable] sealed class SocialProof { public string Ticket,Code,Verifier,GuestKey; }
        [Serializable] sealed class SocialReply { public string UserId,LoginId; public Tokens Tokens; }
        public static Task<SocialOptions> SocialProviders() =>
            Request<SocialOptions>("/api/social/providers",authenticated:false);
        public static async Task<SocialStart> BeginSocial(string provider,bool link,SocialAuthSession session)
        {
            int started=generation;
            var result=await Request<SocialStart>((link?"/api/me/social/":"/api/social/")+provider+"/begin-auto","POST",
                new SocialBegin { CodeChallenge=session.Challenge,ReturnUrl=session.ReturnUrl,ClientState=session.State },link);
            if (started!=generation) throw new InvalidOperationException("AccountChanged");
            if (result==null || result.Protocol!=SocialAuthProtocol.Version) throw new InvalidOperationException("SocialUpdateRequired");
            result.Generation=started;
            return result;
        }
        public static async Task FinishSocial(SocialStart flow,string code,string verifier,bool link)
        {
            int started=flow.Generation;
            if (started!=generation) throw new InvalidOperationException("AccountChanged");
            if (link) await StageSync.Sync();
            if (started!=generation) throw new InvalidOperationException("AccountChanged");
            var result=await Request<SocialReply>(link?"/api/me/social/finish-auto":"/api/social/finish-auto","POST",
                new SocialProof { Ticket=flow.Ticket, Code=code, Verifier=verifier, GuestKey=link && IsGuest ? LoginVault.Read("guest") : "" },link);
            if (generation!=started || (link ? result.UserId!=UserId : result.Tokens?.UserId!=result.UserId))
                throw new InvalidOperationException("AccountChanged");
            if (!link) { Clear(); tokens=result.Tokens; }
            LoginId=result.LoginId;
            IsGuest=false;
            if (link) UserInfo.userInfo.gamerId=LoginId;
            try { SetAutoLogin(link ? remember : AutoLoginPreferred); ForgetLinkedGuest(); }
            catch (Exception) { Debug.LogWarning("기기 로그인 저장 실패. 다음 실행 시 직접 로그인해 주세요."); }
        }
        static bool remember;
        public static bool IsGuest { get; private set; }
        public static bool AutoLoginEnabled => remember;
        static string PreferenceKey => "MagicCushion.AutoLogin."+BaseUrl;
        public static bool AutoLoginPreferred => PlayerPrefs.GetInt(PreferenceKey,1)!=0;
        static string LoginNotice;
        public static string TakeLoginNotice()
        {
            var message=LoginNotice;
            LoginNotice=null;
            return message;
        }
        public static void ChooseAutoLogin(bool enabled)
        {
            SetAutoLogin(enabled);
            PlayerPrefs.SetInt(PreferenceKey,enabled?1:0);
            PlayerPrefs.Save();
        }
        public static bool HasGuest => !string.IsNullOrEmpty(LoginVault.Read("guest"));

        public static void SetAutoLogin(bool enabled)
        {
            if (enabled && tokens == null) return;
            LoginVault.Save("session", enabled ? JsonUtility.ToJson(new SavedLogin {
                Login = LoginId, User = UserId, Guest = IsGuest,
                Refresh = IsGuest ? "" : tokens.RefreshToken
            }) : "");
            remember = enabled;
        }

        public static async Task GuestLogin(bool restore=false)
        {
            Clear();
            int started = generation;
            var key = LoginVault.Read("guest");
            if (string.IsNullOrEmpty(key))
            {
                var bytes = new byte[32];
                using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                key = BitConverter.ToString(bytes).Replace("-", "");
                // Persist before sending. A lost first response must not mint another player.
                LoginVault.Save("guest", key);
            }
            var owner = LoginVault.Read("guest-owner");
            var reply = await Send<Tokens>("/api/auth/guest", "POST",
                new GuestInput { Secret = key, Create = string.IsNullOrEmpty(owner) }, null,restore);
            if (started != generation) throw new InvalidOperationException("AccountChanged");
            if (!string.IsNullOrEmpty(owner) && owner != reply.UserId) throw new InvalidOperationException("AccountChanged");
            if (string.IsNullOrEmpty(owner)) LoginVault.Save("guest-owner", reply.UserId);
            tokens = reply;
            LoginId = "guest:" + reply.UserId.Replace("-", "");
            IsGuest = true;
        }

        public static async Task<bool> RestoreLogin()
        {
            if (!AutoLoginPreferred) return false;
            var json = LoginVault.Read("session");
            if (string.IsNullOrEmpty(json)) return false;
            var saved = JsonUtility.FromJson<SavedLogin>(json);
            if (saved.Guest)
            {
                if (!HasGuest || LoginVault.Read("guest-owner") != saved.User)
                    throw new InvalidOperationException("게스트 정보를 확인할 수 없습니다.");
                await GuestLogin(true);
            }
            else
            {
                Clear();
                int started = generation;
                Tokens reply;
                try { reply = await Send<Tokens>("/api/auth/refresh", "POST", new TokenInput { RefreshToken = saved.Refresh }, null,true); }
                catch (GameApiException e) when (e.Status == 401 && started == generation)
                {
                    SetAutoLogin(false);
                    throw;
                }
                if (started != generation || reply.UserId != saved.User) throw new InvalidOperationException("AccountChanged");
                tokens = reply;
                LoginId = saved.Login;
            }
            SetAutoLogin(true);
            return true;
        }

        public static void Clear() { generation++; tokens = null; LoginId = ""; IsGuest = remember = false; BackendChart.ClearArenaAccess(); Assets.Scripts.Exert.Network.MatchEquipmentRuntime.ClearLocal(); }
        public static async Task LeaveAccount(bool switching)
        {
            if (IsGuest && (!HasGuest || LoginVault.Read("guest-owner")!=UserId))
                throw new InvalidOperationException("GuestKeyUnavailable");
            // Clear the saved session before disconnecting. The unlinked guest key is separate.
            bool keepAutomatic=switching && remember;
            if (remember || !string.IsNullOrEmpty(LoginVault.Read("session"))) SetAutoLogin(false);
            PlayerPrefs.SetInt(PreferenceKey,keepAutomatic?1:0);
            PlayerPrefs.Save();
            LoginNotice=switching ? "다른 계정으로 로그인해 주세요." : "로그아웃했습니다. 자동 로그인이 꺼졌습니다.";
            try { await Logout(); }
            catch (Exception) { LoginNotice="기기에서 로그아웃했습니다. 서버 연결 종료는 확인하지 못했습니다."; }
        }
        public static async Task Logout()
        {
            MobilePush.Logout();
            try { if (tokens!=null) await Request<object>("/api/auth/logout","POST"); }
            finally
            {
                try { if (remember) SetAutoLogin(false); }
                finally { Clear(); }
            }
        }
        // Only opt in for read-only login data. Never replay authentication,
        // attendance, or a failed token refresh on behalf of a chart request.
        internal static async Task<T> GetLoginData<T>(string path, Action<string> progress)
        {
            const int maxRetries = 3;
            int session = generation;
            for (int attempt = 0; ; attempt++)
            {
                if (session != generation) throw new InvalidOperationException("AccountChanged");
                var start = Time.realtimeSinceStartupAsDouble;
                try
                {
                    var data = await Request<T>(path);
                    if (attempt > 0)
                    {
                        Debug.Log($"[LoginData] GET {path} recovered retry={attempt}");
                        progress?.Invoke("게임 정보를 불러오고 있습니다.");
                    }
                    return data;
                }
                catch (GameApiException e) when (e.FailedPath == path && session == generation)
                {
                    bool retry = attempt < maxRetries && e.TransientReadFailure;
                    var elapsed = (Time.realtimeSinceStartupAsDouble - start) * 1000;
                    Debug.LogWarning($"[LoginData] GET {path} attempt={attempt + 1} http={e.Status} result={e.Result} " +
                        $"timeout={e.TimedOut} bytes={e.ReceivedBytes} elapsedMs={elapsed:F0} retry={retry}");
                    if (!retry) throw;
                    progress?.Invoke($"게임 정보 다시 연결 중 ({attempt + 1}/{maxRetries})");
                    await Task.Delay(500 << attempt);
                }
            }
        }

        public static async Task<T> Request<T>(string path, string method = "GET", object body = null, bool authenticated = true, int timeoutSeconds = 12)
        {
            var owner = UserId; var access = tokens?.AccessToken;
            int started = generation;
            try
            {
                var reply = await Send<T>(path, method, body, authenticated ? access : null, timeoutSeconds: timeoutSeconds);
                if (authenticated && started != generation) throw new InvalidOperationException("AccountChanged");
                return reply;
            }
            catch (GameApiException e) when (authenticated && e.Status == 401 && tokens != null)
            {
                await refreshing.WaitAsync();
                try
                {
                    if (started != generation || owner != UserId) throw new InvalidOperationException("AccountChanged");
                    if (tokens.AccessToken == access)
                    {
                        var rotated = await Send<Tokens>("/api/auth/refresh", "POST", new TokenInput { RefreshToken = tokens.RefreshToken }, null);
                        if (started != generation) throw new InvalidOperationException("AccountChanged");
                        tokens = rotated;
                        if (remember && !IsGuest) SetAutoLogin(true);
                    }
                }
                finally { refreshing.Release(); }
                if (started != generation || owner != UserId) throw new InvalidOperationException("AccountChanged");
                var retried = await Send<T>(path, method, body, tokens.AccessToken, timeoutSeconds: timeoutSeconds);
                if (started != generation || owner != UserId) throw new InvalidOperationException("AccountChanged");
                return retried;
            }
        }
        static async Task<T> Send<T>(string path, string method, object body, string access,bool restore=false, int timeoutSeconds = 12)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (OfflineForDevelopmentTest) throw new GameApiException(0, "DevelopmentNetworkUnavailable");
#endif
            using (var request = new UnityWebRequest(BaseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer(); request.timeout = timeoutSeconds;
                if (restore) request.SetRequestHeader("X-Game-Restore","1");
                if (body != null) { request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body))); request.SetRequestHeader("Content-Type", "application/json"); }
                if (!string.IsNullOrEmpty(access)) request.SetRequestHeader("Authorization", "Bearer " + access);
                var completion = new TaskCompletionSource<bool>();
                var operation = request.SendWebRequest(); operation.completed += _ => completion.TrySetResult(true);
                if (operation.isDone) completion.TrySetResult(true);
                await completion.Task;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    string code = "서버에 연결할 수 없습니다.";
                    if (request.result == UnityWebRequest.Result.ProtocolError)
                        try { code = JsonUtility.FromJson<Error>(request.downloadHandler.text)?.Code ?? code; } catch (ArgumentException) { }
                    if(request.responseCode==503 && code=="Maintenance") ServiceStatus.Invalidate();
                    string error = request.error ?? "";
                    bool timedOut = error.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
                    throw new GameApiException(request.responseCode, code, path, request.result, request.downloadedBytes, timedOut);
                }
                var text = request.downloadHandler.text;
                if (typeof(T) == typeof(string)) return (T)(object)text;
                if (typeof(T) == typeof(object)) return default;
                return string.IsNullOrEmpty(text) || text == "null" ? default : JsonUtility.FromJson<T>(text);
            }
        }
    }
}
