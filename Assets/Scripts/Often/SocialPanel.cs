using System;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    internal static class SocialPanel
    {
        static RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }
        static TextMeshProUGUI Label(RectTransform root,TMP_FontAsset font,string value,float y,float h,float size)
        {
            var text=Node(root,"Label",8,y,root.sizeDelta.x-16,h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font=font;
            text.text=value;
            text.fontSize=size;
            text.color=Color.white;
            text.alignment=TextAlignmentOptions.Center;
            text.raycastTarget=false;
            return text;
        }
        static Button ActionButton(RectTransform root,TMP_FontAsset font,string label,float x,float y,float w,Color color)
        {
            var r=Node(root,label,x,y,w,68);
            var image=r.gameObject.AddComponent<Image>();
            image.color=color;
            var button=r.gameObject.AddComponent<Button>();
            button.targetGraphic=image;
            Label(r,font,label,0,68,26);
            return button;
        }
        internal static void Buttons(RectTransform root,TMP_FontAsset font,GameApiClient.SocialOptions options,
            string[] linked,float x,float y,bool login,Func<bool> idle,Action done)
        {
            void Add(string provider,string name,Color color)
            {
                bool connected=linked!=null && Array.IndexOf(linked,provider)>=0;
                var button=ActionButton(root,font,name+(login?" 로그인":connected?" 연동됨":" 연동"),x,y,320,color);
                button.interactable=!connected;
                button.onClick.AddListener(()=>{
                    if (idle() && !root.Find("SocialVerification")) Open(root,font,provider,name,login,done);
                });
                if (login) y+=82; else x+=340;
            }
            if (options.Google) Add("google","구글",new Color(.12f,.31f,.72f));
            if (options.Naver) Add("naver","네이버",new Color(.02f,.46f,.21f));
        }
        internal static void BindLogin(Button button, RectTransform root, TMP_FontAsset font,
            string provider, string name, Func<bool> idle, Action done)
            => Bind(button,root,font,provider,name,true,idle,done);
        internal static void BindAccount(Button button, RectTransform root, TMP_FontAsset font,
            string provider, string name, Func<bool> idle, Action done)
            => Bind(button,root,font,provider,name,false,idle,done);
        static void Bind(Button button, RectTransform root, TMP_FontAsset font,
            string provider, string name, bool login, Func<bool> idle, Action done)
        {
            button.onClick.AddListener(() => {
                if (button.interactable && idle() && !root.Find("SocialVerification"))
                    Open(root,font,provider,name,login,done);
            });
        }
        static void Open(RectTransform root,TMP_FontAsset font,string provider,string name,bool login,Action done)
        {
            var panel=Node(root,"SocialVerification",(root.rect.width-770)/2,(root.rect.height-500)/2,770,500);
            panel.gameObject.AddComponent<Image>().color=new Color(.03f,.08f,.16f);
            bool waiting=false,finishing=false,closed=false;
            SocialAuthSession session=null;
            var lifetime=panel.gameObject.AddComponent<SocialVerificationLifetime>();
            lifetime.Closed=()=>{closed=true;session?.Dispose();};
            void Cancel(){if(!finishing&&panel){closed=true;session?.Dispose();UnityEngine.Object.Destroy(panel.gameObject);}}
            ModalBackdrop.Create(panel,Cancel);
            Label(panel,font,name+(login?" 로그인":" 계정 연동"),35,54,36).color=new Color(1,.86f,.26f);
            string guidance=login ? "처음 로그인하면 새 선수가 생성됩니다.\n기존 게스트 기록은 게스트로 접속해 설정에서 연동하세요." :
                "현재 선수의 기록을 그대로 유지합니다.\n본인이 소유한 "+name+" 계정으로 인증해 주세요.";
            var info=Label(panel,font,guidance,100,98,24);
            var status=Label(panel,font,"",225,104,25);status.color=new Color(1,.83f,.35f);
            var cancel=ActionButton(panel,font,"취소",74,393,220,new Color(.19f,.26f,.36f));cancel.onClick.AddListener(Cancel);
            var retry=ActionButton(panel,font,"인증 준비 중",316,393,380,new Color(.1f,.34f,.78f));
            var retryLabel=retry.GetComponentInChildren<TMP_Text>();
            retry.onClick.AddListener(()=>{if(!waiting&&!finishing)_=Authenticate();});
            _=Authenticate();

            async System.Threading.Tasks.Task Authenticate()
            {
                if(waiting||finishing||closed||!panel)return;
                waiting=true;retry.interactable=false;cancel.interactable=true;
                status.text="브라우저 인증을 준비하고 있습니다.";
                retryLabel.text="인증 확인 중";
                try
                {
                    session?.Dispose();session=new SocialAuthSession();
                    var flow=await GameApiClient.BeginSocial(provider,!login,session);
                    if(closed||!panel)return;
                    var url=new Uri(flow.Url);
                    if(url.Scheme!="https" && !(url.IsLoopback && url.Scheme=="http"))throw new InvalidOperationException();
                    info.text=guidance;
                    status.text="브라우저에서 계정을 선택해 주세요.\n인증을 마치면 게임에서 자동으로 완료됩니다.";
                    Application.OpenURL(flow.Url);
                    string code=await session.Completion;
                    if(closed||!panel)return;
                    finishing=true;cancel.interactable=false;
                    status.text=login?"로그인을 완료하고 있습니다.":"기록을 보관하고 계정을 연동하고 있습니다.";
                    await GameApiClient.FinishSocial(flow,code,session.Verifier,!login);
                    if(closed||!panel)return;
                    status.text=login?"로그인 인증이 완료되었습니다.":"계정 연동이 완료되었습니다.";
                    await System.Threading.Tasks.Task.Delay(350);
                    if(closed||!panel)return;
                    UnityEngine.Object.Destroy(panel.gameObject);done();
                }
                catch(Exception e)
                {
                    if(closed||!panel)return;
                    retryLabel.text="다시 인증하기";
                    status.text=e is OperationCanceledException?"인증 시간이 만료되었습니다. 다시 시작해 주세요.":
                        e.Message=="SocialCancelled"?"인증을 취소했습니다. 다시 시작할 수 있습니다.":
                        e.Message=="SocialAlreadyTaken"?"이미 다른 선수에게 연동된 계정입니다. 기존 기록은 유지됩니다.":
                        e.Message=="SocialExpired"?"인증 요청이 만료되었습니다. 다시 시작해 주세요.":
                        e.Message=="AccountChanged"?"접속 계정이 바뀌었습니다. 화면을 닫고 다시 시도해 주세요.":
                        e.Message=="SocialUpdateRequired"?"서버의 소셜 로그인 업데이트가 필요합니다.":
                        e.Message=="SocialPlatformUnsupported"?"이 기기에서는 간편 로그인을 지원하지 않습니다.":
                        "인증을 확인하지 못했습니다. 네트워크를 확인한 후 다시 시도해 주세요.";
                }
                finally
                {
                    session?.Dispose();session=null;waiting=finishing=false;
                    if(!closed&&retry){retry.interactable=true;cancel.interactable=true;}
                }
            }
        }
    }
}
