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
        static void Open(RectTransform root,TMP_FontAsset font,string provider,string name,bool login,Action done)
        {
            var panel=Node(root,"SocialVerification",(root.rect.width-770)/2,(root.rect.height-500)/2,770,500);
            panel.gameObject.AddComponent<Image>().color=new Color(.03f,.08f,.16f);
            bool busy=false;
            void Cancel(){ if (!busy && panel) UnityEngine.Object.Destroy(panel.gameObject); }
            ModalBackdrop.Create(panel,Cancel);
            Label(panel,font,name+(login?" 로그인":" 계정 연동"),35,54,36).color=new Color(1,.86f,.26f);
            string guidance=login ? "처음 로그인하면 새 선수가 생성됩니다.\n게스트 기록은 먼저 게스트로 접속해 설정에서 연동하세요." :
                "현재 선수의 기록을 그대로 유지합니다.\n본인이 소유한 "+name+" 계정으로 인증해 주세요.";
            var info=Label(panel,font,guidance,100,98,24);
            var pin=Node(panel,"Code",105,220,560,72);
            var bg=pin.gameObject.AddComponent<Image>();
            bg.color=new Color(.12f,.22f,.34f);
            var field=pin.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic=bg;
            field.textViewport=pin;
            field.textComponent=Label(pin,font,"",0,72,36);
            field.fontAsset=font;
            field.contentType=TMP_InputField.ContentType.IntegerNumber;
            field.characterLimit=8;
            field.placeholder=Label(pin,font,"인증번호 8자리",0,72,25);
            pin.gameObject.SetActive(false);
            var status=Label(panel,font,"",300,64,22);
            status.color=new Color(1,.83f,.35f);
            var cancel=ActionButton(panel,font,"취소",74,393,220,new Color(.19f,.26f,.36f));
            cancel.onClick.AddListener(Cancel);
            var confirm=ActionButton(panel,font,"브라우저에서 인증",316,393,380,new Color(.1f,.34f,.78f));
            var label=confirm.GetComponentInChildren<TMP_Text>();
            string ticket=null;
            confirm.onClick.AddListener(async ()=>{
                if (busy) return;
                if (ticket!=null && field.text.Length!=8) { status.text="인증번호 8자리를 입력해 주세요."; return; }
                busy=true;
                confirm.interactable=cancel.interactable=false;
                status.text="처리 중입니다.";
                try
                {
                    if (ticket==null)
                    {
                        var flow=await GameApiClient.BeginSocial(provider,!login);
                        if (!panel) return;
                        var url=new Uri(flow.Url);
                        if (url.Scheme!="https" && !(url.IsLoopback && url.Scheme=="http")) throw new InvalidOperationException();
                        ticket=flow.Ticket;
                        info.text="브라우저에서 인증한 후 발급된 번호를 입력해 주세요.\n번호는 5분간 한 번만 사용할 수 있습니다.";
                        pin.gameObject.SetActive(true);
                        label.text=login?"로그인":"연동하기";
                        status.text="";
                        Application.OpenURL(flow.Url);
                    }
                    else
                    {
                        await GameApiClient.FinishSocial(ticket,field.text,!login);
                        if (!panel) return;
                        UnityEngine.Object.Destroy(panel.gameObject);
                        done();
                    }
                }
                catch (Exception e)
                {
                    if (!panel) return;
                    ticket=null;
                    field.text="";
                    pin.gameObject.SetActive(false);
                    info.text=guidance;
                    label.text="다시 인증";
                    status.text=e.Message=="SocialAlreadyTaken"?"이미 연동된 계정입니다. 기존 기록은 변경되지 않았습니다." :
                        e.Message=="SocialExpired"?"번호가 틀리거나 만료되었습니다. 다시 인증해 주세요." :
                        "인증을 확인하지 못했습니다. 잠시 후 다시 시도해 주세요.";
                }
                finally { busy=false; if (confirm) confirm.interactable=cancel.interactable=true; }
            });
        }
    }
}
