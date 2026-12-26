using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Skin=Assets.Scripts.Sight.Surface.Consist.SeriesGraphic.Skin;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        const string SeriesApi="/api/user-series";
        MissionSeries working;
        SeriesPage seriesPolicy=new SeriesPage();
        List<MissionSeries> library=new List<MissionSeries>();
        List<MissionSeries> customOrder;
        static readonly Color Ice=new Color(.65f,.79f,.91f);
        static readonly Color Mint=new Color(.19f,.95f,.75f);
        static string NewIdentity()=>Guid.NewGuid().ToString("N");
        static bool Mine(MissionSeries s)=>s.Owner==GameApiClient.UserId;
        SeriesGraphic Surface(Transform parent,Skin style,float x,float y,float w,float h){
            var g=Node(style.ToString(),parent,x,y,w,h).gameObject.AddComponent<SeriesGraphic>();
            g.Style=style;g.raycastTarget=false;
            return g;
        }
        TMP_Text Caption(Transform parent,string value,float x,float y,float w,float h,float size,Color c,bool left=false)
            =>Text("Caption",parent,value,x,y,w,h,size,c,left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center,true);
        void SeriesButton(Transform parent,string title,float x,float y,float w,float h,bool primary,Action run){
            var frame=Surface(parent,primary?Skin.Gold:Skin.Blue,x,y,w,h);
            Caption(frame.transform,title,12,0,w-24,h,Mathf.Min(h*.43f,39),primary?Color.black:Color.white);
            Hit(title,parent,x,y,w,h,()=>run());
        }
        static readonly Color Sky=new Color32(89,220,255,255),Sun=new Color32(255,216,49,255),
            Coral=new Color32(255,142,124,255),RuleBlue=new Color32(36,68,100,255);
        static readonly string[] SeriesSteps={"리플레이 선택","미션 분석","순서 편집","등록 검토"};
        TMP_Text EndLabel(Transform parent,string title,float end,float y,float w,float h,float size,Color c)
            =>Text("Right",parent,title,end-w,y,w,h,size,c,TextAlignmentOptions.MidlineRight,true);
        void SeriesIcon(Transform parent,Skin style,float x,float y,float size,Color color,int grade=0){
            var g=Surface(parent,style,x,y,size,size);g.color=color;g.Grade=grade;
        }
        void SeriesScreen(string title,Action back,int step=0){
            CloseModal();modal=Node("User Missions",design,0,0,Width,Height);
            Surface(modal,Skin.Background,0,0,Width,Height).raycastTarget=true;
            Box("Footer",modal,0,834,Width,107,new Color32(7,20,36,255));
            foreach(int y in new[]{129,833})Box("Rule",modal,0,y,Width,2,RuleBlue);
            Surface(modal,Skin.Back,46,26,78,78);
            Hit("Back",modal,20,8,125,113,()=>back());
            var heading=Caption(modal,title,148,13,636,94,54,Color.white,true);
            heading.fontStyle|=FontStyles.Italic;
            Box("Accent",modal,148,98,Mathf.Min(600,heading.preferredWidth),5,Sun);
            if(step==0)return;
            for(int i=1;i<=4;i++){
                bool current=i==step;
                float x=i==1?850:1094+(i-2)*184;
                SeriesIcon(modal,Skin.Step,x,42,46,current?Sun:RuleBlue,current?1:0);
                if(i<step)SeriesIcon(modal,Skin.Check,x+9,51,28,Sky);
                else Caption(modal,i.ToString(),x,42,46,46,26,current?Color.black:Ice);
                Caption(modal,SeriesSteps[i-1],x+53,35,i==1?180:120,58,26,current?Sun:Ice,true);
            }
        }
        void SeriesMenu(float right,float top,string[] options,Action<int> choose,int selected=-1){
            var layer=Node("Menu",modal,0,0,Width,Height);
            Box("Shade",layer,0,0,Width,Height,new Color(0,.03f,.08f,.68f));
            void Dismiss(){layer.gameObject.SetActive(false);Dispose(layer.gameObject);}
            Hit("Dismiss",layer,0,0,Width,Height,Dismiss);
            const int width=356,pitch=82;
            float h=options.Length*pitch+14;
            var panel=Surface(layer,Skin.Blue,right-width,Mathf.Min(top,822-h),width,h).transform;
            for(int i=0;i<options.Length;i++){
                int n=i;float y=7+i*pitch;
                if(i==selected){
                    Surface(panel,Skin.Active,7,y,width-14,pitch);
                    SeriesIcon(panel,Skin.Check,width-65,y+23,36,Sun);
                }
                Skin icon=options==SortTitles?i switch {0=>Skin.Vote,1=>Skin.People,2=>Skin.Clock,3=>Skin.Trend,_=>Skin.Medal}
                    :i==0?Skin.Medal:Skin.Block;
                SeriesIcon(panel,icon,26,y+22,38,i==selected?Sun:Ice,3);
                Caption(panel,options[i],87,y,width-153,pitch,29,i==selected?Sun:Color.white,true);
                Hit(options[i],panel,0,y,width,pitch,()=>{Dismiss();choose(n);});
            }
        }
        int PageStart(int count,int size,int page,Action<int> jump){
            int pages=(count+size-1)/size;
            if(pages<=1)return 0;
            page=Mathf.Clamp(page,0,pages-1);
            int visible=Mathf.Min(pages,3),start=Mathf.Clamp(page-1,0,pages-visible);
            float left=(Width-80*visible)/2;
            void Arrow(int dir,float x){
                int dest=page+dir;bool enabled=dest>=0&&dest<pages;
                SeriesIcon(modal,dir<0?Skin.Prev:Skin.Next,x+24,870,32,enabled?Ice:RuleBlue);
                if(enabled)Hit(dir<0?"Previous":"Next",modal,x,844,80,88,()=>jump(dest));
            }
            Arrow(-1,left-80);Arrow(1,left+visible*80);
            for(int i=0;i<visible;i++){
                int k=start+i;float x=left+i*80;
                if(k==page)Surface(modal,Skin.Active,x+6,854,68,67);
                Caption(modal,(k+1).ToString(),x,854,80,67,31,k==page?Sun:Color.white);
                if(k!=page)Hit("Page "+(k+1),modal,x,844,80,88,()=>jump(k));
            }
            return page*size;
        }
        Transform SeriesRows(){
            return Surface(modal,Skin.Panel,44,230,1584,580).transform;
        }
        Transform SeriesRow(Transform panel,int index,int rows=6){
            float pitch=576f/rows;
            var row=Node("Row",panel,2,2+pitch*index,1580,pitch);
            if(index>0)Box("Divider",row,0,0,1580,2,RuleBlue);
            return row;
        }
        SeriesGraphic TablePreview(Transform parent,SeriesCover cover,float x,float y,float width,UserMissionReplay shot=null){
            var g=Surface(parent,Skin.Felt,x,y,760,376);
            g.rectTransform.localScale=Vector3.one*(width/760f);
            if(cover?.Layout==null||(cover.Layout.Length!=6&&cover.Layout.Length!=8)){
                Caption(g.transform,"미리보기 없음",36,95,688,186,68,Color.white);return g;
            }
            g.Shot=shot;g.Cover=cover;
            g.Grade=cover.Layout.Length==8?1:cover.Route?.Length>12?2:0;
            g.Balls=new RectTransform[cover.Layout.Length/2];
            var icons=Resources.Load<Texture2D>("StageMissions/StageListIcons");
            float size=width<300?49:43;
            for(int i=0;i<g.Balls.Length;i++){
                var b=Art("Ball",g.transform,icons,0,0,size,size);
                b.uvRect=new Rect((Mathf.Min(i,2)*512+64)/1536f,1-968/1024f,384/1536f,392/1024f);
                b.rectTransform.pivot=Vector2.one*.5f;g.Balls[i]=b.rectTransform;
            }
            g.PositionBalls(0);
            return g;
        }
        ScrollRect SeriesScroll(float x,float y,float w,float h,float height){
            var view=Node("Scroll",modal,x,y,w,h);
            view.gameObject.AddComponent<RectMask2D>();view.gameObject.AddComponent<Image>().color=Color.clear;
            var scroll=view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view;scroll.content=Node("Items",view,0,0,w,Mathf.Max(height,h));
            scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=54;
            return scroll;
        }
        Transform SeriesPopup(string title,float height,out Action dismiss){
            var layer=Box("Dialog",modal,0,0,Width,Height,new Color(0,.03f,.08f,.76f));layer.raycastTarget=true;
            var panel=Surface(layer.transform,Skin.Panel,344,(Height-height)/2,984,height).transform;
            void Close(){layer.gameObject.SetActive(false);Dispose(layer.gameObject);}
            Caption(panel,title,52,27,807,72,39,Color.white,true);
            SeriesIcon(panel,Skin.Close,888,42,42,Ice);
            Hit("Close dialog",panel,855,10,108,104,Close);
            dismiss=Close;
            return panel;
        }
        void SeriesNotice(string message,Action accept=null){
            var block=Box("Blocker",modal,0,0,Width,Height,new Color(0,0,0,.78f));block.raycastTarget=true;
            var box=Surface(block.transform,Skin.Panel,356,290,960,365);
            Caption(box.transform,message,40,32,880,180,38,Color.white);
            void Dismiss()=>Dispose(block.gameObject);
            if(accept==null)SeriesButton(box.transform,"확인",290,235,380,90,true,Dismiss);
            else{
                SeriesButton(box.transform,"취소",85,235,360,90,false,Dismiss);
                SeriesButton(box.transform,"확인",520,235,360,90,true,()=>{Dismiss();accept();});
            }
        }
        async void SeriesRequest(string caption,Func<Task<Action>> request){
            var screen=modal;var owner=GameApiClient.UserId;
            var wait=Box("Wait",screen,0,0,Width,Height,new Color(0,0,0,.85f));wait.raycastTarget=true;
            Caption(wait.transform,caption,100,410,1472,100,45,Yellow);
            try{
                var next=await request();
                if(this&&screen&&screen==modal&&owner==GameApiClient.UserId)next();
            }catch(Exception ex){
                if(this&&screen&&screen==modal&&owner==GameApiClient.UserId)SeriesNotice(ex is GameApiException e ? SeriesError(e) :
                    ex is InvalidDataException?ex.Message:"요청을 완료하지 못했습니다. 연결을 확인해 주세요.");
                Debug.LogWarning(ex is GameApiException api
                    ? $"Series {caption} HTTP {api.Status} ({api.Result})"
                    : "Series "+ex.GetType().Name);
            }finally{if(wait)Dispose(wait.gameObject);}
        }
        static string SeriesError(GameApiException e)=>e.Message switch {
            "SeriesTitle"=>"제목에서 욕설, 광고, 링크 또는 특수 태그를 지워 주세요.",
            "SeriesLink"=>"구글 또는 네이버 계정을 연동한 후 공개할 수 있어요.",
            "SeriesGames"=>"멀티플레이 20경기 완료 후 공개할 수 있어요.",
            "SeriesMinimum"=>"공개 시리즈에는 미션이 5개 이상 필요해요.",
            "SeriesDuplicate"=>"같은 리플레이는 내 공개 시리즈 전체에서 한 번만 사용할 수 있어요.",
            "SeriesFee"=>"첫 공개 비용을 확인해 주세요. 최신 버전에서 다시 열어 주세요.",
            "SeriesCoins"=>"첫 공개에 필요한 10,000코인이 부족해요.",
            "SeriesSlots"=>"공개 한도에 도달했어요. 다른 시리즈를 비공개로 바꾸면 자리가 생겨요.",
            "SeriesDaily"=>"신규 공개는 하루 1회입니다. 한국 시간 자정 이후 다시 시도해 주세요.",
            "SeriesHidden" or "SeriesRestricted"=>"운영자가 공개를 제한했습니다. 비공개 저장은 가능해요.",
            "SeriesFoul"=>"상대 수구에 닿은 4구 미션을 제외해 주세요.",
            "SeriesVote"=>"서로 다른 미션 3개를 직접 플레이한 뒤 추천할 수 있어요.",
            "SeriesReported"=>"이미 신고한 시리즈입니다.",
            "SeriesConflict" or "SeriesNotFound"=>"시리즈가 변경됐습니다. 목록에서 다시 열어 주세요.",
            "InvalidSeries" or "InvalidMission"=>"제목과 미션 리플레이를 확인해 주세요.",
            "SeriesSize"=>"시리즈 용량이 너무 큽니다. 미션 수를 줄여 주세요.",
            "Maintenance"=>e.UserMessage,
            _=>e.Status switch {
                400=>"서버가 요청 형식을 처리하지 못했습니다. (400)\n편집 중이라면 임시저장 후 게임 버전을 확인해 주세요.",
                401=>"로그인 시간이 만료됐습니다. 다시 로그인해 주세요.",
                403=>"이 작업을 수행할 권한이 없습니다.",
                404=>"시리즈를 찾을 수 없거나 서버에서 아직 지원하지 않는 기능입니다.",
                413=>"시리즈 용량이 너무 큽니다. 미션 수를 줄여 주세요.",
                429=>"잠시 후 다시 시도해 주세요.",
                >=500=>$"서버 처리 중 오류가 발생했습니다. ({e.Status})\n잠시 후 다시 시도해 주세요.",
                >0=>$"요청을 처리하지 못했습니다. ({e.Status})",
                _=>"요청을 완료하지 못했습니다. 연결을 확인해 주세요."
            }
        };
        static string DraftPath=>Path.Combine(Application.persistentDataPath,"SeriesDraft-"+GameApiClient.UserId+".json");
        void SaveDraft(){
            try{
                working.OrderIds=customOrder?.Select(s=>s.Id).ToArray()??Array.Empty<string>();
                string file=DraftPath;
                File.WriteAllText(file+".tmp",JsonUtility.ToJson(working));
                if(File.Exists(file))File.Replace(file+".tmp",file,null);
                else File.Move(file+".tmp",file);
                SeriesNotice("이 기기에 임시저장했습니다. 내 시리즈에서 이어서 편집할 수 있어요.");
            }catch(IOException){SeriesNotice("기기 저장 공간을 확인해 주세요");}
        }
        static Task AnalyzeSeries(MissionSeries data,bool edit)=>Task.Run(()=>{
            foreach(var m in data.Missions){
                try{m.Analysis=UserMissionReplay.Analyze(Convert.FromBase64String(m.Data));}
                catch(InvalidDataException e) when(e.Message=="상대 수구 접촉"){
                    if(!edit)throw new InvalidDataException("상대 수구 접촉 파울이 있는 4구 미션입니다. 제작자의 수정이 필요해요.");
                    // Keep old fouled entries in the editable copy until the owner explicitly removes them.
                    m.Analysis=null;
                }
            }
        });
        void ResumeSeries(){
            string file=DraftPath;
            SeriesRequest("임시저장을 불러오는 중",async ()=>{
                var data=JsonUtility.FromJson<MissionSeries>(File.ReadAllText(file));
                if(!Mine(data))throw new InvalidDataException("계정을 확인해 주세요");
                await AnalyzeSeries(data,true);
                return ()=>{
                    working=data;BeginEditing();
                    if(data.OrderIds!=null&&data.OrderIds.Length>0){
                        customOrder=library.Where(s=>Mine(s)&&s.Id!=data.Id).Append(data)
                            .OrderBy(s=>Array.IndexOf(data.OrderIds,s.Id)<0?int.MaxValue:Array.IndexOf(data.OrderIds,s.Id)).ToList();
                    }
                    MissionEditor();
                };
            });
        }
        void LoadSeries(MissionSeries s,bool edit,bool details=false){
            SeriesRequest("미션을 준비하는 중",async ()=>{
                var data=await GameApiClient.Request<MissionSeries>(SeriesApi+"/"+s.Id,timeoutSeconds:45);
                await AnalyzeSeries(data,edit);
                return ()=>{
                    if(edit){working=data;BeginEditing();if(details)SeriesDetails();else MissionEditor();}
                    else{StageMissions.UseSeries(data);ShowSeriesStages();}
                };
            });
        }
        void BeginEditing(){
            picked.Clear();customOrder=null;folderIndex=slotPage=editPage=0;slotCovers.Clear();
        }
        void DraftButton(){
            SeriesButton(modal,"임시저장",44,850,184,75,false,()=>{
                if(File.Exists(DraftPath))SeriesNotice("이 기기의 이전 임시저장을 교체할까요?",SaveDraft);
                else SaveDraft();
            });
        }
        void SeriesDetails(){
            SeriesScreen("등록 검토",MissionEditor,4);
            var left=Surface(modal,Skin.Panel,44,160,778,642).transform;
            var right=Surface(modal,Skin.Panel,850,160,778,642).transform;
            var first=working.Missions.FirstOrDefault()?.Analysis;
            TablePreview(left,first?.Cover(),39,38,700);
            bool paid=working.PublishedBefore||library.Any(s=>s.Id==working.Id&&s.PublishedBefore);
            bool fee=working.Public&&!paid;
            int count=working.Missions.Count;
            SeriesPair(left,"등록할 미션",count+"개",415,Sky);
            SeriesPair(left,"보유 코인",seriesPolicy.Slots>0?$"{seriesPolicy.Coins:N0}코인":"조회 불가",481,Color.white);
            SeriesPair(left,fee?"첫 공개 비용":"등록 비용",fee?$"{SeriesRules.Fee:N0}코인":"무료",547,fee?Sun:Mint);
            Caption(right,"시리즈 제목",40,28,669,55,30,Ice,true);
            Surface(right,Skin.Blue,39,85,700,90);
            var input=GInput("Series title",right,44,90,690,80,"제목을 입력해 주세요",40);
            input.targetGraphic.color=new Color32(9,28,48,255);
            input.textComponent.fontSize=34;input.text=working.Title;
            input.onValueChanged.AddListener(v=>working.Title=v);
            Surface(right,Skin.Inset,40,216,698,82);
            for(int i=0;i<2;i++){
                bool show=i==0;float x=48+i*345;bool active=working.Public==show;
                if(active)Surface(right,Skin.Active,x,224,337,66);
                string title=show?"공개":"비공개";
                SeriesIcon(right,show?Skin.Target:Skin.Lock,x+79,241,31,show?Sun:Ice);
                Caption(right,title,x+114,224,134,66,32,active?Color.white:Ice);
                Hit(title,right,x,214,337,86,()=>{working.Public=show;SeriesDetails();});
            }
            if(working.Public&&seriesPolicy.Slots==0){
                Caption(right,"서버에서 공개 조건을 확인할 수 없습니다.\n비공개 저장은 가능합니다.",40,341,696,219,32,Ice,true);
            }else if(working.Public){
                var p=seriesPolicy;
                bool already=library.Any(s=>s.Id==working.Id&&s.Public);
                int used=library.Count(s=>Mine(s)&&s.Public);
                SeriesPair(right,p.Linked?"계정 연동 완료":"계정 연동 필요",$"멀티 {p.Games} / {SeriesRules.MinGames}경기",327,
                    p.Games>=SeriesRules.MinGames?Mint:Coral);
                SeriesPair(right,$"미션 {SeriesRules.MinMissions}~100개",count+"개",403,count>=SeriesRules.MinMissions?Mint:Coral);
                SeriesPair(right,"공개 한도",p.SlotLimitExempt?"제한 없음":$"{used} / {p.Slots}개",479,
                    p.SlotLimitExempt||already||used<p.Slots?Color.white:Coral);
                string msg=p.Restricted||working.Hidden?"공개 제한 중입니다. 비공개 저장은 가능합니다.":
                    paid?"수정과 재공개는 무료입니다.":
                    p.DailyLimitExempt?"게임 관리자는 일일 공개 횟수 제한이 없습니다.":
                    p.PublishedToday?"오늘은 이미 새 시리즈를 공개했습니다.":"신규 공개는 하루에 1회 가능합니다.";
                Caption(right,msg,40,550,691,58,26,Ice,true);
            }else Caption(right,"나만 볼 수 있는 시리즈로 저장됩니다.\n나중에 편집 화면에서 공개할 수 있어요.",40,341,696,219,32,Ice,true);
            DraftButton();
            SeriesButton(modal,working.Public?"공개 등록":"비공개 저장",1350,850,278,75,true,()=>{
                working.Title=input.text.Trim();
                if(working.Title.Length==0){SeriesNotice("시리즈 제목을 입력해 주세요");return;}
                if(!ReadyForReview())return;
                working.ConfirmFee=0;
                working.ConfirmReset=false;
                if(working.Public&&seriesPolicy.Slots==0){SeriesNotice("공개 조건을 확인할 수 없습니다.\n비공개로 저장한 뒤 나중에 공개해 주세요.");return;}
                if(working.Public&&working.Missions.Count<SeriesRules.MinMissions){SeriesNotice("공개하려면 미션을 5개 이상 담아 주세요.");return;}
                if(fee)FirstPublishDialog();else SubmitSeries();
            });
        }
        void FirstPublishDialog(){
            var panel=SeriesPopup("첫 공개 비용",468,out var close);
            long balance=seriesPolicy.Coins-SeriesRules.Fee;
            Caption(panel,$"공개할 때 {SeriesRules.Fee:N0}코인이 차감됩니다.\n이 시리즈의 수정과 재공개는 무료예요.",54,117,876,116,32,Ice,true);
            Caption(panel,balance<0?"부족한 코인":"공개 후 잔액",54,244,415,65,30,Ice,true);
            EndLabel(panel,$"{Math.Abs(balance):N0}코인",930,244,415,65,32,balance<0?Coral:Sun);
            SeriesButton(panel,"취소",54,338,423,81,false,close);
            if(balance>=0)SeriesButton(panel,"공개하기",505,338,425,81,true,()=>{
                close();working.ConfirmFee=SeriesRules.Fee;SubmitSeries();
            });
        }
        // The original API rejects unknown JSON fields. Keep response metadata and
        // local draft state out of writes, including nested cover and activity data.
        [Serializable] class SeriesWrite {
            public string Id,Title;
            public bool Public;
            public int Revision;
            public string[] OrderIds;
            public List<SeriesEntry> Missions;
        }
        [Serializable] sealed class ConfirmedSeriesWrite : SeriesWrite {
            public int ConfirmFee;
            public bool ConfirmReset;
        }
        static object SeriesPayload(MissionSeries data){
            SeriesWrite body=data.Public||data.ConfirmReset
                ?new ConfirmedSeriesWrite{ConfirmFee=data.Public?data.ConfirmFee:0,ConfirmReset=data.ConfirmReset}
                :new SeriesWrite();
            body.Id=data.Id;body.Title=data.Title;body.Public=data.Public;body.Revision=data.Revision;
            body.OrderIds=data.OrderIds;body.Missions=data.Missions;
            return body;
        }
        void SubmitSeries(){
            if(working.Missions.Count==0||string.IsNullOrWhiteSpace(working.Title)){SeriesNotice("제목과 미션을 확인해 주세요");return;}
            working.OrderIds=customOrder?.Select(s=>s.Id).ToArray()??Array.Empty<string>();
            SeriesRequest("시리즈를 등록하는 중",async ()=>{
                try{await GameApiClient.Request<MissionSeries>(SeriesApi,"POST",SeriesPayload(working),timeoutSeconds:60);}
                catch(GameApiException e) when(e.Message=="SeriesReset"&&!working.ConfirmReset){
                    return ()=>SeriesNotice("미션 구성이 바뀌어 도전·추천·완주 기록이 초기화됩니다.\n이미 받은 보상은 유지됩니다. 저장할까요?",()=>{
                        working.ConfirmReset=true;SubmitSeries();
                    });
                }
                return ()=>{
                    try{
                        if(File.Exists(DraftPath)&&JsonUtility.FromJson<MissionSeries>(File.ReadAllText(DraftPath)).Id==working.Id)
                            File.Delete(DraftPath);
                    }catch(IOException){Debug.LogWarning("시리즈 임시 파일을 정리할 수 없습니다");}
                    working=null;BeginEditing();nextWalletRefresh=0;RefreshWalletFromServer();SeriesHub(true);
                };
            });
        }

        sealed class Pick {
            public string Path,Label,Error;
            public SeriesEntry Item;
            public SeriesCover Cover;
        }
        readonly List<Pick> picked=new List<Pick>();
        int folderIndex,slotPage;
        static string SlotRoot=>Path.Combine(Application.persistentDataPath,"PracticeReplays");
        static List<string> Folders(){
            var list=new List<string>{SlotRoot};var root=Path.Combine(SlotRoot,"Folders");
            if(Directory.Exists(root))list.AddRange(Directory.GetDirectories(root).Where(p=>
                (Path.GetFileName(p)=="stage-reference"||Guid.TryParseExact(Path.GetFileName(p),"N",out _))&&
                (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0).OrderBy(p=>p));
            return list;
        }
        static string FolderName(string path){
            if(path==SlotRoot)return "기본";
            if(Path.GetFileName(path)=="stage-reference")return "기존 리플레이";
            var file=Path.Combine(path,"name.txt");
            return File.Exists(file)?File.ReadAllText(file).Trim():"개별 리플레이";
        }
        const int SlotsPerPage=18;
        int editPage;
        readonly Dictionary<string,SeriesCover> slotCovers=new Dictionary<string,SeriesCover>();
        void SlotSelection(){
            var folders=Folders();folderIndex=Mathf.Clamp(folderIndex,0,folders.Count-1);
            var path=folders[folderIndex];
            SlotGrid(path,FolderName(path),Path.GetFileName(path)=="stage-reference"?100:30,()=>{
                SeriesScreen("폴더 선택",SlotSelection);
                var scroll=SeriesScroll(120,170,1432,633,folders.Count*98);
                for(int i=0;i<folders.Count;i++){
                    int k=i;SeriesButton(scroll.content,FolderName(folders[i]),0,i*98,1430,88,k==folderIndex,()=>{
                        folderIndex=k;slotPage=0;SlotSelection();
                    });
                }
            });
        }
        static SeriesCover ReadSlotCover(string file){
            try{
                if(new FileInfo(file).Length<=4000000)return UserMissionReplay.Preview(File.ReadAllBytes(file));
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){}
            return null;
        }
        async void SlotGrid(string path,string folder,int total,Action folders){
            SeriesScreen("리플레이 선택",()=>{
                if(working.Missions.Count>0||working.Revision>0)MissionEditor();
                else{
                    void Exit(){working=null;BeginEditing();ShowLibrary(true);}
                    if(picked.Count>0)SeriesNotice("선택을 취소하고 목록으로 돌아갈까요?",Exit);
                    else Exit();
                }
            },1);
            var screen=modal;
            SeriesIcon(screen,Skin.Down,44,161,35,Sky);
            Caption(screen,folder,90,143,1053,72,30,Sky,true);
            Hit("Folder",screen,32,135,1130,87,()=>folders());
            EndLabel(screen,"선택 해제",1628,143,340,72,28,Ice);
            int first=PageStart(total,SlotsPerPage,slotPage,p=>{slotPage=p;SlotGrid(path,folder,total,folders);});
            var count=Caption(screen,$"선택 {picked.Count}개",44,850,500,75,30,Sun,true);
            SeriesButton(screen,"미션 분석하기",1338,850,290,75,true,AnalyzePicked);
            var missing=new List<(string file,Transform card)>();
            var refresh=new List<Action>();
            for(int i=0;i<SlotsPerPage&&first+i<total;i++){
                int n=first+i+1;
                string file=Path.Combine(path,$"slot{n:00}.bin");
                var cell=Surface(screen,Skin.Panel,44+i%6*267,230+i/6*198,249,182);
                bool cached=slotCovers.TryGetValue(file,out var cover);
                bool exists=cached||File.Exists(file);
                var number=Caption(cell.transform,n.ToString("00"),5,118,239,58,30,Ice);
                if(!exists){
                    Caption(cell.transform,"빈 슬롯",14,22,221,98,27,new Color(.4f,.54f,.68f));continue;
                }
                if(cached)SlotTable(cell.transform,cover);
                else missing.Add((file,cell.transform));
                var tick=Surface(cell.transform,Skin.Step,203,4,42,42);
                tick.Grade=1;tick.color=Sun;
                SeriesIcon(tick.transform,Skin.Check,6,6,30,Color.black);
                void Refresh(){
                    bool chosen=picked.Any(p=>p.Path==file);
                    tick.gameObject.SetActive(chosen);number.color=chosen?Sun:Color.white;
                    cell.Style=chosen?Skin.Selected:Skin.Panel;cell.SetVerticesDirty();
                    count.text=$"선택 {picked.Count}개";
                }
                Refresh();refresh.Add(Refresh);
                Hit("Slot "+n,cell.transform,0,0,249,182,()=>{
                    if(picked.RemoveAll(p=>p.Path==file)==0){
                        if(picked.Count+working.Missions.Count>=100){SeriesNotice("한 시리즈에는 최대 100개까지 담을 수 있어요");return;}
                        slotCovers.TryGetValue(file,out var preview);
                        picked.Add(new Pick{Path=file,Label=folder+"  "+n.ToString("00"),Cover=preview});
                    }
                    Refresh();
                });
            }
            Hit("선택 해제",screen,1371,135,265,87,()=>{
                picked.Clear();count.text="선택 0개";foreach(var update in refresh)update();
            });
            // Decode at most one replay at a time. Only the compact geometry survives a page change.
            foreach(var slot in missing){
                var preview=await Task.Run(()=>ReadSlotCover(slot.file));
                if(!this||!screen||screen!=modal)return;
                slotCovers[slot.file]=preview;
                var selected=picked.Find(p=>p.Path==slot.file);
                if(selected!=null)selected.Cover=preview;
                SlotTable(slot.card,preview);
            }
        }
        void SlotTable(Transform card,SeriesCover cover){
            if(cover!=null)TablePreview(card,cover,21,19,207).transform.SetAsFirstSibling();
            else Caption(card,"미리보기 없음",10,22,229,96,25,Ice);
        }
        async void AnalyzePicked(){
            if(picked.Count==0){SeriesNotice("개별 리플레이를 선택해 주세요");return;}
            if(picked.Count+working.Missions.Count>100){SeriesNotice("한 시리즈에는 최대 100개까지 담을 수 있어요");return;}
            var screen=modal;
            var block=Box("Analysis",screen,0,0,Width,Height,new Color(0,0,0,.88f));block.raycastTarget=true;
            var status=Caption(block.transform,"분석 중",100,405,1472,110,48,Yellow);
            int size=working.Missions.Sum(m=>m.Data.Length);
            foreach(var p in picked.ToArray()){
                p.Error=null;p.Item=null;
                try{
                    status.text=p.Label+"   분석 중";
                    var item=await Task.Run(()=>{
                        if(new FileInfo(p.Path).Length>4000000)throw new InvalidDataException("파일 용량 초과");
                        var shot=UserMissionReplay.Analyze(File.ReadAllBytes(p.Path),true);
                        string file=Path.ChangeExtension(p.Path,"title.txt");
                        string title=File.Exists(file)?File.ReadAllText(file).Trim():"";
                        if(title=="")title=p.Label;
                        title=new string(title.Where(c=>!char.IsControl(c)).Take(40).ToArray());
                        return new SeriesEntry{Id=NewIdentity(),Title=title,Data=Convert.ToBase64String(shot.Bytes),Analysis=shot};
                    });
                    if(size+item.Data.Length>20000000)throw new InvalidDataException("시리즈 용량 초과");
                    p.Item=item;size+=item.Data.Length;
                }catch(InvalidDataException e){p.Error=e.Message;}
                catch(Exception){p.Error="파일 읽기 실패";}
                if(!this||!screen||screen!=modal)return;
            }
            Results(0);
        }
        static string RouteText(UserMissionReplay a){
            int i=0;
            return string.Join(" → ",StageMissions.RequiredOrder(a.Order).Select(c=>c=='L'?"왼쪽":c=='R'?"오른쪽":c=='T'?"위":c=='B'?"아래":a.Objects[i++]==a.Objects[0]?"적구1":"적구2"));
        }
        void Results(int page){
            SeriesScreen("자동 분석 결과",SlotSelection,2);
            int valid=picked.Count(p=>p.Item!=null);
            Caption(modal,$"선택 {picked.Count}개",44,143,545,72,29,Ice,true);
            EndLabel(modal,$"등록 가능 {valid}개",1320,143,492,72,30,Mint);
            EndLabel(modal,$"등록 제외 {picked.Count-valid}개",1628,143,296,72,30,Coral);
            int first=PageStart(picked.Count,6,page,Results);
            var panel=SeriesRows();
            for(int i=0;i<6&&first+i<picked.Count;i++){
                var p=picked[first+i];var row=SeriesRow(panel,i);
                var a=p.Item?.Analysis;
                Caption(row,(first+i+1).ToString("00"),4,0,96,96,30,Sky);
                TablePreview(row,a?.Cover()??p.Cover,106,13,140);
                Caption(row,p.Item?.Title??p.Label,270,6,935,48,33,Color.white,true);
                string note=a!=null?$"{a.Balls}구  ·  쿠션 {a.Order.Count(c=>c!='O')}회":
                    p.Error=="상대 수구 접촉"?"4구  ·  상대 수구 접촉 파울":p.Error;
                Caption(row,note,270,53,935,36,25,Ice,true);
                SeriesIcon(row,a!=null?Skin.Check:Skin.Block,1259,31,34,a!=null?Mint:Coral);
                EndLabel(row,a==null?"등록 제외":"득점 확인",1474,0,170,96,28,a!=null?Mint:Coral);
                SeriesIcon(row,Skin.Next,1514,31,34,Ice);
                Hit("Preview",row,0,0,1580,96,()=>PreviewPicked(p));
            }
            Caption(modal,"등록 가능한 미션만 추가됩니다.",44,850,530,75,27,Ice,true);
            if(valid>0)SeriesButton(modal,valid+"개 추가",1398,850,230,75,true,()=>{
                editPage=working.Missions.Count/6;
                working.Missions.AddRange(picked.Where(p=>p.Item!=null).Select(p=>p.Item));
                picked.Clear();MissionEditor();
            });
            else SeriesButton(modal,"다시 선택",1398,850,230,75,true,SlotSelection);
        }
        void PreviewPicked(Pick p){
            var box=SeriesPopup(p.Item?.Title??p.Label,817,out var close);
            var a=p.Item?.Analysis;
            var table=TablePreview(box,a?.Cover()??p.Cover,68,105,848,a);
            if(a!=null){
                int banks=a.Order.IndexOf('O');
                string type=banks>=3?"쓰리뱅크":banks==2?"투뱅크":banks==1?"원뱅크":"일반";
                Caption(box,$"{a.Balls}구  ·  {type}",40,538,904,55,31,Sun);
                Caption(box,RouteText(a),40,592,904,75,29,Color.white);
                SeriesButton(box,"시범보기",513,694,403,80,true,table.Play);
            }else Caption(box,p.Error=="상대 수구 접촉"?"상대 수구에 닿아 등록할 수 없어요.":p.Error,40,548,904,106,35,Coral);
            SeriesButton(box,"닫기",a==null?291:68,694,403,80,false,close);
        }
        Transform SortRow<T>(ScrollRect scroll,List<T> items,int i,Action<float> redraw){
            const float pitch=126;
            var row=Surface(scroll.content,Skin.Panel,0,i*pitch,1530,pitch-10);
            var grip=Surface(row.transform,Skin.Grip,0,0,104,pitch-10);
            grip.color=Ice;grip.raycastTarget=true;
            var drag=grip.gameObject.AddComponent<SeriesDrag>();
            drag.Row=row.rectTransform;drag.Scroll=scroll;drag.Index=i;drag.Count=items.Count;drag.Pitch=pitch;
            drag.Drop=(from,to)=>{
                var item=items[from];items.RemoveAt(from);items.Insert(to,item);
                redraw(scroll.content.anchoredPosition.y);
            };
            Caption(row.transform,(i+1).ToString("00"),95,0,104,116,42,Yellow);
            return row.transform;
        }
        bool ReadyForReview(){
            var items=working.Missions;
            if(items.Count==0||items.Any(m=>string.IsNullOrWhiteSpace(m.Title))){SeriesNotice("미션을 추가하고 제목을 확인해 주세요");return false;}
            if(items.Any(m=>m.Analysis==null)){SeriesNotice("상대 수구 접촉 파울이 있는 4구 미션을 빼 주세요.");return false;}
            return true;
        }
        void RenameMission(SeriesEntry entry){
            var panel=SeriesPopup("미션 이름 수정",436,out var close);
            var input=GInput("Mission title",panel,58,139,868,92,"미션 제목을 입력해 주세요",40);
            input.textComponent.fontSize=34;input.text=entry.Title;
            SeriesButton(panel,"취소",58,298,418,82,false,close);
            SeriesButton(panel,"적용",508,298,418,82,true,()=>{
                if(string.IsNullOrWhiteSpace(input.text)){SeriesNotice("미션 제목을 입력해 주세요.");return;}
                entry.Title=input.text.Trim();MissionEditor();
            });
        }
        void MissionEditor(){
            SeriesScreen("미션 편집",()=>SeriesNotice("저장하지 않은 변경을 닫을까요?",()=>{
                working=null;BeginEditing();ShowLibrary(true);
            }),3);
            Caption(modal,string.IsNullOrWhiteSpace(working.Title)?"새 시리즈":working.Title,44,143,990,72,31,Sky,true);
            Hit("정보 수정",modal,36,136,1010,84,SeriesDetails);
            EndLabel(modal,"+  미션 추가",1628,143,302,72,30,Sun);
            Hit("+ 미션 추가",modal,1325,136,312,85,SlotSelection);
            var items=working.Missions;
            int first=PageStart(items.Count,6,editPage,p=>{editPage=p;MissionEditor();});
            editPage=first/6;
            Surface(modal,Skin.Panel,44,230,1584,580);
            var scroll=SeriesScroll(46,232,1580,576,576);
            int visible=Mathf.Min(6,items.Count-first);
            void Move(int from,int to){
                var entry=items[from];items.RemoveAt(from);items.Insert(to,entry);
                editPage=to/6;MissionEditor();
            }
            if(items.Count==0)Caption(modal,"미션 추가를 눌러 리플레이를 선택하세요.",50,400,1572,111,35,Ice);
            for(int i=0;i<visible;i++){
                int index=first+i;var m=items[index];
                var row=Surface(scroll.content,Skin.Row,0,i*96,1580,96);
                var tr=row.transform;
                if(i>0)Box("Divider",tr,0,0,1580,2,RuleBlue);
                var grip=Surface(tr,Skin.Grip,0,4,59,88);
                grip.color=Ice;grip.raycastTarget=true;
                var drag=grip.gameObject.AddComponent<SeriesDrag>();
                drag.Row=row.rectTransform;drag.Scroll=scroll;drag.Index=i;drag.Count=visible;drag.Pitch=96;
                drag.Drop=(from,to)=>Move(first+from,first+to);
                Caption(tr,(index+1).ToString("00"),54,0,65,96,30,Sky);
                TablePreview(tr,m.Analysis?.Cover(),136,13,140);
                bool foul=m.Analysis==null;
                Caption(tr,m.Title,306,foul?4:0,828,foul?49:96,33,Color.white,true);
                if(foul)Caption(tr,"4구 파울 · 상대 수구 접촉 · 삭제 후 등록해 주세요",306,50,848,38,25,Coral,true);
                SeriesIcon(tr,Skin.Pencil,1167,34,30,Ice);
                Hit("Rename",tr,290,0,947,96,()=>RenameMission(m));
                void Arrow(int dir,float x){
                    int dest=index+dir;bool active=dest>=0&&dest<items.Count;
                    SeriesIcon(tr,dir<0?Skin.Up:Skin.Down,x+31,30,36,active?Ice:RuleBlue);
                    if(active)Hit(dir<0?"Up":"Down",tr,x,0,97,96,()=>Move(index,dest));
                }
                Arrow(-1,1270);Arrow(1,1368);
                SeriesIcon(tr,Skin.Trash,1507,29,39,Ice);
                Hit("삭제",tr,1471,0,108,96,()=>SeriesNotice("이 미션을 목록에서 뺄까요?",()=>{
                    items.Remove(m);MissionEditor();
                }));
            }
            DraftButton();
            SeriesButton(modal,"시리즈 순서",248,850,246,75,false,()=>ArrangeSeries(true));
            SeriesButton(modal,"등록 검토",1388,850,240,75,true,()=>{if(ReadyForReview())SeriesDetails();});
        }
        void ArrangeSeries(bool duringEdit){
            var list=duringEdit&&customOrder!=null?customOrder.ToList():library.Where(Mine).ToList();
            if(duringEdit){
                list.RemoveAll(s=>s.Id==working.Id);
                int position=(customOrder??library.Where(Mine).ToList()).FindIndex(s=>s.Id==working.Id);
                working.Count=working.Missions.Count;
                list.Insert(position<0?list.Count:position,working);
            }
            void Back(){if(duringEdit)MissionEditor();else ShowLibrary(true);}
            void Render(float offset){
                SeriesScreen("시리즈 순서 편집",Back);
                Caption(modal,"왼쪽 손잡이를 끌어 순서를 바꾸세요.",445,850,782,75,29,Ice);
                var scroll=SeriesScroll(71,172,1530,625,list.Count*126);
                scroll.content.anchoredPosition=Vector2.up*offset;
                for(int i=0;i<list.Count;i++){
                    var s=list[i];var row=SortRow(scroll,list,i,Render);
                    Caption(row,string.IsNullOrWhiteSpace(s.Title)?"새 시리즈":s.Title,242,0,721,116,39,Color.white,true);
                    Caption(row,"미션 "+s.Count+"개",970,0,292,116,32,Ice);
                    Caption(row,s.Public?"공개":"비공개",1280,0,214,116,33,s.Public?Mint:Yellow);
                }
                SeriesButton(modal,duringEdit?"건너뛰기":"취소",70,836,325,86,false,Back);
                SeriesButton(modal,duringEdit?"순서 적용":"순서 저장",1068,836,530,86,true,()=>{
                    if(duringEdit){customOrder=list;MissionEditor();return;}
                    SeriesRequest("순서를 저장하는 중",async ()=>{
                        await GameApiClient.Request<SeriesOrder>(SeriesApi+"/order","POST",new SeriesOrder{Ids=list.Select(s=>s.Id).ToArray()});
                        return ()=>SeriesHub(true);
                    });
                });
            }
            Render(0);
        }
    }
}
