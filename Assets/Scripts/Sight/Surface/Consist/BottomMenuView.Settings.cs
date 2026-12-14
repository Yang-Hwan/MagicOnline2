using Assets.Scripts.Often;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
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
                Text("RestoreHelp",card,socialOnly ? "다른 기기의 로그인 화면에서 아래에 연동된 서비스를 선택하세요." : "로그인 화면에서 아이디와 비밀번호를 입력하고\n‘로그인 · 계정 복구’를 눌러 주세요.",35,267,750,104,27,Color.white);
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
            var panel=Node("SettingsPanel",modal,306,loggedIn?110:173,1060,loggedIn?721:596);
            // Preserve the approved brushwork, icon shapes and border in one unstretched-ratio plate.
            Art("SettingsArtwork",panel,Resources.Load<Texture2D>("Menu/Settings/Panel"),0,0,1060,596);
            ModalBackdrop.Attach(shade,panel,CloseModal);
            shade.color=new Color(0,0,0,.72f);
            Text("Title",panel,"설정",180,39,200,72,48,Color.black,TextAlignmentOptions.MidlineLeft);
            if (loggedIn)
            {
                var actions=Node("AccountActions",panel,48,600,964,121);
                PlayerPanel("Frame",actions,0,0,964,121);
                PlayerButton("Account",actions,"계정 관리",27,23,292,75,GuestAccount);
                PlayerButton("SwitchAccount",actions,"계정 전환",336,23,292,75,()=>ConfirmAccountExit(true,guest,displayName),false);
                PlayerButton("Logout",actions,"로그아웃",645,23,292,75,()=>ConfirmAccountExit(false,guest,displayName),false);
                Box("LoginSetting", panel, 376, 50, 610, 55, new Color(.03f,.05f,.11f,.94f));
                Text("CurrentAccount",panel,(guest ? "게스트 · " : "")+displayName,
                    393,50,332,55,24,Color.white,TextAlignmentOptions.MidlineLeft,true);
                Box("LoginDivider",panel,742,61,1,33,new Color(1,1,1,.35f));
                string Label() => GameApiClient.AutoLoginEnabled ? "자동 로그인 켜짐" : "자동 로그인 꺼짐";
                var label = Text("LoginState", panel, Label(), 744, 50, 242, 55, 24, Yellow);
                Hit("ToggleAutoLogin",panel,744,50,242,55,() => {
                    try { GameApiClient.ChooseAutoLogin(!GameApiClient.AutoLoginEnabled); label.text = Label(); }
                    catch (System.Exception) { label.text = "로그인 설정 저장 실패"; }
                });
            }
            AudioVolumeRow(panel,"배경음악","Music",155,GameAudio.MusicVolume);
            AudioVolumeRow(panel,"경기 효과음","Game",253,GameAudio.GameVolume);
            AudioVolumeRow(panel,"UI · 연출음","Ui",355,GameAudio.UiVolume);
            Text("SoundLabel",panel,"전체 소리",180,463,174,55,29,Color.white,TextAlignmentOptions.MidlineLeft);
            var switchRect=Node("SoundToggle",panel,365,472,98,42);
            var track=SettingsArt("Track",switchRect,0,0,98,42,SettingsGraphic.Shape.Capsule,Yellow);
            var knob=SettingsArt("Knob",switchRect,59,4,34,34,SettingsGraphic.Shape.Thumb,Color.white);
            var state=Text("SoundState",panel,"",481,463,90,55,28,Yellow,TextAlignmentOptions.MidlineLeft);
            var toggle=switchRect.gameObject.AddComponent<Button>();track.raycastTarget=true;toggle.targetGraphic=track;
            void RefreshSound() {
                bool on=!GameAudio.Muted;track.color=on?Yellow:new Color(.28f,.28f,.28f);
                knob.rectTransform.anchoredPosition=new Vector2(on?59:5,-4);
                state.text=on?"켜짐":"꺼짐";state.color=on?Yellow:new Color(.65f,.65f,.65f);
            }
            toggle.onClick.AddListener(()=>{GameAudio.SetMuted(!GameAudio.Muted);RefreshSound();});RefreshSound();
            Box("FooterDivider",panel,580,472,1,40,new Color(1,1,1,.4f));
            MusicChoiceControl.Build(Node("MusicChoice",panel,605,465,398,54),state.font);
        }
        SettingsGraphic SettingsArt(string name,Transform parent,float x,float y,float w,float h,SettingsGraphic.Shape shape,Color tint)
        {
            var graphic=Node(name,parent,x,y,w,h).gameObject.AddComponent<SettingsGraphic>();
            graphic.Kind=shape;graphic.color=tint;graphic.raycastTarget=false;return graphic;
        }
        void AudioVolumeRow(RectTransform parent,string title,string channel,float y,float value)
        {
            Text(channel+"Label",parent,title,180,y,220,64,32,Color.white,TextAlignmentOptions.MidlineLeft);
            var number=Text(channel+"Percent",parent,"",924,y,100,64,34,Yellow);
            var root=Node(channel+"Volume",parent,407,y,466,64);
            var hit=root.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            SettingsArt("Track",root,0,20,466,24,SettingsGraphic.Shape.Capsule,new Color(.27f,.27f,.27f));
            // Both handle and fill use the same zero-offset travel interval.
            var fillArea=Node("FillArea",root,0,20,466,24);
            var fill=SettingsArt("Fill",fillArea,0,0,0,24,SettingsGraphic.Shape.Capsule,Yellow);
            fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;
            fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
            var handleArea=Node("HandleArea",root,0,32,466,0);
            var handle=SettingsArt("Handle",handleArea,0,0,48,48,SettingsGraphic.Shape.Thumb,Color.white);
            handle.rectTransform.pivot=Vector2.one*.5f;
            handle.rectTransform.anchoredPosition=Vector2.zero;handle.raycastTarget=true;
            var slider=root.gameObject.AddComponent<Slider>();slider.direction=Slider.Direction.LeftToRight;
            slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.SetValueWithoutNotify(value);number.text=Mathf.RoundToInt(value*100)+"%";
            slider.onValueChanged.AddListener(level=>{GameAudio.SetVolume(channel,level);number.text=Mathf.RoundToInt(level*100)+"%";});
            Box(channel+"Divider",parent,42,y+87,976,1.5f,new Color(1,1,1,.65f));
        }
    }
}
