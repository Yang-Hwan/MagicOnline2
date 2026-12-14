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
        protected override void Awake()
        {
            base.Awake(); net = FindObjectOfType<NetworkDuty>(); gesMember = transform.parent.GetComponent<GesMember>();
            imgId = transform.Find("InpId").GetComponent<Image>(); inpId = imgId.GetComponent<TMP_InputField>();
            imgPw = transform.Find("InpPw").GetComponent<Image>(); inpPw = imgPw.GetComponent<TMP_InputField>();
            inpPw.contentType = TMP_InputField.ContentType.Password;
            btnLogin = transform.Find("BtnLogin").GetComponent<Button>();
            btnLoginTemp = transform.Find("BtnLoginTemp").GetComponent<Button>(); btnLoginTemp2 = transform.Find("BtnLoginTemp2").GetComponent<Button>();
            btnGuest = transform.Find("BtnGuest").GetComponent<Button>(); btnEntry = transform.Find("BtnEntry").GetComponent<Button>(); btnHashKey = transform.Find("BtnHashKey").GetComponent<Button>();
            btnLogin.onClick.AddListener(() => Authenticate(false));
            // Existing entry button now registers the credentials entered above.
            btnEntry.onClick.AddListener(() => Authenticate(true));
            ConfigureTestLogin(btnLoginTemp, "로그인1", "user01");
            ConfigureTestLogin(btnLoginTemp2, "로그인2", "user02");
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
            ShowSocialButtons();
            try
            {
                if (GameApiClient.HasGuest)
                    btnGuest.GetComponentInChildren<TMP_Text>(true).text = "게스트 이어하기  ›";
            }
            catch (Exception)
            {
                SetMessage("기기에서 게스트 정보를 읽지 못했습니다. 앱을 다시 열어 주세요.");
                return;
            }
            var notice=GameApiClient.TakeLoginNotice();
            if (!string.IsNullOrEmpty(notice)) { SetMessage(notice); return; }
            Authenticate(false, restore:true);
        }

        async void ShowSocialButtons()
        {
            try
            {
                var options=await GameApiClient.SocialProviders();
                if (!this || !GetComponent<StarryLoginView>()) return;
                Assets.Scripts.Often.SocialPanel.Buttons((RectTransform)transform,inpId.textComponent.font,
                    options,null,200,530,true,()=>!busy,()=>Authenticate(false,social:true));
            }
            catch (Exception) { Debug.LogWarning("간편 로그인 목록을 불러오지 못했습니다."); }
        }

        void ConfigureTestLogin(Button button, string label, string loginId)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            button.GetComponentInChildren<TMP_Text>(true).text = label;
            button.gameObject.SetActive(true);
            button.onClick.AddListener(() =>
            {
                if (busy) return;
                inpId.text = loginId;
                inpPw.text = "11111111";
                Authenticate(false, test:true);
            });
#else
            button.gameObject.SetActive(false);
#endif
        }

        void SetLoginButtonsInteractable(bool interactable)
        {
            btnGuest.interactable = btnLogin.interactable = btnEntry.interactable = interactable;
            inpId.interactable = inpPw.interactable = interactable;
            btnLoginTemp.interactable = btnLoginTemp2.interactable = interactable;
        }

        public void BtnGuest_Click() => Authenticate(false, guest:true);
        async void Authenticate(bool register, bool guest=false, bool restore=false, bool test=false,bool social=false)
        {
            if (busy) return;
            ResetUI(imgId,imgPw);
            if (!social && !guest && !restore && (IsFieldDataEmpty(imgId,inpId.text,"아이디") || IsFieldDataEmpty(imgPw,inpPw.text,"비밀번호"))) return;
            busy = true; SetLoginButtonsInteractable(false);
            string step = restore ? "자동 로그인" : guest ? "게스트 로그인" : register ? "회원 가입" : "로그인";
            SetMessage(step + " 중입니다.");
            try
            {
                if (restore)
                {
                    if (!await GameApiClient.RestoreLogin())
                    {
                        SetMessage("게스트는 설정에서 계정을 연동해야 다른 기기에서 복구할 수 있습니다.");
                        return;
                    }
                }
                else if (!social)
                {
                    if (guest) await GameApiClient.GuestLogin();
                    else await GameApiClient.Login(inpId.text,inpPw.text,register);
                    if (!test)
                    {
                        try { GameApiClient.SetAutoLogin(GameApiClient.AutoLoginPreferred); }
                        catch (Exception) { Debug.LogWarning("이 기기에 자동 로그인 정보를 저장할 수 없습니다."); }
                    }
                }
                step = "스테이지 기록 복구";
                DevicePresence.StartReporting();
                try { await StageSync.Sync(); }
                catch (GameApiException e) when (e.Status == 0 || e.Status == 404 || e.Status == 429 || e.Status >= 500)
                {
                    Debug.LogWarning("스테이지 동기화 지연. 기기 기록을 유지하며 설정에서 다시 동기화할 수 있습니다.");
                }
                step = "차트 불러오기";
                await BackendChart.LoadAllAsync();
                step = "출석 정보 불러오기";
                await BackendAttendance.Instance.LoadAsync();
                step = "프로필 불러오기";
                await BackendGame.Instance.LoadAsync();
                if (!this) return;
                inpPw.text = "";
                _ = BackendMatchHistory.Instance;
                BackendDuty.Instance.ConsistPage(0); net.NetworkSetup();
            }
            catch (Exception e)
            {
                if (this) SetMessage(FailureMessage(e, step));
                GameApiClient.Clear();
            }
            finally { busy = false; if(this) SetLoginButtonsInteractable(true); }
        }

        static string FailureMessage(Exception error, string step)
        {
            if (error is GameApiException api)
            {
                if (api.Message == "MatchProtocolMismatch") return api.UserMessage;
                if (api.Message == "GuestLinked") return "이미 연동된 계정입니다. 연동한 아이디와 비밀번호로 로그인해 주세요.";
                if (api.Message == "GuestUnavailable") return "기존 게스트 계정에 접속할 수 없습니다. 관리자에게 문의해 주세요.";
                if (api.Message == "InvalidToken") return "자동 로그인이 만료됐습니다. 다시 로그인해 주세요.";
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
