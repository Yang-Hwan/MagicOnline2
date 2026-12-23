using System;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Sight.Surface.Arise;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Sight.Surface.Come
{
    public class PnlLogin : LoginBase
    {
        [SerializeField] NetworkDuty net;
        [SerializeField] GesMember gesMember;
        [SerializeField] Image imgId, imgPw;
        [SerializeField] TMP_InputField inpId, inpPw;
        [SerializeField] Button btnLogin, btnLoginTemp, btnLoginTemp2, btnGuest, btnEntry, btnHashKey;
        bool busy;
        Assets.Scripts.Often.OperationsPanel operations;
        bool resumeSession;
        protected override void Awake()
        {
            base.Awake(); gesMember = transform.parent.GetComponent<GesMember>();
            imgId = transform.Find("InpId").GetComponent<Image>(); inpId = imgId.GetComponent<TMP_InputField>();
            imgPw = transform.Find("InpPw").GetComponent<Image>(); inpPw = imgPw.GetComponent<TMP_InputField>();
            inpPw.contentType = TMP_InputField.ContentType.Password;
            btnLogin = transform.Find("BtnLogin").GetComponent<Button>();
            btnLoginTemp = transform.Find("BtnLoginTemp").GetComponent<Button>(); btnLoginTemp2 = transform.Find("BtnLoginTemp2").GetComponent<Button>();
            btnGuest = transform.Find("BtnGuest").GetComponent<Button>(); btnEntry = transform.Find("BtnEntry").GetComponent<Button>(); btnHashKey = transform.Find("BtnHashKey").GetComponent<Button>();
            btnLogin.onClick.AddListener(() => Authenticate(false));
            btnEntry.onClick.RemoveAllListeners();
            foreach (var button in new[] { btnLoginTemp, btnLoginTemp2 })
            {
                button.onClick.RemoveAllListeners();
                button.interactable = false;
                button.gameObject.SetActive(false);
            }
            btnGuest.gameObject.SetActive(true); btnHashKey.gameObject.SetActive(false);
            btnGuest.onClick.AddListener(BtnGuest_Click);
            if (StarryLoginView.Apply(this, inpId, inpPw, btnLogin, btnEntry, txtMsg))
            {
                fieldNormalColor = Color.clear;
                fieldErrorColor = new Color(1, .2f, .3f, .25f);
            }
        }
        void Start()
        {
            operations=Assets.Scripts.Often.OperationsPanel.Install((RectTransform)transform,inpId.fontAsset,true,
                ()=>!busy,()=>Authenticate(false,restore:!resumeSession,resume:resumeSession));
            ShowSocialButtons();
            var notice=GameApiClient.TakeLoginNotice();
            if (!string.IsNullOrEmpty(notice)) { SetMessage(notice); operations.Force(); return; }
            Authenticate(false, restore:true);
        }

        bool CanLogin() => !busy && !operations.Showing;

        async void ShowSocialButtons()
        {
            var view=GetComponent<StarryLoginView>();
            if (!view) return;
            Assets.Scripts.Often.SocialPanel.BindLogin(view.NaverButton,(RectTransform)transform,inpId.fontAsset,
                "naver","네이버",CanLogin,()=>SocialLogin("naver"));
            Assets.Scripts.Often.SocialPanel.BindLogin(view.GoogleButton,(RectTransform)transform,inpId.fontAsset,
                "google","구글",CanLogin,()=>SocialLogin("google"));
            try
            {
                var options=await GameApiClient.SocialProviders();
                if (!this || !view) return;
                view.SetSocialAvailability(options.Naver,options.Google);
            }
            catch (Exception) { Debug.LogWarning("간편 로그인 목록을 불러오지 못했습니다."); }
        }

        string provider;
        void SocialLogin(string method)
        {
            provider=method;
            Authenticate(false,social:true);
        }

        void SetLoginButtonsInteractable(bool interactable)
        {
            foreach(var button in new[]{btnGuest,btnLogin,btnEntry})if(button)button.interactable=interactable;
            inpId.interactable = inpPw.interactable = interactable;
            var view=GetComponent<StarryLoginView>();
            if(view){view.SetSocialInteractable(interactable);view.SetBusy(!interactable);}
        }
        void SetLoginBusy(bool value){busy=value;SetLoginButtonsInteractable(!value);}
        void LoginProgress(string message){SetMessage(message);GetComponent<StarryLoginView>()?.SetBusyMessage(message);}
        async System.Threading.Tasks.Task RunLogin(Func<System.Threading.Tasks.Task<bool>> operation)
        {
            bool enteredLobby=false;
            try{SetLoginBusy(true);enteredLobby=await operation();}
            finally{if(!enteredLobby&&this)SetLoginBusy(false);}
        }

        public void BtnGuest_Click() => Authenticate(false, guest:true);
        async void Authenticate(bool register, bool guest=false, bool restore=false,bool social=false,bool resume=false)
        {
            if (register || !CanLogin()) return;
            ResetUI(imgId,imgPw);
            if (!resume && !social && !guest && !restore && (IsFieldDataEmpty(imgId,inpId.text,"아이디") || IsFieldDataEmpty(imgPw,inpPw.text,"비밀번호"))) return;
            string step = restore ? "자동 로그인" : guest ? "게스트 로그인" : "로그인";
            try
            {
                await RunLogin(async ()=>{
                    resumeSession=resume || social;
                    LoginProgress("서버 상태를 확인하고 있습니다.");
                    if (operations && !await operations.BeforeLogin())return false;
                    LoginProgress(step+" 중입니다.");
                    if (restore)
                    {
                        if (!await GameApiClient.RestoreLogin())
                        {
                            SetMessage("");
                            return false;
                        }
                    }
                    else if (!social && !resume)
                    {
                        if (guest) await GameApiClient.GuestLogin();
                        else await GameApiClient.Login(inpId.text,inpPw.text);
                        try
                        {
                            if (guest) GameApiClient.SetAutoLogin(GameApiClient.AutoLoginPreferred);
                            else GameApiClient.ChooseAutoLogin(GetComponent<StarryLoginView>().AutoLogin);
                        }
                        catch (Exception) { Debug.LogWarning("이 기기에 자동 로그인 정보를 저장할 수 없습니다."); }
                    }
                    if (!restore && !resume) StarryLoginView.Remember(social ? provider : guest ? "guest" : "password");
                    resumeSession=true;
                    step = "스테이지 기록 복구";
                    DevicePresence.StartReporting();
                    try { await StageSync.Sync(); }
                    catch (GameApiException e) when (e.Status == 0 || e.Status == 404 || e.Status == 429 || e.Status >= 500)
                    {
                        Debug.LogWarning("스테이지 동기화 지연. 기기 기록을 유지하며 설정에서 다시 동기화할 수 있습니다.");
                    }
                    step = "차트 불러오기";
                    LoginProgress("게임 정보를 불러오고 있습니다.");
                    await BackendChart.LoadAllAsync(message => { if (this) LoginProgress(message); });
                    step = "출석 정보 불러오기";
                    await BackendAttendance.Instance.LoadAsync();
                    step = "프로필 불러오기";
                    await BackendGame.Instance.LoadAsync();
                    if (!this) return false;
                    if (operations && !await operations.BeforeLogin())return false;
                    resumeSession=false;
                    inpPw.text = "";
                    _ = BackendMatchHistory.Instance;
                    BackendDuty.Instance.ConsistPage(0);
                    step="플레이어 준비";LoginProgress("플레이어 정보를 준비하고 있습니다.");
                    // Resolve after authentication, not during scene Awake while
                    // the previous scene's objects may still await destruction.
                    net=NetworkDuty.ForLogin();
                    await net.NetworkSetupAsync();
                    return true;
                });
            }
            catch (GameApiException e) when(e.Status==503 && e.Message=="Maintenance")
            {
                if(this && operations)operations.HoldLogin();
            }
            catch (Exception e)
            {
                if (this) SetMessage(FailureMessage(e, step));
                GameApiClient.Clear();
            }
        }

        static string FailureMessage(Exception error, string step)
        {
            if(error.Message=="ProfileSetupTimeout")return "플레이어 정보 준비 시간이 초과됐습니다. 다시 로그인해 주세요.";
            if (error is GameApiException api)
            {
                if (api.Message == "MatchProtocolMismatch") return api.UserMessage;
                if (api.Message == "GuestLinked") return "이미 연동된 계정입니다. 연동한 아이디와 비밀번호로 로그인해 주세요.";
                if (api.Message == "GuestUnavailable") return "기존 게스트 계정에 접속할 수 없습니다. 관리자에게 문의해 주세요.";
                if (api.Message == "InvalidToken") return "자동 로그인이 만료됐습니다. 다시 로그인해 주세요.";
                if (step == "차트 불러오기" && api.TransientReadFailure)
                    return "게임 정보를 받지 못했습니다. 인터넷 연결을 확인한 후 다시 로그인해 주세요.";
                if (api.Status == 0)
                    return "게임 서버에 연결할 수 없습니다. 서버가 실행 중인지 확인한 후 다시 시도해 주세요.";
                if (api.Message == "InvalidLogin")
                    return "아이디 또는 비밀번호가 맞지 않거나 계정이 잠겨 있습니다. 반복 실패했다면 5분 후 다시 시도해 주세요.";
                if (api.Message == "LoginIdTaken")
                    return "이미 가입된 아이디입니다. 로그인 버튼을 눌러 주세요.";
                if (api.Message == "InvalidCredentialsFormat")
                    return "아이디는 영문·숫자·밑줄 3~32자, 비밀번호는 8~128자로 입력해 주세요.";
                if (api.Status == 429)
                    return "요청이 많습니다. 잠시 후 다시 시도해 주세요.";
            }
            return step + " 실패: " + error.Message;
        }
    }
}
