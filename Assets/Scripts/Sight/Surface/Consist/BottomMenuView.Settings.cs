using Assets.Scripts.Often;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        async void SuggestAccountLink()
        {
            var user=GameApiClient.UserId;
            if (string.IsNullOrEmpty(user) || GameApiClient.IsGuest ||
                string.IsNullOrEmpty(GameApiClient.LoginId) || GameApiClient.LoginId.Contains(":")) return;
            var key="MagicCushion.LinkNotice."+GameApiClient.BaseUrl+"."+user;
            if (PlayerPrefs.HasKey(key)) return;
            try
            {
                var links=await GameApiClient.Request<GameApiClient.SocialLinks>("/api/me/social");
                if (!this || user!=GameApiClient.UserId || links?.Providers==null || links.Providers.Length!=0) return;
                var options=await GameApiClient.SocialProviders();
                if (!this || !isActiveAndEnabled || user!=GameApiClient.UserId || CurrentPage!=0 ||
                    modal || playerPage || (!options.Google && !options.Naver) || PlayerPrefs.HasKey(key)) return;
                var service=options.Google && options.Naver ? "Google 또는 네이버" : options.Google ? "Google" : "네이버";
                modal=Node("LinkNotice",design,0,0,Width,Height);
                var shade=Box("Shade",modal,0,0,Width,Height,Color.black);
                var card=Node("Card",modal,(Width-820)/2,(Height-400)/2,820,400);
                PlayerPanel("Frame",card,0,0,820,400);
                ModalBackdrop.Attach(shade,card,()=>{ if(!card.Find("SocialVerification")) CloseModal(); });
                Text("Title",card,"계정 연동 안내",30,38,760,64,39,Yellow);
                Text("Info",card,service+" 계정을 연동하면\n다른 기기에서도 간편하게 로그인할 수 있어요.",25,112,770,110,30,Color.white);
                var actions=Node("Actions",card,0,269,820,78);
                PlayerButton("Later",actions,"나중에",72,0,280,78,CloseModal,false);
                PlayerButton("Link",actions,"계정 연동하기",373,0,375,78,()=>{
                    actions.gameObject.SetActive(false);
                    SocialPanel.Buttons(card,font,options,links.Providers,options.Google && options.Naver ? 80 : 250,
                        274,false,()=>user==GameApiClient.UserId,CloseModal);
                });
                PlayerPrefs.SetInt(key,1);
                PlayerPrefs.Save();
            }
            catch (System.Exception) { Debug.LogWarning("계정 연동 안내를 준비하지 못했습니다."); }
        }

        async void AccountProviders(RectTransform card,System.Func<bool> idle)
        {
            try
            {
                var options=await GameApiClient.SocialProviders();
                if (!card || (!options.Google && !options.Naver)) return;
                var linked=await GameApiClient.Request<GameApiClient.SocialLinks>("/api/me/social");
                if (!card) return;
                card.anchoredPosition+=Vector2.up*44;
                SocialPanel.Buttons(card,font,options,linked.Providers,80,604,false,idle,GuestAccount);
            }
            catch (System.Exception) { Debug.LogWarning("간편 로그인 연동 목록을 불러오지 못했습니다."); }
        }

        void GuestAccount()
        {
            CloseModal();
            modal=Node("Modal",design,0,0,Width,Height);
            var shade=Box("Shade",modal,0,0,Width,Height,Color.black);
            var card=Node("GuestAccount",modal,(Width-820)/2,(Height-590)/2,820,590);
            PlayerPanel("Frame",card,0,0,820,590);
            bool busy=false;
            AccountProviders(card,()=>!busy);
            ModalBackdrop.Attach(shade,card,()=>{ if (!busy) CloseModal(); });
            shade.color=new Color(0,0,0,.78f);
            var title=Text("Title",card,"게스트 계정 연동",30,32,760,58,39,Yellow);
            var info=Text("Info",card,"현재 전적, 재화, 보유 장비와 스테이지 기록이 그대로 유지됩니다.",25,96,770,50,23,Color.white);
            var form=Node("LinkForm",card,0,150,820,410);
            void ShowAccount(bool saved)
            {
                form.gameObject.SetActive(false);
                title.text="연동된 계정";
                info.text="다른 기기에서도 같은 아이디와 비밀번호로 진행 기록을 복구할 수 있습니다.";
                bool socialOnly=GameApiClient.LoginId.Contains(":");
                if (socialOnly) info.text="연동된 서비스로 로그인하면 기존 기록을 복구할 수 있습니다.";
                Text("AccountId",card,socialOnly ? UserInfo.DisplayName : GameApiClient.LoginId,35,190,750,68,37,Yellow,TextAlignmentOptions.Center,true);
                Text("RestoreHelp",card,socialOnly ? "다른 기기의 로그인 화면에서 아래에 연동된 서비스를 선택하세요." : "로그인 화면에서 ‘기존 계정 로그인’을 선택하고\n아이디와 비밀번호를 입력해 주세요.",35,267,750,104,27,Color.white);
                var notice=Text("SyncStatus",card,saved ? "" : "연동은 완료됐지만 기기 저장에 실패했습니다. 다음 실행 시 직접 로그인해 주세요.",20,390,780,50,21,Yellow);
                PlayerButton("Sync",card,"스테이지 동기화",82,466,312,74,async ()=>{
                    if (busy) return;
                    busy=true;
                    notice.text="스테이지 기록을 동기화하고 있습니다.";
                    try
                    {
                        await StageSync.Sync();
                        if (notice) notice.text="훈련과 일반 스테이지 기록을 동기화했습니다.";
                    }
                    catch (System.Exception) { if (notice) notice.text="동기화하지 못했습니다. 네트워크를 확인한 후 다시 시도해 주세요."; }
                    finally { busy=false; }
                },false);
                PlayerButton("Done",card,"확인",426,466,312,74,()=>{ if (!busy) CloseModal(); });
            }
            if (!GameApiClient.IsGuest) { ShowAccount(true); return; }
            var login=GInput("LoginId",form,62,12,696,68,"새 아이디  (영문, 숫자, 밑줄 3~32자)",32);
            var password=GInput("Password",form,62,94,696,68,"비밀번호  (8~128자)",128);
            var confirm=GInput("Confirm",form,62,176,696,68,"비밀번호 확인",128);
            password.contentType=confirm.contentType=TMP_InputField.ContentType.Password;
            var status=Text("Status",form,"다른 기기에서 복구할 때 이 아이디와 비밀번호가 필요합니다.",18,251,784,54,22,Yellow);
            var submit=PlayerButton("Link",form,"계정 연동하기",190,316,440,74,()=>{});
            submit.onClick.AddListener(async ()=>{
                if (busy) return;
                var id=login.text.Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(id,"^[A-Za-z0-9_]{3,32}$"))
                { status.text="아이디는 영문, 숫자, 밑줄로 3~32자를 입력해 주세요."; return; }
                if (password.text.Length<8 || string.IsNullOrWhiteSpace(password.text))
                { status.text="비밀번호를 8자 이상 입력해 주세요."; return; }
                if (password.text!=confirm.text) { status.text="비밀번호가 일치하지 않습니다."; return; }
                busy=true;
                submit.interactable=login.interactable=password.interactable=confirm.interactable=false;
                status.text="기록을 저장하고 계정을 연동하고 있습니다.";
                try
                {
                    bool saved=await GameApiClient.LinkGuest(id,password.text);
                    if (!card) return;
                    confirm.text=password.text="";
                    ShowAccount(saved);
                }
                catch (System.Exception e)
                {
                    if (status) status.text=e.Message=="LoginIdTaken" ? "이미 사용 중인 아이디입니다. 다른 아이디를 입력해 주세요." :
                        e.Message=="GuestLinkUnavailable" ? "게스트 인증을 확인해 주세요. 이미 연동했다면 해당 아이디로 로그인해 주세요." :
                        "연동 결과를 확인하지 못했습니다. 네트워크를 확인해 주세요.";
                }
                finally
                {
                    busy=false;
                    if (submit) submit.interactable=login.interactable=password.interactable=confirm.interactable=true;
                }
            });
        }

        internal bool LeavingAccount { get; private set; }

        void ConfirmAccountExit(bool switching,bool guest,string displayName)
        {
            if (LeavingAccount) return;
            CloseModal();
            string action=switching ? "계정 전환" : "로그아웃";
            modal=Node("Modal",design,0,0,Width,Height);
            var shade=Box("Shade",modal,0,0,Width,Height,Color.black);
            var card=Node("AccountExit",modal,(Width-850)/2,(Height-480)/2,850,480);
            PlayerPanel("Frame",card,0,0,850,480);
            void Back() { if (!LeavingAccount) Settings(); }
            ModalBackdrop.Attach(shade,card,Back);
            shade.color=new Color(0,0,0,.8f);
            Text("Title",card,guest?"게스트 기록을 보호하세요":action,36,34,778,65,38,Yellow);
            Text("Player",card,displayName,50,102,750,45,27,PlayerCyan,autoSize:true);
            Text("Message",card,guest
                ? "아직 계정을 연동하지 않았습니다.\n앱을 삭제하거나 기기를 바꾸면 기록을 잃을 수 있습니다.\n이 기기에서는 ‘게스트 이어하기’로 돌아올 수 있습니다."
                : switching ? "현재 접속을 종료하고 로그인 화면으로 이동합니다.\n자동 로그인 설정은 그대로 유지됩니다."
                : "현재 접속을 종료하고 자동 로그인을 끕니다.\n전적과 보유 장비, 스테이지 기록은 유지됩니다.",
                32,153,786,136,25,Color.white,autoSize:true);
            var status=Text("Status",card,guest && !switching ? "로그아웃하면 자동 로그인이 꺼집니다." : "",28,288,794,51,22,Yellow,autoSize:true);
            var cancel=PlayerButton("Cancel",card,"취소",52,355,guest?175:350,75,Back,false);
            Button link=null;
            if (guest) link=PlayerButton("ProtectGuest",card,"먼저 계정 연동",507,355,291,75,GuestAccount);
            Button proceed=null;
            proceed=PlayerButton("Continue",card,action,guest?244:432,355,guest?246:366,75,Exit,!guest);

            async void Exit()
            {
                if (LeavingAccount) return;
                if (IsGuildWarSearching || Photon.Pun.PhotonNetwork.InRoom)
                {
                    status.text="진행 중인 대전이나 매칭을 먼저 종료해 주세요.";
                    return;
                }
                LeavingAccount=true;
                if (link) link.interactable=false;
                cancel.interactable=proceed.interactable=false;
                status.text="접속을 종료하고 있습니다.";
                try { await GameApiClient.LeaveAccount(switching); }
                catch (System.Exception e)
                {
                    LeavingAccount=false;
                    if (!card) return;
                    status.text=e.Message=="GuestKeyUnavailable"
                        ? "게스트 기록을 확인할 수 없습니다. 먼저 계정을 연동해 주세요."
                        : "자동 로그인 정보를 지우지 못했습니다. 다시 시도해 주세요.";
                    cancel.interactable=proceed.interactable=true;
                    if (link) link.interactable=true;
                    return;
                }
                Assets.Scripts.Sight.Surface.Come.NetworkDuty.ReturnToLogin();
            }
        }

        void Settings() => DrawSettings(!string.IsNullOrEmpty(GameApiClient.UserId),GameApiClient.IsGuest,UserInfo.DisplayName);

        void DrawSettings(bool loggedIn,bool guest,string displayName)
        {
            GameAudio.Play(SoundCue.Open,.4f);CloseModal();
            modal=Node("Modal",design,0,0,Width,Height);
            var shade=Box("Shade",modal,0,0,Width,Height,Color.black);
            var panel=Node("SettingsPanel",modal,0,0,Width,Height);
            Art("SettingsArtwork",panel,Resources.Load<Texture2D>("Menu/Settings/AccountPanel"),0,0,Width,Height);
            var card=Node("SettingsCard",panel,146,55,1380,837);
            bool busy=false;
            void Done(){if(!busy && !LeavingAccount)CloseModal();}
            ModalBackdrop.Attach(shade,card,Done);shade.color=new Color(0,0,0,.72f);
            Text("Title",panel,"설정",770,75,140,70,53,Color.white);
            if(operations)operations.AddSettingsButton(panel,()=>!busy&&!LeavingAccount);
            Text("Subtitle",panel,"계정과 게임 환경을 관리하세요",605,145,378,38,23,new Color(.8f,.83f,.94f),autoSize:true);
            Text("AccountHeading",panel,"계정 관리",250,205,180,52,34,Color.white);
            Text("AudioHeading",panel,"소리 설정",915,205,180,52,34,Color.white);
            string loginId=GameApiClient.LoginId??"";
            bool social=loginId.Contains(":");
            Text("CurrentAccount",panel,loggedIn?displayName:"로그인 전",370,291,200,42,28,Color.white,TextAlignmentOptions.MidlineLeft,true);
            Text("AccountType",panel,!loggedIn?"미접속":guest?"게스트":social?"간편 로그인":"아이디 계정",582,296,120,31,20,Color.black,autoSize:true);
            Text("AccountId",panel,!loggedIn?"로그인하면 계정을 관리할 수 있습니다.":guest?"기기 저장 · 계정 연동하기 ›":social?"연동된 서비스로 기록을 복구할 수 있습니다.":"아이디 : "+loginId,
                373,339,400,41,23,new Color(.78f,.82f,.94f),TextAlignmentOptions.MidlineLeft,true);
            var account=Hit("Account",panel,196,268,608,128,()=>{if(!busy)GuestAccount();});account.interactable=loggedIn;
            var notice=Text("SettingsStatus",panel,"",196,898,950,35,20,Yellow,autoSize:true);
            var revision=Text("GitRevision",panel,"",1160,898,328,35,22,Color.white,TextAlignmentOptions.MidlineRight,true);
            revision.raycastTarget=false;
            GitRevision.Show(this,revision);
            Text("AutoLoginLabel",panel,"자동 로그인",223,416,300,48,29,Color.white,TextAlignmentOptions.MidlineLeft);
            SettingsSwitch(panel,"ToggleAutoLogin",655,421,()=>GameApiClient.AutoLoginEnabled,()=>{
                if(!loggedIn||busy)return;
                try{GameApiClient.ChooseAutoLogin(!GameApiClient.AutoLoginEnabled);notice.text="";}
                catch(System.Exception){notice.text="자동 로그인 설정을 저장하지 못했습니다.";}
            }).interactable=loggedIn;
            Text("ProviderHeading",panel,"로그인 계정 연동",240,477,233,44,29,Color.white);
            Text("NaverName",panel,"네이버",304,531,240,49,26,Color.white,TextAlignmentOptions.MidlineLeft);
            Text("GoogleName",panel,"Google",304,600,240,49,26,Color.white,TextAlignmentOptions.MidlineLeft);
            var naverStatus=Text("NaverStatus",panel,loggedIn?"확인 중":"로그인 필요",630,531,162,49,23,Color.white,autoSize:true);
            var googleStatus=Text("GoogleStatus",panel,loggedIn?"확인 중":"로그인 필요",630,600,162,49,23,Color.white,autoSize:true);
            var naver=Hit("NaverLink",panel,196,526,608,60,()=>{});naver.interactable=false;
            var google=Hit("GoogleLink",panel,196,595,608,60,()=>{});google.interactable=false;
            Text("ProviderHelp",panel,"연동한 계정으로 다른 기기에서도 기록을 이어가세요",204,665,595,34,20,new Color(.78f,.82f,.94f),autoSize:true);
            var sync=Hit("Sync",panel,196,707,610,66,()=>{});
            Text("SyncLabel",panel,"스테이지 동기화",436,714,304,50,29,Color.white);
            var syncStatus=notice;
            sync.interactable=loggedIn;
            sync.onClick.AddListener(async ()=>{
                if(busy||LeavingAccount)return;
                busy=true;sync.interactable=false;syncStatus.text="스테이지 기록을 동기화하고 있습니다.";
                try{await StageSync.Sync();if(syncStatus)syncStatus.text="훈련과 일반 스테이지 기록을 동기화했습니다.";}
                catch(System.Exception){if(syncStatus)syncStatus.text="동기화하지 못했습니다. 네트워크를 확인해 주세요.";}
                finally{busy=false;if(sync)sync.interactable=loggedIn;}
            });
            var actions=Node("AccountActions",panel,196,793,610,60);
            Text("SwitchLabel",actions,"계정 전환",8,0,283,60,27,Color.white);
            Text("LogoutLabel",actions,"로그아웃",327,0,275,60,27,new Color(1,.52f,.55f));
            Hit("SwitchAccount",actions,0,0,299,60,()=>{if(!busy)ConfirmAccountExit(true,guest,displayName);}).interactable=loggedIn;
            Hit("Logout",actions,319,0,291,60,()=>{if(!busy)ConfirmAccountExit(false,guest,displayName);}).interactable=loggedIn;
            if(loggedIn && !string.IsNullOrEmpty(GameApiClient.UserId))
                SettingsProviders(panel,naver,google,naverStatus,googleStatus,()=>!busy&&!LeavingAccount);
            AudioVolumeRow(panel,"배경음악","Music",278,GameAudio.MusicVolume);
            AudioVolumeRow(panel,"경기 효과음","Game",364,GameAudio.GameVolume);
            AudioVolumeRow(panel,"UI · 연출음","Ui",450,GameAudio.UiVolume);
            Text("SoundLabel",panel,"전체 소리",889,548,300,49,29,Color.white,TextAlignmentOptions.MidlineLeft);
            SettingsSwitch(panel,"SoundToggle",1325,554,()=>!GameAudio.Muted,()=>GameAudio.SetMuted(!GameAudio.Muted));
            Text("MusicChoiceLabel",panel,"배경음악 선택",889,639,202,50,27,Color.white,TextAlignmentOptions.MidlineLeft);
            MusicChoiceControl.BuildDropdown(Node("MusicChoice",panel,1090,638,378,52),font);
            SettingsArt("HapticRowBorder",panel,862,709,628,44,SettingsGraphic.Shape.Capsule,new Color(.47f,.51f,.78f));
            SettingsArt("HapticRowFill",panel,864,711,624,40,SettingsGraphic.Shape.Capsule,new Color(.045f,.065f,.15f));
            Text("TurnVibrationLabel",panel,"멀티 내 턴 진동",889,709,360,44,25,Color.white,TextAlignmentOptions.MidlineLeft);
            SettingsSwitch(panel,"TurnVibration",1325,712,()=>TurnFeedback.VibrationEnabled,TurnFeedback.ToggleVibration);
            Hit("Done",panel,866,763,618,88,Done);
            Text("DoneLabel",panel,"확인",881,766,588,81,46,Color.black);
        }

        async void SettingsProviders(RectTransform panel,Button naver,Button google,TMP_Text naverStatus,TMP_Text googleStatus,System.Func<bool> idle)
        {
            string owner=GameApiClient.UserId;
            try{
                var options=await GameApiClient.SocialProviders();
                var linked=await GameApiClient.Request<GameApiClient.SocialLinks>("/api/me/social");
                if(!panel||GameApiClient.UserId!=owner)return;
                ConfigureSettingsProvider(panel,naver,naverStatus,"naver","네이버",options.Naver,
                    linked.Providers!=null&&System.Array.IndexOf(linked.Providers,"naver")>=0,idle);
                ConfigureSettingsProvider(panel,google,googleStatus,"google","구글",options.Google,
                    linked.Providers!=null&&System.Array.IndexOf(linked.Providers,"google")>=0,idle);
            }catch(System.Exception){
                if(!panel)return;
                naverStatus.text=googleStatus.text="확인 실패";
                naver.interactable=google.interactable=false;
            }
        }

        void ConfigureSettingsProvider(RectTransform panel,Button button,TMP_Text status,string provider,string name,bool available,bool connected,System.Func<bool> idle)
        {
            status.text=connected?"연동됨":available?"연동하기":"준비 중";
            status.color=connected?new Color(.1f,.88f,.45f):Color.white;
            button.interactable=available&&!connected;
            SocialPanel.BindAccount(button,panel,font,provider,name,idle,Settings);
        }

        Button SettingsSwitch(RectTransform parent,string name,float x,float y,System.Func<bool> isOn,UnityEngine.Events.UnityAction change)
        {
            var root=Node(name,parent,x,y,132,38);
            var track=SettingsArt("Track",root,0,0,76,38,SettingsGraphic.Shape.Capsule,Yellow);
            var knob=SettingsArt("Knob",root,42,4,30,30,SettingsGraphic.Shape.Thumb,Color.white);
            var label=Text("State",root,"",83,0,49,38,22,Color.white,autoSize:true);
            void Refresh(){bool on=isOn();track.color=on?Yellow:new Color(.25f,.28f,.42f);knob.rectTransform.anchoredPosition=new Vector2(on?42:4,-4);label.text=on?"켜짐":"꺼짐";}
            var hit=Hit("Hit",root,0,0,132,38,()=>{change();Refresh();});Refresh();return hit;
        }

        SettingsGraphic SettingsArt(string name,Transform parent,float x,float y,float w,float h,SettingsGraphic.Shape shape,Color tint)
        {
            var graphic=Node(name,parent,x,y,w,h).gameObject.AddComponent<SettingsGraphic>();
            graphic.Kind=shape;graphic.color=tint;graphic.raycastTarget=false;return graphic;
        }
        void AudioVolumeRow(RectTransform parent,string title,string channel,float y,float value)
        {
            Text(channel+"Label",parent,title,887,y+4,162,60,26,Color.white,TextAlignmentOptions.MidlineLeft,true);
            var number=Text(channel+"Percent",parent,"",1402,y+4,77,60,28,Color.white);
            var root=Node(channel+"Volume",parent,1048,y+16,346,38);
            var hit=root.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            SettingsArt("Track",root,0,11,346,16,SettingsGraphic.Shape.Capsule,new Color(.25f,.29f,.47f));
            var fillArea=Node("FillArea",root,0,11,346,16);
            var fill=SettingsArt("Fill",fillArea,0,0,0,16,SettingsGraphic.Shape.Capsule,Yellow);
            fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;
            fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
            var handleArea=Node("HandleArea",root,0,19,346,0);
            var handle=SettingsArt("Handle",handleArea,0,0,30,30,SettingsGraphic.Shape.Thumb,Color.white);
            handle.rectTransform.pivot=Vector2.one*.5f;handle.rectTransform.anchoredPosition=Vector2.zero;handle.raycastTarget=true;
            var slider=root.gameObject.AddComponent<Slider>();slider.direction=Slider.Direction.LeftToRight;
            slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.SetValueWithoutNotify(value);number.text=Mathf.RoundToInt(value*100)+"%";
            slider.onValueChanged.AddListener(level=>{GameAudio.SetVolume(channel,level);number.text=Mathf.RoundToInt(level*100)+"%";});
        }
    }
}
