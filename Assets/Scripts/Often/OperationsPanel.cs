using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Assets.Scripts.Exert.BackSys.ServiceStatus;

namespace Assets.Scripts.Often
{
    // Both StarryLoginView and BottomMenuView fit this design rectangle inside the safe viewport.
    public sealed partial class OperationsPanel : MonoBehaviour
    {
        const float W=1672,H=941;
        static readonly Color Ink=new Color32(5,14,40,255), Blue=new Color32(21,42,90,255),
            Edge=new Color32(91,124,202,255), Gold=new Color32(255,226,23,255),
            Ice=new Color32(121,216,255,255), Muted=new Color32(189,208,243,255);
        TMP_FontAsset font;
        RectTransform host,bar,cover,reader;
        TMP_Text setting,pushStatus,pushToggle;
        Func<bool> idle;
        Action retry;
        bool login,refreshing,waiting,offline,fetchFailed;
        int revision;
        string owner,stamp;
        float nextNews;
        Notice[] rows=Array.Empty<Notice>();
        readonly HashSet<string> shown=new HashSet<string>();
        int page;
        Action readerBack;
        public bool HasUnread => rows.Any(n=>!n.Read)||unreadAnswers>0;
        public bool Showing => cover || reader;
        public static OperationsPanel Install(RectTransform parent,TMP_FontAsset type,bool isLogin,Func<bool> canShow,Action resume=null)
        {
            var v=parent.gameObject.AddComponent<OperationsPanel>();
            v.host=parent;v.font=type;v.login=isLogin;v.idle=canShow;v.retry=resume;
            v.owner=isLogin?"":GameApiClient.UserId;
            if(isLogin)v.DrawBar();
            else v.bar=Rect("Operations",parent,0,0,W,H);
            return v;
        }
        void OnEnable(){if(host)Force();}
        void OnApplicationFocus(bool focused){if(focused && host){Force();MobilePush.Focus();}}
        void OnApplicationPause(bool paused){if(!paused && login && cover)Force();}
        void OnDisable(){revision++;refreshing=false;readerBack=null;Remove(ref reader);Remove(ref cover);stamp=null;waiting=false;}
        public void Force(){nextNews=0;Invalidate();stamp=null;}
        void Update()
        {
            if(!host || !Application.isPlaying)return;
            if(reader && Input.GetKeyDown(KeyCode.Escape)){(readerBack??CloseReader)();return;}
            if(!login&&owner!=GameApiClient.UserId){
                owner=GameApiClient.UserId;revision++;refreshing=false;rows=Array.Empty<Notice>();shown.Clear();
                ClearInbox();ClearSupport();
                readerBack=null;Remove(ref reader);Remove(ref cover);Remove(ref bar);Force();
            }
            if((!login && string.IsNullOrEmpty(owner)) || refreshing || (login&&!waiting&&!idle()))return;
            if(Due || (!login&&!cover&&Time.realtimeSinceStartup>=nextNews))RefreshView(false);
            if(!login){
                long tapped=MobilePush.Tick(!refreshing&&!Showing&&idle());
                if(pushStatus)pushStatus.text=MobilePush.Status;
                if(pushToggle)pushToggle.text=MobilePush.Enabled?"수신 끄기":"수신 동의";
                if(tapped>0){OpenLetter(new Letter{Id=tapped},0,false);return;}
            }
            if(!login&&!Showing&&idle()){
                var popup=rows.FirstOrDefault(n=>!n.Read&&(n.LoginPopup||n.Priority==2)&&!shown.Contains(Key(n)));
                if(popup!=null)OpenNotices(popup,true);
                else ShowImportant();
            }
        }
        public async Task<bool> BeforeLogin()
        {
            int op=revision;
            var state=await Refresh(true);
            if(!this || !isActiveAndEnabled || op!=revision)return false;
            if(state==null || Blocks("All")){
                waiting=true;offline=state==null;DrawCover();return false;
            }
            if(ShowPlayUpdate(state.AndroidPlayUpdate)){
                waiting=true;return false;
            }
            return true;
        }
        public void HoldLogin()
        {
            waiting=true;Invalidate();RefreshView(true);
        }
        async void RefreshView(bool manual)
        {
            if(refreshing)return;
            int op=revision;
            refreshing=true;
            try{
                var state=await Refresh(manual);
                if(!this || op!=revision)return;
                offline=state==null;
                if(offline||Blocks("All")){
                    nextNews=0;
                    if(login)waiting=true;
                    if(!cover || manual || stamp!=Signature()){
                        Remove(ref reader);DrawCover();
                    }
                    return;
                }
                if(login && ShowPlayUpdate(state.AndroidPlayUpdate))return;
                if(waiting&&login){
                    if(reader)return;
                    Remove(ref cover);waiting=false;retry?.Invoke();return;
                }
                if(cover && !reader)Remove(ref cover);
                if(login)return;
                if(!login&&Time.realtimeSinceStartup>=nextNews)await Task.WhenAll(LoadNotices(),FetchInbox(),RefreshSupport());
                if(!this||op!=revision)return;
                if(stamp!=Signature())DrawBar();
            }finally{if(this&&op==revision)refreshing=false;}
        }
        async Task LoadNotices()
        {
            int op=revision;
            nextNews=Time.realtimeSinceStartup+30;
            try{
                var list=await GameApiClient.Request<Notices>(login?"/api/announcements":"/api/me/announcements",authenticated:!login,timeoutSeconds:7);
                if(this&&op==revision){
                    rows=list?.Rows??Array.Empty<Notice>();fetchFailed=false;
                    RefreshSettings();
                }
            }catch(Exception){if(this&&op==revision){fetchFailed=true;nextNews=Time.realtimeSinceStartup+8;}}
        }
        string SettingsLabel => "공지사항"+(rows.Any(n=>!n.Read)?"   "+rows.Count(n=>!n.Read):"");
        public void AddSettingsButton(RectTransform panel,Func<bool> allowed)
        {
            if(Application.platform==RuntimePlatform.Android)
                ButtonAt(panel,"Push","알림",948,88,118,73,()=>{if(allowed())PushSettings();},false);
            setting=ButtonAt(panel,"Announcements",SettingsLabel,1079,88,192,73,()=>{if(allowed())OpenNotices();},false);
            supportButton=ButtonAt(panel,"Support","고객센터",1285,88,192,73,()=>{if(allowed())Compose();},false);
            newsDot=Dot(panel,1247,77);answerDot=Dot(panel,1450,77);RefreshSettings();
        }
        void PushSettings()
        {
            Frame("푸시 알림");
            Label(reader,"Heading","우편함과 문의 답변 알림",244,258,1184,85,44,Gold);
            Paragraph(reader,"운영팀 메시지와 문의 답변이 도착하면 이 기기에서 알려 드립니다. 잠금 화면에는 새 알림이 있다는 안내만 표시합니다.\n\n수신에 동의하면 기기 알림 토큰을 계정에 연결합니다. 언제든 여기에서 끌 수 있으며 로그아웃하면 연결을 해제합니다.",282,381,1108,222,31);
            pushStatus=Label(reader,"State",MobilePush.Status,216,615,1240,71,30,Ice);
            if(MobilePush.Available)
                pushToggle=ButtonAt(reader,"Consent",MobilePush.Enabled?"수신 끄기":"수신 동의",650,726,372,84,
                    ()=>{_ = MobilePush.Change(!MobilePush.Enabled);});
            else ButtonAt(reader,"Done","확인",650,726,372,84,CloseReader);
        }
        static string Key(Notice n)=>n.Id+"/"+n.Version;
        string Signature()
        {
            var w=Current?.Windows.FirstOrDefault();
            var first=rows.FirstOrDefault(n=>n.Priority==2);
            return offline+"|"+Current?.State+"|"+(w==null?"":w.Id+"/"+w.Revision+"/"+w.Active+"/"+Countdown(w))+
                "|"+Blocks("Shop")+Blocks("NewMatch")+HasUnread+first?.Title;
        }
        static int Countdown(Window w)
        {
            if(w.Active)return 0;
            var left=(Korea(w.StartsAt)-Korea(Current.ServerTime)).TotalMinutes;
            return left<=10?(int)Math.Ceiling(left):-1;
        }
        static Window For(string feature)=>Current?.Windows.FirstOrDefault(w=>
            (w.Scope=="All"||w.Scope==feature) &&
            (w.Active || feature=="NewMatch" && Korea(w.StopMatchesAt)<=Korea(Current.ServerTime)));
        void DrawBar()
        {
            int layer=bar?bar.GetSiblingIndex():host.childCount;
            Remove(ref bar);
            bar=Rect("Operations",host,0,0,W,H);
            bar.SetSiblingIndex(layer);
            stamp=Signature();
            if(login){
                // Keep the links below the account dialog's backdrop, even though it was built first.
                var credentials=host.Find("Credentials");
                if(credentials)bar.SetSiblingIndex(credentials.GetSiblingIndex());
                var footer=Rect("LoginFooter",bar,0,H-LoginFooterGraphic.Height,W,LoginFooterGraphic.Height).gameObject.AddComponent<LoginFooterGraphic>();
                footer.raycastTarget=false;
                LoginLink("Announcements","공지사항",500,276,LoginFooterGraphic.NewsX,()=>OpenNotices());
                LoginLink("Support","계정·로그인 문의",782,390,LoginFooterGraphic.SupportX,LoginHelp);
                return;
            }
            if(HasUnread)Dot(bar,1613,14);
            foreach(int index in new[]{2,4}){
                string feature=index==2?"NewMatch":"Shop";
                if(Blocks(feature))ButtonAt(bar,"Maintenance"+index,index==2?"신규 대전 중지":"상점 점검 중",index*W/5+9,849,W/5-18,78,
                    ()=>ShowWindow(For(feature)),false);
            }
            var banner=Rect("HomeBanner",bar,45,154,616,127);
            var w=Current.Windows.FirstOrDefault();
            var urgent=rows.FirstOrDefault(n=>n.Priority==2);
            if(w==null&&urgent==null){Remove(ref banner);return;}
            Panel(banner,"Outline",0,0,616,127,Gold);
            Panel(banner,"Strip",102,4,510,119,Ink);
            Label(banner,"Mark","!",0,3,104,120,73,Ink);
            string title=w==null?"긴급 공지":(w.Emergency?"긴급 ":"")+w.Label+(w.Active?" 점검 중":Countdown(w)>0?" 점검 "+Countdown(w)+"분 전":" 점검 예고");
            Label(banner,"Heading",title,130,9,419,54,36,Gold,true);
            Label(banner,"Time",w==null?urgent.Title:w.Active?TimeText(w.EndsAt)+" 종료 예정":Range(w.StartsAt,w.EndsAt),130,65,440,50,31,Color.white,true);
            Label(banner,"More",">",558,24,53,75,37,Gold);
            Tap(banner,0,0,616,127,()=>{if(w!=null)ShowWindow(w);else OpenNotices(urgent);});
            banner.gameObject.SetActive(idle());
        }
        void LoginLink(string name,string title,float x,float width,float iconX,Action open)
        {
            // The whole icon/text area is tappable, including the breathing room around the label.
            var hit=Panel(bar,name,x,H-LoginFooterGraphic.Height/2-52,width,104,Color.clear);
            hit.raycastTarget=true;
            float labelX=iconX+58-x;
            var label=Label(hit.transform,"Label",title,labelX,0,width-labelX-10,104,32,Color.white,true);
            label.textWrappingMode=TextWrappingModes.NoWrap;
            var button=hit.gameObject.AddComponent<Button>();
            button.targetGraphic=label;
            var colors=button.colors;
            colors.highlightedColor=colors.selectedColor=new Color32(255,235,143,255);
            colors.pressedColor=new Color32(255,212,44,255);
            colors.disabledColor=new Color(.72f,.76f,.85f,.72f);
            button.colors=colors;
            button.onClick.AddListener(()=>{if(idle()&&!Showing)open();});
        }
        void LateUpdate()
        {
            if(!host)return;
            if(!login&&bar){
                var banner=bar.Find("HomeBanner");
                if(banner)banner.gameObject.SetActive(idle());
            }
            if(cover)cover.SetAsLastSibling();
            if(reader)reader.SetAsLastSibling();
        }
        public bool Intercept(int index)
        {
            string feature=index==2?"NewMatch":index==4?"Shop":null;
            if(feature==null||!Blocks(feature))return false;
            ShowWindow(For(feature));return true;
        }
        void DrawCover()
        {
            Remove(ref cover);stamp=Signature();
            cover=Layer("ServiceAvailability");
            var bg=Rect("Night",cover,0,0,W,H).gameObject.AddComponent<RawImage>();
            bg.texture=Resources.Load<Texture2D>("Login/SocialLoginBackplate");
            var w=Current?.Windows.FirstOrDefault(x=>x.Scope=="All"&&x.Active);
            Panel(cover,"Frame",258,283,1157,499,Edge);
            Panel(cover,"Inner",265,290,1143,485,Ink);
            Label(cover,"Title",offline?"서버 연결을 확인할 수 없습니다":w?.Emergency==true?"긴급 점검 중입니다":"서버 점검 중입니다",310,315,1052,76,50,Gold);
            Label(cover,"Schedule",offline?"인터넷 연결을 확인한 후 다시 시도해 주세요.":Range(w.StartsAt,w.EndsAt)+"  (한국 시간)",308,402,1056,68,38,Ice);
            Paragraph(cover,offline?"":w.Message,348,486,977,143,31);
            ButtonAt(cover,"Notices","공지사항",510,654,295,85,()=>OpenNotices(),false);
            ButtonAt(cover,"Retry","다시 확인",840,654,325,85,()=>RefreshView(true));
        }
        void ShowWindow(Window w,Action previous=null)
        {
            if(w==null)return;
            Remove(ref reader);readerBack=previous??CloseReader;reader=Layer("Schedule");
            Panel(reader,"Frame",287,206,1098,527,Edge);
            Panel(reader,"Inner",292,211,1088,517,Ink);
            Label(reader,"Title",w.Label+" 점검 안내",320,238,1032,74,48,Gold);
            Label(reader,"Time",Range(w.StartsAt,w.EndsAt)+"  (한국 시간)",322,324,1028,58,37,Ice);
            Paragraph(reader,w.Message,355,405,962,122,32);
            Label(reader,"Limit",w.Scope=="Shop"?"점검 중에는 상점 구매만 제한됩니다.":TimeText(w.StopMatchesAt)+"부터 신규 대전 중지 · 진행 중인 경기는 유지됩니다.",314,531,1044,58,28,Muted);
            ButtonAt(reader,"Back","확인",670,615,332,80,readerBack);
        }
        void ScheduleList(int index)
        {
            var windows=Current?.Windows??Array.Empty<Window>();
            Frame("점검 일정",()=>OpenNotices());
            if(windows.Length==0){CenterText("예정된 점검이 없습니다.");return;}
            index=Math.Min(index,(windows.Length-1)/4);
            for(int i=index*4;i<Math.Min(index*4+4,windows.Length);i++){
                var w=windows[i];float y=223+(i%4)*136;
                Panel(reader,"Schedule",206,y,1260,124,Blue);
                Label(reader,"Scope",(w.Emergency?"긴급 · ":"")+w.Label+(w.Active?" 점검 중":" 점검 예정"),239,y+7,545,59,34,Gold,true);
                Label(reader,"Time",Range(w.StartsAt,w.EndsAt)+" (한국 시간)",807,y+7,585,59,29,Ice);
                Label(reader,"Summary",w.Message,239,y+66,1127,47,28,Color.white,true);
                Label(reader,"More",">",1381,y+36,61,56,39,Gold);
                Tap(reader,206,y,1260,124,()=>ShowWindow(w,()=>ScheduleList(index)));
            }
            Pager(index,(windows.Length+3)/4,i=>ScheduleList(i));
        }
        public async void OpenNotices(Notice target=null,bool popup=false)
        {
            Remove(ref reader);readerBack=CloseReader;
            var panel=reader=Layer("Announcements");
            Label(panel,"Loading","공지사항을 불러오고 있습니다.",314,400,1044,100,37,Color.white);
            if(target==null)await LoadNotices();
            if(!this||!reader||panel!=reader)return;
            if(target==null && fetchFailed){Empty(true);return;}
            var n=target??rows.FirstOrDefault();
            if(n==null){Empty(false);return;}
            page=Math.Max(0,Array.IndexOf(rows,n))/4;
            Details(n,popup);
        }
        void Empty(bool failed)
        {
            Frame();
            Label(reader,"State",failed?"공지사항을 불러오지 못했습니다.":"등록된 공지사항이 없습니다.",250,365,1172,85,38,Color.white);
            if(failed)ButtonAt(reader,"Retry","다시 시도",668,490,336,80,()=>OpenNotices());
        }
        void Frame(string title="공지사항",Action previous=null)
        {
            Remove(ref reader);reader=Layer("Notices");
            readerBack=previous??CloseReader;
            var bg=Rect("SettingsArtwork",reader,0,0,W,H).gameObject.AddComponent<RawImage>();
            bg.texture=Resources.Load<Texture2D>("Menu/Settings/AccountPanel");
            Panel(reader,"Surface",175,199,1322,659,Ink);
            Panel(reader,"Head",734,81,264,91,Ink);
            Label(reader,"Title",title,710,73,310,99,50,Color.white);
            if(title=="공지사항")ButtonAt(reader,"Schedule","점검 일정",1067,85,222,75,()=>ScheduleList(0),false);
            ButtonAt(reader,"Back","<  이전",1323,85,146,75,readerBack);
        }
        void Details(Notice n,bool popup)
        {
            Frame();
            if(!login&&!n.Read)MarkRead(n,popup);
            if(popup)shown.Add(Key(n));
            for(int i=page*4;i<Math.Min(page*4+4,rows.Length);i++){
                var row=rows[i];float y=218+i%4*139;
                Panel(reader,"Border",193,y,443,130,row==n?Gold:Edge);
                Panel(reader,"Row",197,y+4,435,122,row==n?Blue:Ink);
                Label(reader,"Category",(row.Pinned?"고정 · ":"")+Level(row)+"   "+TimeText(row.StartsAt),215,y+10,385,39,26,row.Priority>0?Gold:Ice,true);
                Label(reader,"Subject",row.Title,215,y+50,390,66,31,Color.white,true);
                if(row!=n&&!row.Read&&!login)Dot(reader,595,y+13);
                Tap(reader,193,y,443,130,()=>Details(row,false));
            }
            if(rows.Length>4){
                if(page>0)ButtonAt(reader,"Previous","<",195,781,126,63,()=>Details(rows[--page*4],false),false);
                Label(reader,"Page",(page+1)+" / "+((rows.Length+3)/4),328,781,166,63,28,Muted);
                if((page+1)*4<rows.Length)ButtonAt(reader,"Next",">",505,781,126,63,()=>Details(rows[++page*4],false),false);
            }
            Panel(reader,"Reader",660,219,816,617,Blue);
            Label(reader,"Category",Level(n),693,237,710,55,32,Gold,true);
            Label(reader,"Title",n.Title,691,290,745,105,43,Color.white,true);
            Panel(reader,"Body",664,403,808,429,Ink);
            Label(reader,"Period",Range(n.StartsAt,n.EndsAt),692,417,746,58,33,Gold,true);
            Paragraph(reader,n.Body,692,496,742,257,31);
            Label(reader,"Updated","수정  "+TimeText(n.UpdatedAt)+"   ·   한국 시간",692,765,740,52,26,Muted,true);
        }
        static string Level(Notice n)=>n.Priority==2?"긴급 공지":n.Priority==1?"중요 공지":"일반 공지";
        async void MarkRead(Notice n,bool popup)
        {
            var op=revision;
            try{
                await GameApiClient.Request<object>("/api/me/announcements/"+n.Id+"/read?version="+n.Version+"&popup="+(popup?"true":"false"),"POST");
                if(!this||op!=revision)return;
                foreach(var item in rows)if(Key(item)==Key(n))item.Read=true;
                RefreshSettings();
                if(!login&&Current!=null)DrawBar();
            }catch(Exception){if(this&&op==revision)nextNews=Time.realtimeSinceStartup+5;}
        }
        void CloseReader(){readerBack=null;Remove(ref reader);if(cover)RefreshView(true);}
        static void Remove(ref RectTransform r)
        {
            if(!r)return;
            r.gameObject.SetActive(false);
            if(Application.isPlaying)Destroy(r.gameObject);else DestroyImmediate(r.gameObject);
            r=null;
        }
        RectTransform Layer(string name)
        {
            var p=Rect(name,host,0,0,W,H);
            Panel(p,"Blocker",0,0,W,H,new Color(0,0,.05f,.84f)).raycastTarget=true;
            return p;
        }
        static RectTransform Rect(string name,Transform p,float x,float y,float w,float h)
        {
            var g=new GameObject(name,typeof(RectTransform));g.layer=p.gameObject.layer;
            var r=(RectTransform)g.transform;r.SetParent(p,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);
            return r;
        }
        static Image Panel(Transform p,string name,float x,float y,float w,float h,Color c)
        {
            var v=Rect(name,p,x,y,w,h).gameObject.AddComponent<Image>();v.color=c;v.raycastTarget=false;return v;
        }
        static GameObject Dot(Transform p,float x,float y)
        {
            var dot=Rect("Unread",p,x,y,33,33).gameObject.AddComponent<RawImage>();
            dot.texture=Resources.Load<Texture2D>("Menu/Mail/Badge");dot.raycastTarget=false;
            return dot.gameObject;
        }
        TMP_Text Label(Transform p,string name,string value,float x,float y,float w,float h,float size,Color c,bool left=false)
        {
            var t=Rect(name,p,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.richText=false;
            t.text=value;t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMin=22;t.fontSizeMax=size;
            t.alignment=left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center;t.color=c;
            t.fontStyle=FontStyles.Bold;t.raycastTarget=false;t.overflowMode=TextOverflowModes.Ellipsis;return t;
        }
        void Paragraph(Transform p,string value,float x,float y,float w,float h,float size)
        {
            var area=Panel(p,"Scroll",x,y,w,h,Color.clear);area.raycastTarget=true;
            area.gameObject.AddComponent<RectMask2D>();
            var t=Label(area.transform,"Text",value,0,0,w-12,h,size,Color.white,true);
            t.alignment=TextAlignmentOptions.TopLeft;t.fontStyle=FontStyles.Normal;t.enableAutoSizing=false;
            t.overflowMode=TextOverflowModes.Overflow;t.lineSpacing=12;
            t.rectTransform.sizeDelta=new Vector2(w-12,Mathf.Max(h,t.GetPreferredValues(value,w-12,Mathf.Infinity).y+12));
            var scroll=area.gameObject.AddComponent<ScrollRect>();scroll.viewport=area.rectTransform;scroll.content=t.rectTransform;
            scroll.horizontal=false;scroll.scrollSensitivity=36;scroll.movementType=ScrollRect.MovementType.Clamped;
        }
        static void Tap(Transform p,float x,float y,float w,float h,Action click)
        {
            var box=Panel(p,"Hit",x,y,w,h,new Color(0,0,0,.001f));box.raycastTarget=true;
            var b=box.gameObject.AddComponent<Button>();b.targetGraphic=box;b.onClick.AddListener(()=>click());
        }
        TMP_Text ButtonAt(Transform p,string name,string value,float x,float y,float w,float h,Action click,bool gold=true)
        {
            var frame=Rect(name,p,x,y,w,h);
            Panel(frame,"Border",0,0,w,h,gold?Gold:Edge);
            var fill=Panel(frame,"Button",3,3,w-6,h-6,gold?Gold:Blue);fill.raycastTarget=true;
            var b=fill.gameObject.AddComponent<Button>();b.targetGraphic=fill;b.onClick.AddListener(()=>click());
            return Label(frame,"Label",value,9,0,w-18,h,32,gold?Ink:Color.white);
        }
    }
}
