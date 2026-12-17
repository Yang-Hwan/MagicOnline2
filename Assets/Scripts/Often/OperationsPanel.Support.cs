using System;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Assets.Scripts.Exert.BackSys.ServiceStatus;

namespace Assets.Scripts.Often
{
    public sealed partial class OperationsPanel
    {
        const string Tickets="/api/me/support/tickets";
        static readonly string[] Categories={"게임 오류","경기 결과·순위","코인·보상","결제·환불","계정·로그인","불량 사용자 신고","건의","기타"};
        [Serializable] sealed class Summary { public int UnreadAnswers; }
        [Serializable] sealed class Question
        {
            public string RequestKey=Guid.NewGuid().ToString(),Category=Categories[0],Subject="",Body="",MatchId="",Device;
            public long MessageId,PreviousId;
        }
        [Serializable] sealed class More { public string RequestKey=Guid.NewGuid().ToString(),Body=""; }
        [Serializable] sealed class Ticket
        {
            public long Id;
            public string State,Category,Subject,CreatedAt,UpdatedAt,MatchId;
            public bool Unread;
            public string Status=>State=="Closed"?"종료":State=="Answered"?"답변 완료":State=="Working"?"처리 중":"접수";
        }
        [Serializable] sealed class TicketList {public Ticket[] Rows;}
        [Serializable] sealed class Entry {public long Id;public bool Staff;public string Body,CreatedAt;}
        [Serializable] sealed class Detail {public Ticket Ticket;public Entry[] Rows;}
        [Serializable] sealed class Game
        {
            public string Id,PlayedAt,Hall,Result;
            public int Ball;
            public string Line => TimeText(PlayedAt)+"   ·   "+Hall+"   ·   "+Ball+"구   ·   "+Result;
        }
        [Serializable] sealed class GameList {public Game[] Rows;}
        Question draft=new Question();
        More follow=new More();
        long followId;
        string matchText="";
        int unreadAnswers,summaryRequest;
        GameObject newsDot,answerDot;
        TMP_Text supportButton;
        bool sending;

        void LoginHelp()
        {
            Frame("계정 문의");
            Label(reader,"Title","로그인이 어려우신가요?",239,254,1192,95,45,Gold);
            Paragraph(reader,"처음 가입한 로그인 방식을 확인해 주세요. Google과 네이버는 연동한 계정으로 로그인해야 합니다.\n\n로그인할 수 있다면 설정 > 고객센터 > 계정·로그인에서 문의해 주세요. 로그인 전 별도 접수는 준비 중입니다.\n\n비밀번호나 인증번호는 문의 내용에 입력하지 마세요.",301,382,1070,313,32);
            ButtonAt(reader,"Done","확인",668,727,336,80,CloseReader);
        }
        void ClearSupport()
        {
            summaryRequest++;unreadAnswers=0;draft=new Question();matchText="";follow=new More();followId=0;sending=false;
            RefreshSettings();
        }
        void RefreshSettings()
        {
            if(setting)setting.text=SettingsLabel;
            if(supportButton)supportButton.text="고객센터"+(unreadAnswers>0?"   "+unreadAnswers:"");
            if(newsDot)newsDot.SetActive(rows.Any(n=>!n.Read));
            if(answerDot)answerDot.SetActive(unreadAnswers>0);
        }
        async Task RefreshSupport()
        {
            int op=revision,query=++summaryRequest;
            try{
                var data=await GameApiClient.Request<Summary>("/api/me/notifications/summary",timeoutSeconds:6);
                if(!this||revision!=op||query!=summaryRequest)return;
                unreadAnswers=data.UnreadAnswers;RefreshSettings();
            }catch(Exception){if(this&&op==revision)nextNews=Time.realtimeSinceStartup+10;}
        }
        TMP_InputField Field(string name,string value,string placeholder,float y,float height,int limit,Action<string> changed)
        {
            var bg=Panel(reader,name,208,y,1256,height,Blue);bg.raycastTarget=true;
            var input=bg.gameObject.AddComponent<TMP_InputField>();
            var viewport=Rect("Clip",bg.transform,19,10,1218,height-20);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text=Label(viewport,"Input","",0,0,1218,height-20,32,Color.white,true);
            var hint=Label(viewport,"Hint",placeholder,0,0,1218,height-20,30,Muted,true);
            foreach(var t in new[]{text,hint}){
                t.enableAutoSizing=false;t.overflowMode=TextOverflowModes.Overflow;t.fontStyle=FontStyles.Normal;
                if(limit>100)t.alignment=TextAlignmentOptions.TopLeft;
            }
            input.targetGraphic=bg;input.textViewport=viewport;input.textComponent=text;input.placeholder=hint;
            input.fontAsset=font;input.richText=false;input.characterLimit=limit;
            input.lineType=limit>100?TMP_InputField.LineType.MultiLineNewline:TMP_InputField.LineType.SingleLine;
            input.text=value;input.onValueChanged.AddListener(x=>changed(x));MobileKeyboardLayout.Attach(input);
            return input;
        }
        void SupportTabs(bool create)
        {
            Frame("고객센터");
            ButtonAt(reader,"New","문의하기",207,211,277,75,Compose,create);
            ButtonAt(reader,"History","내 문의 내역"+(unreadAnswers>0?"   "+unreadAnswers:""),503,211,327,75,History,!create);
        }
        void StartQuestion(long message,long previous,string title)
        {
            draft=new Question{MessageId=message,PreviousId=previous,Subject=title,Category="기타"};matchText="";Compose();
        }
        void Compose()
        {
            SupportTabs(true);
            Label(reader,"Type","문의 유형",209,300,347,43,25,Muted,true);
            Label(reader,"Game","관련 경기 (선택)",610,300,824,43,25,Muted,true);
            ButtonAt(reader,"Type",draft.Category+"     >",208,346,380,72,ChooseType,false);
            ButtonAt(reader,"Game",string.IsNullOrEmpty(matchText)?"최근 경기 선택    >":matchText,608,346,855,72,SelectGame,false);
            var subject=Label(reader,"Subject","제목     "+draft.Subject.Length+" / 100",210,427,950,41,25,Muted,true);
            Field("Subject",draft.Subject,"문의 제목을 입력하세요.",471,69,100,x=>{draft.Subject=x;subject.text="제목     "+x.Length+" / 100";});
            var body=Label(reader,"Body","문의 내용     "+draft.Body.Length+" / 2,000",210,549,900,42,25,Muted,true);
            Field("Body",draft.Body,"발생 시각과 상황을 적어 주세요. 비밀번호와 인증번호는 제외해 주세요.",594,139,2000,x=>{draft.Body=x;body.text="문의 내용     "+x.Length+" / 2,000";});
            string device=Application.platform+" · "+SystemInfo.deviceModel+" · 앱 "+Application.version;
            draft.Device=device.Length>180?device.Substring(0,180):device;
            Label(reader,"Device","함께 전송   "+draft.Device,209,748,887,45,24,Muted,true);
            string relation=draft.MessageId>0?"관련 메시지 #"+draft.MessageId:draft.PreviousId>0?"이전 문의 #"+draft.PreviousId:"";
            var info=Label(reader,"Info",relation,209,791,912,48,25,Gold,true);
            ButtonAt(reader,"Send","문의 접수",1134,752,330,80,()=>Submit(info,0));
        }
        void ChooseType()
        {
            Frame("문의 유형",Compose);
            for(int i=0;i<Categories.Length;i++){
                var option=Categories[i];
                ButtonAt(reader,"Category",option,229+i%2*622,268+i/2*127,595,101,()=>{draft.Category=option;Compose();},draft.Category==option);
            }
        }
        async void SelectGame()
        {
            Frame("관련 경기",Compose);var layer=reader;CenterText("경기를 불러오고 있습니다.");
            try{
                var data=await GameApiClient.Request<GameList>("/api/me/support/matches");
                if(this&&layer&&reader==layer)Games(data.Rows,0);
            }catch(Exception){Failure(layer,SelectGame,Compose);}
        }
        void Games(Game[] games,int index)
        {
            Frame("관련 경기",Compose);
            Label(reader,"Hint","목록에 없다면 문의 내용에 경기 시각을 적어 주세요.",214,222,916,74,29,Ice,true);
            ButtonAt(reader,"None","선택 안 함",1151,220,313,75,()=>{draft.MatchId=matchText="";Compose();},false);
            if(games.Length==0)CenterText("최근에 완료된 경기가 없습니다.");
            for(int i=index*4;i<Math.Min(index*4+4,games.Length);i++){
                var game=games[i];
                ButtonAt(reader,"Match",game.Line,208,318+(i%4)*111,1254,93,()=>{
                    draft.MatchId=game.Id;matchText=game.Line;Compose();
                },draft.MatchId==game.Id);
            }
            Pager(index,(games.Length+3)/4,i=>Games(games,i));
        }
        async void Submit(TMP_Text status,long ticket)
        {
            if(sending)return;
            if(ticket==0&&(string.IsNullOrWhiteSpace(draft.Subject)||string.IsNullOrWhiteSpace(draft.Body)) ||
               ticket!=0&&string.IsNullOrWhiteSpace(follow.Body)){status.text="필수 항목을 입력해 주세요.";return;}
            sending=true;int op=revision;var layer=reader;
            status.text="접수 중입니다.";
            var canvas=layer.gameObject.AddComponent<CanvasGroup>();canvas.interactable=false;
            try{
                long id=ticket;
                if(ticket==0){
                    var created=await GameApiClient.Request<Ticket>(Tickets,"POST",draft);
                    id=created.Id;
                }else await GameApiClient.Request<object>(Tickets+"/"+ticket+"/replies","POST",follow);
                if(!this||op!=revision)return;
                if(ticket==0){draft=new Question();matchText="";}else follow=new More();
                if(!layer||reader!=layer)return;
                if(ticket!=0){Conversation(id,History);return;}
                Frame("접수 완료",History);
                Label(reader,"Title","문의가 접수되었습니다.",220,308,1232,96,52,Gold);
                Label(reader,"Number","접수번호   #"+id,220,436,1232,72,37,Ice);
                Label(reader,"Info","답변이 도착하면 우편함에서 알려 드립니다.",220,539,1232,56,32,Color.white);
                ButtonAt(reader,"Done","접수 내역 보기",615,673,442,88,()=>Conversation(id,History));
            }catch(Exception e){
                if(!this||op!=revision||!status)return;
                if(e is GameApiException api && api.Status==409){
                    if(ticket==0)draft.RequestKey=Guid.NewGuid().ToString();else follow.RequestKey=Guid.NewGuid().ToString();
                    status.text="문의 내역을 확인한 뒤 다시 시도해 주세요.";
                }else status.text="접수하지 못했습니다. 작성 내용은 유지됩니다.";
            }finally{if(this&&op==revision)sending=false;if(canvas){canvas.interactable=true;Destroy(canvas);}}
        }
        void Failure(RectTransform layer,Action again,Action previous)
        {
            if(!this||!layer||reader!=layer)return;
            Frame("고객센터",previous);CenterText("내역을 불러오지 못했습니다.");
            ButtonAt(reader,"Retry","다시 시도",668,555,336,80,again);
        }
        async void History()
        {
            SupportTabs(false);var layer=reader;CenterText("문의 내역을 불러오고 있습니다.");
            try{
                var data=await GameApiClient.Request<TicketList>(Tickets);
                if(this&&layer&&reader==layer)HistoryPage(data.Rows,0);
            }catch(Exception){Failure(layer,History,CloseReader);}
        }
        void HistoryPage(Ticket[] data,int index)
        {
            SupportTabs(false);
            if(data.Length==0)CenterText("아직 접수한 문의가 없습니다.");
            for(int i=index*4;i<Math.Min(index*4+4,data.Length);i++){
                var row=data[i];float y=309+(i%4)*115;
                Panel(reader,"Ticket",208,y,1256,103,Blue);
                Label(reader,"Status",row.Status,219,y+12,197,78,31,row.Unread?Gold:Ice);
                Label(reader,"Subject",row.Subject,431,y+4,780,54,32,Color.white,true);
                Label(reader,"Details","#"+row.Id+"    ·    "+TimeText(row.CreatedAt)+"    ·    "+row.Category,431,y+57,780,40,25,Muted,true);
                Label(reader,"New",row.Unread?"새 답변   >":">",1235,y+20,207,59,29,Gold);
                Tap(reader,208,y,1256,103,()=>Conversation(row.Id,History));
            }
            Pager(index,(data.Length+3)/4,i=>HistoryPage(data,i));
        }
        async void Conversation(long id,Action previous)
        {
            Frame("문의 상세",previous);var layer=reader;CenterText("문의 내용을 불러오고 있습니다.");
            try{
                string path=Tickets+"/"+id;
                var data=await GameApiClient.Request<Detail>(path);
                if(!this||!layer||reader!=layer)return;
                Frame("문의 상세",previous);var t=data.Ticket;
                Label(reader,"Title",t.Subject,218,219,1000,69,39,Color.white,true);
                Label(reader,"State",t.Status,1230,218,226,67,31,Ice);
                Label(reader,"Reference","접수번호 #"+id+"   ·   "+t.Category+"   ·   "+TimeText(t.CreatedAt),217,288,1207,51,27,Muted,true);
                var area=Panel(reader,"Dialogue",212,354,1248,371,Color.clear);area.raycastTarget=true;
                area.gameObject.AddComponent<RectMask2D>();var list=Rect("Rows",area.transform,0,0,1248,371);
                float y=0;
                foreach(var e in data.Rows){
                    float x=e.Staff?0:134;
                    var bg=Panel(list,"Entry",x,y,1100,0,e.Staff?Blue:new Color(.13f,.23f,.48f));
                    Label(bg.transform,"Author",(e.Staff?"매직쿠션 고객센터":"나")+"     "+TimeText(e.CreatedAt),24,11,1040,45,27,e.Staff?Gold:Ice,true);
                    var body=Label(bg.transform,"Body",e.Body,24,64,1045,45,31,Color.white,true);
                    body.fontStyle=FontStyles.Normal;body.alignment=TextAlignmentOptions.TopLeft;body.enableAutoSizing=false;body.overflowMode=TextOverflowModes.Overflow;
                    float height=body.GetPreferredValues(e.Body,1045,Mathf.Infinity).y+93;
                    body.rectTransform.sizeDelta=new Vector2(1045,height-64);bg.rectTransform.sizeDelta=new Vector2(1100,height);
                    y+=height+19;
                }
                list.sizeDelta=new Vector2(1248,Mathf.Max(371,y));
                var scroll=area.gameObject.AddComponent<ScrollRect>();scroll.viewport=area.rectTransform;scroll.content=list;scroll.horizontal=false;
                scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=40;scroll.verticalNormalizedPosition=0;
                ButtonAt(reader,"History","내 문의 내역",214,747,317,78,History,false);
                bool closed=t.State=="Closed";
                ButtonAt(reader,"Follow",closed?"새 문의로 이어가기":"추가 문의",1062,747,390,78,()=>{
                    if(closed)StartQuestion(0,id,t.Subject);else FollowUp(t);
                });
                if(t.Unread){
                    await GameApiClient.Request<object>(path+"/read?through="+data.Rows.Last().Id,"POST");
                    if(this)await RefreshSupport();
                }
            }catch(Exception){Failure(layer,()=>Conversation(id,previous),previous);}
        }
        void FollowUp(Ticket t)
        {
            if(followId!=t.Id){follow=new More();followId=t.Id;}
            Frame("추가 문의",()=>Conversation(t.Id,History));
            Label(reader,"Subject","#"+t.Id+"   "+t.Subject,210,247,1251,90,37,Gold,true);
            Field("Follow",follow.Body,"추가 문의를 입력해 주세요. (최대 2,000자)",366,314,2000,x=>follow.Body=x);
            var status=Label(reader,"Info","같은 접수번호로 문의를 이어갑니다.",209,727,903,77,28,Muted,true);
            ButtonAt(reader,"Send","추가 문의 접수",1134,723,330,80,()=>Submit(status,t.Id));
        }
    }
}
