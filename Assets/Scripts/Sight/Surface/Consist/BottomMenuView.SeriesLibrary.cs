using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using UnityEngine;
using Skin=Assets.Scripts.Sight.Surface.Consist.SeriesGraphic.Skin;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        void SeriesHub(bool mine,string message=null){
            StageMissions.ClearSeries();
            SeriesScreen("미션",CloseModal);
            SeriesRequest("시리즈를 불러오는 중",async ()=>{
                var page=await GameApiClient.Request<SeriesPage>(SeriesApi);
                return ()=>{seriesPolicy=page;library=page.Items.ToList();ShowLibrary(mine);if(message!=null)SeriesNotice(message);};
            });
        }
        const int Recommended=0, Popular=1, Latest=2, Official=5;
        int seriesSort;
        void OpenMissions(){
            seriesSort=Recommended;
            publicPage=minePage=0;
            SeriesHub(false);
        }
        static readonly string[] SortTitles={"추천순","인기순","최신순","주간 인기","명예의 전당"};
        int publicPage,minePage;
        static string FinishRate(MissionSeries s)=>s.Players==0?"-":$"{100d*s.Completes/s.Players:0.#}%";
        void ShowLibrary(bool mine){
            SeriesScreen("미션",CloseModal);
            void Tab(string label,float x,float width,int sort){
                bool selected=mine ? sort==-1 : sort==seriesSort || (sort==Recommended && seriesSort is 3 or 4);
                Caption(modal,label,x,22,width,85,35,selected?Sun:Ice);
                if(selected)Box("Selected tab",modal,x+14,122,width-28,7,Sun);
                Hit(label,modal,x,6,width,120,()=>{
                    if(sort<0)minePage=0;
                    else{seriesSort=sort;publicPage=0;}
                    ShowLibrary(sort<0);
                });
            }
            Tab("전체",382,136,Recommended);
            Tab("공식 미션",518,210,Official);
            Tab("인기",728,138,Popular);
            Tab("최신",866,138,Latest);
            Tab("내 시리즈",1004,210,-1);
            LibraryMenu(mine,()=>ShowLibrary(mine));
            if(mine)MySeries(library.Where(Mine).ToList());
            else PublicSeries();
            SeriesButton(modal,"+  새 시리즈",1392,850,236,75,true,()=>{
                working=new MissionSeries{Id=NewIdentity(),Owner=GameApiClient.UserId,Author=nickname?nickname.text:""};
                BeginEditing();SlotSelection();
            });
        }
        void LibraryMenu(bool mine,Action back){
            SeriesIcon(modal,Skin.More,1573,42,46,Ice);
            Hit("More",modal,1540,15,108,98,()=>SeriesMenu(1628,116,new[]{"등급과 보상","차단 관리"},i=>{
                if(i==0)ShowSeriesGuide(mine,false,back);else ShowBlocked(mine,0,back);
            }));
        }
        void PublicSeries(){
            if(seriesSort!=Official){
                Surface(modal,Skin.Blue,1302,27,241,75);
                SeriesIcon(modal,Skin.Sort,1321,48,32,Sky);
                Caption(modal,SortTitles[seriesSort],1357,27,136,75,30,Color.white);
                SeriesIcon(modal,Skin.Down,1498,50,29,Ice);
                Hit("Sort",modal,1302,17,241,95,()=>SeriesMenu(1543,113,SortTitles,i=>{
                    seriesSort=i;publicPage=0;ShowLibrary(false);
                },seriesSort));
            }
            var recent=library.Where(s=>s.Public&&!s.Hidden).OrderByDescending(s=>s.PublishedAt).ThenBy(s=>s.Id);
            var items=(seriesSort switch {
                Official=>recent.Where(s=>s.Official),
                Recommended=>recent.OrderByDescending(s=>s.Votes),
                Popular=>recent.OrderByDescending(s=>s.Players),
                3=>recent.OrderByDescending(s=>s.Weekly),
                4=>recent.Where(s=>s.Rank==5).OrderByDescending(s=>s.Votes),
                _=>recent
            }).ToList();
            int first=PageStart(items.Count,8,publicPage,p=>{publicPage=p;ShowLibrary(false);});
            publicPage=first/8;
            Caption(modal,$"{(seriesSort==Official?"공식 미션":"전체")} {items.Count}개",44,850,370,75,29,Ice,true);
            if(items.Count==0)Caption(modal,seriesSort==Official?"아직 공개된 공식 미션이 없습니다":seriesSort==4?"아직 명예의 전당에 오른 시리즈가 없습니다":"아직 공개된 시리즈가 없습니다",
                60,375,1552,155,38,Ice);
            for(int i=0;i<8&&i+first<items.Count;i++){
                var s=items[first+i];float x=44+i%2*802,y=154+i/2*167;
                var card=Surface(modal,Skin.Panel,x,y,782,150).transform;
                TablePreview(card,s.Cover,16,18,230);
                var title=Caption(card,s.Title,268,11,430,48,34,Color.white,true);
                title.textWrappingMode=TMPro.TextWrappingModes.NoWrap;title.fontSizeMin=28;
                if(s.Official)OfficialBadge(card,268,57);
                Caption(card,$"{s.Author}  ·  미션 {s.Count}개",s.Official?354:268,57,s.Official?394:480,36,26,Ice,true);
                SeriesIcon(card,Skin.Medal,710,19,54,Color.white,s.Rank);
                CardCount(card,Skin.People,s.Players.ToString("N0"),268,103,Color.white);
                CardCount(card,Skin.Vote,s.Votes.ToString("N0"),419,103,Sun);
                CardCount(card,Skin.Target,FinishRate(s),564,103,Sky);
                Hit("Series "+s.Id,card,0,0,782,150,()=>SeriesInfo(s,false));
            }
        }
        void OfficialBadge(Transform parent,float x,float y){
            var badge=Surface(parent,Skin.Gold,x,y,74,36);
            badge.name="Official badge";
            Caption(badge.transform,"공식",0,0,74,36,23,Color.black);
        }
        void CardCount(Transform parent,Skin icon,string value,float x,float y,Color tint){
            SeriesIcon(parent,icon,x,y+1,26,tint);
            Caption(parent,value,x+34,y-5,106,39,26,tint,true);
        }
        void MySeries(List<MissionSeries> items){
            if(items.Count>1)SeriesButton(modal,"순서 편집",1321,27,222,75,false,()=>ArrangeSeries(false));
            SeriesIcon(modal,Skin.Medal,44,160,39,Color.white,seriesPolicy.CreatorRank+1);
            Caption(modal,seriesPolicy.Slots>0?SeriesRules.Creators[seriesPolicy.CreatorRank]:"내 시리즈",94,143,550,72,30,Ice,true);
            string limit=seriesPolicy.Slots>0?$" / {seriesPolicy.Slots}":"";
            int published=items.Count(s=>s.Public);
            EndLabel(modal,seriesPolicy.SlotLimitExempt?$"공개 {published}개 · 한도 없음":$"공개 {published}{limit}개",1628,143,620,72,29,Sun);
            int first=PageStart(items.Count,5,minePage,p=>{minePage=p;ShowLibrary(true);});
            minePage=first/5;
            var panel=SeriesRows();
            if(items.Count==0)Caption(panel,"새 시리즈를 만들어 나만의 미션을 담아 보세요.",50,210,1484,126,36,Ice);
            for(int i=0;i<5&&i+first<items.Count;i++){
                var s=items[first+i];var row=SeriesRow(panel,i,5);
                bool visible=s.Public&&!s.Hidden;
                if(visible)SeriesIcon(row,Skin.Medal,35,24,67,Color.white,s.Rank);
                else SeriesIcon(row,Skin.Lock,44,36,43,Ice);
                if(s.Official)OfficialBadge(row,132,22);
                Caption(row,s.Title,s.Official?218:132,13,s.Official?829:915,53,35,Color.white,true);
                string status=s.Hidden?"공개 제한":s.Public?"공개":"비공개";
                Caption(row,$"{status}  ·  미션 {s.Count}개",132,65,780,38,25,s.Hidden?Coral:Ice,true);
                if(visible){
                    CardCount(row,Skin.People,s.Players.ToString("N0"),1064,43,Color.white);
                    CardCount(row,Skin.Vote,s.Votes.ToString("N0"),1207,43,Sun);
                }
                Hit("Series "+s.Id,row,0,0,1342,115,()=>SeriesInfo(s,true));
                SeriesButton(row,"편집",1354,25,112,66,false,()=>LoadSeries(s,true));
                SeriesIcon(row,Skin.More,1503,40,36,Ice);
                Hit("Options",row,1474,7,105,101,()=>ManageSeries(s));
            }
            Caption(modal,$"총 {items.Count}개",44,850,180,75,29,Ice,true);
            if(File.Exists(DraftPath))SeriesButton(modal,"임시저장 불러오기",226,850,317,75,false,ResumeSeries);
        }
        void ManageSeries(MissionSeries s){
            var box=SeriesPopup("시리즈 관리",463,out var close);
            Caption(box,s.Title,54,107,876,72,32,Ice,true);
            SeriesButton(box,"시리즈 편집",54,206,876,80,false,()=>{close();LoadSeries(s,true);});
            SeriesIcon(box,Skin.Pencil,352,229,34,Ice);
            SeriesButton(box,s.Public?"공개 해제":"정보 수정",54,332,876,80,false,()=>{
                close();
                if(!s.Public){LoadSeries(s,true,true);return;}
                SeriesNotice("비공개로 전환할까요?",()=>SeriesRequest("공개 해제 중",async ()=>{
                    await GameApiClient.Request<SeriesAction>(SeriesApi+"/"+s.Id+"/withdraw","POST",new SeriesAction{Revision=s.Revision});
                    return ()=>SeriesHub(true);
                }));
            });
            SeriesIcon(box,s.Public?Skin.Lock:Skin.Pencil,364,355,34,Ice);
        }
        void SeriesCoverPanel(MissionSeries s,bool review){
            var panel=Surface(modal,Skin.Panel,44,160,778,642).transform;
            SeriesIcon(panel,Skin.Medal,38,40,70,Color.white,s.Rank);
            Caption(panel,s.Title,127,32,610,84,39,Color.white,true);
            TablePreview(panel,s.Cover,39,166,700);
            Caption(panel,review?s.Author:"대표 배치",40,548,425,68,28,Ice,true);
            EndLabel(panel,review?$"추천 {s.Votes:N0}개":$"미션 {s.Count}개",738,548,300,68,29,review?Sun:Sky);
        }
        void SeriesInfo(MissionSeries s,bool mine){
            SeriesScreen("시리즈 상세",()=>ShowLibrary(mine));
            LibraryMenu(mine,()=>SeriesInfo(s,mine));
            SeriesCoverPanel(s,false);
            var stats=Surface(modal,Skin.Panel,850,160,778,642).transform;
            if(s.Official)OfficialBadge(stats,40,41);
            Caption(stats,s.Author,s.Official?126:40,19,s.Official?349:435,80,36,Color.white,true);
            EndLabel(stats,SeriesRules.Creators[s.CreatorRank],737,19,300,80,27,Ice);
            Surface(stats,Skin.Inset,40,112,698,294);
            Box("Rule",stats,388,112,2,294,RuleBlue);Box("Rule",stats,40,258,698,2,RuleBlue);
            void Metric(int i,string label,string value,Color tint){
                float x=40+i%2*349,y=112+i/2*147;
                Caption(stats,label,x,y+18,349,45,27,Ice);Caption(stats,value,x,y+58,349,70,47,tint);
            }
            Metric(0,"도전자",s.Players.ToString("N0"),Color.white);
            Metric(1,"추천",s.Votes.ToString("N0"),Sun);
            Metric(2,"완주율",FinishRate(s),Sky);Metric(3,"최근 7일","+"+s.Weekly.ToString("N0"),Mint);
            SeriesPair(stats,"시리즈 등급",SeriesRules.Grades[s.Rank],422,Sun);
            SeriesPair(stats,"완주한 사람",$"{s.Completes:N0}명",487,Color.white);
            SeriesPair(stats,"내가 도전한 미션",$"{s.Played} / {s.Count}",552,Sky);
            if(Mine(s))SeriesButton(modal,"편집",44,850,181,75,false,()=>LoadSeries(s,true));
            else SeriesButton(modal,"평가 · 신고",44,850,237,75,false,()=>SeriesOptions(s,()=>SeriesInfo(s,mine)));
            SeriesButton(modal,"도전하기",1394,850,234,75,true,()=>LoadSeries(s,false));
        }
        void SeriesPair(Transform parent,string label,string value,float y,Color c){
            Caption(parent,label,40,y,340,64,28,Ice,true);
            EndLabel(parent,value,738,y,352,64,29,c);
        }
        void ShowSeriesGuide(bool mine,bool creators,Action back){
            SeriesScreen("등급과 보상",back);
            Surface(modal,Skin.Inset,44,143,746,76);
            Surface(modal,Skin.Active,51+(creators?367:0),149,364,64);
            for(int i=0;i<2;i++){
                bool author=i==1;string label=author?"제작자 등급":"시리즈 보상";
                Caption(modal,label,51+i*367,143,364,76,31,author==creators?Color.white:Ice);
                Hit(label,modal,51+i*367,143,364,76,()=>ShowSeriesGuide(mine,author,back));
            }
            EndLabel(modal,"내 등급  ·  "+SeriesRules.Creators[seriesPolicy.CreatorRank],1628,143,590,76,29,Sun);
            string[] prizes={"1만 코인","3만 코인","10만 코인","보석 100개","전용 한정 큐"};
            string[] conditions={"기본","브론즈 이상 2개","실버 이상 3개","골드 이상 3개","다이아 이상 3개"};
            var panel=SeriesRows();
            for(int i=0;i<5;i++){
                var row=SeriesRow(panel,i,5);
                SeriesIcon(row,Skin.Medal,35,23,68,Color.white,i+1);
                Caption(row,creators?SeriesRules.Creators[i]:SeriesRules.Grades[i+1],132,0,390,115,34,Color.white,true);
                Caption(row,creators?conditions[i]:$"도전 {SeriesRules.Players[i+1]:N0}명  ·  추천 {SeriesRules.Votes[i+1]}개",
                    500,0,577,115,29,Ice);
                EndLabel(row,creators?$"공개 {SeriesRules.Slots[i]}개":prizes[i],1546,0,401,115,34,Sun);
            }
            Caption(modal,creators?"시리즈별 최고 보상 이력으로 계산해요.":"보상은 연동 계정만 집계하며 등급마다 한 번 지급해요.",44,850,1160,75,28,Ice,true);
            SeriesButton(modal,"기준 보기",1423,850,205,75,false,()=>{
                var layer=Box("Criteria",modal,0,0,Width,Height,new Color(0,0,0,.76f));layer.raycastTarget=true;
                var box=Surface(layer.transform,Skin.Panel,265,151,1142,638).transform;
                Caption(box,"등급 및 보상 기준",60,38,1000,73,43,Color.white,true);
                string[] rules={
                    "표시 등급에는 전체 도전자와 추천 수를 반영합니다.",
                    "보상과 제작자 등급은 간편 로그인 연동 계정만 집계합니다.",
                    "코인과 보석은 보상함에서 30일 안에 받으세요.",
                    "한정 큐는 보유 큐대에 바로 지급됩니다.",
                    "미션을 교체해도 받은 보상은 유지되며 다시 지급되지 않습니다."};
                for(int i=0;i<rules.Length;i++){
                    SeriesIcon(box,Skin.Check,61,151+i*68,31,Sky);
                    Caption(box,rules[i],115,128+i*68,978,74,30,Ice,true);
                }
                SeriesButton(box,"확인",407,515,328,76,true,()=>Dispose(layer.gameObject));
            });
        }
        void SeriesOptions(MissionSeries s,Action back){
            SeriesScreen("평가와 신고",back);
            SeriesCoverPanel(s,true);
            var panel=Surface(modal,Skin.Panel,850,160,778,642).transform;
            Caption(panel,"시리즈 추천",40,24,690,72,39,Color.white,true);
            bool ready=s.Played>=SeriesRules.VoteAfter;
            SeriesPair(panel,$"서로 다른 미션 {SeriesRules.VoteAfter}개 도전",$"{s.Played} / {SeriesRules.VoteAfter}",117,ready?Mint:Ice);
            void Send(string route,SeriesAction action,string message){
                SeriesRequest("요청을 처리하는 중",async ()=>{
                    await GameApiClient.Request<SeriesAction>(SeriesApi+route,"POST",action);
                    return ()=>SeriesHub(false,message);
                });
            }
            SeriesButton(panel,s.Recommended?"추천 취소":"추천하기",40,213,698,79,true,()=>{
                if(!s.Recommended&&!ready){SeriesNotice("서로 다른 미션 3개를 플레이해 주세요.");return;}
                Send("/"+s.Id+"/vote",new SeriesAction{Revision=s.Revision,Value=!s.Recommended},s.Recommended?"추천을 취소했습니다.":"추천했습니다.");
            });
            SeriesIcon(panel,Skin.Vote,271,235,34,Color.black);
            Box("Rule",panel,40,340,698,2,RuleBlue);
            SeriesButton(panel,"시리즈 신고",40,407,698,78,false,()=>{
                var box=SeriesPopup("신고 사유 선택",669,out var close);
                var choices=Node("Reasons",box,54,124,876,394);
                int selection=0;
                void Choose(int n){
                    selection=n;Clear(choices);
                    for(int i=0;i<SeriesRules.Reasons.Length;i++){
                        int index=i;string reason=SeriesRules.Reasons[i];
                        var row=Surface(choices,n==i?Skin.Selected:Skin.Blue,0,i*100,876,81).transform;
                        SeriesIcon(row,n==i?Skin.Check:Skin.Flag,26,22,37,n==i?Sun:Ice);
                        Caption(row,reason,85,0,755,81,31,n==i?Sun:Color.white,true);
                        Hit(reason,row,0,0,876,81,()=>Choose(index));
                    }
                }
                Choose(0);
                SeriesButton(box,"취소",54,547,425,78,false,close);
                SeriesButton(box,"신고",505,547,425,78,true,()=>{
                    close();
                    Send("/"+s.Id+"/report",new SeriesAction{Revision=s.Revision,Reason=SeriesRules.Reasons[selection]},"신고를 접수했습니다.");
                });
            });
            SeriesIcon(panel,Skin.Flag,255,428,34,Ice);
            SeriesButton(panel,"제작자 차단",40,528,698,78,false,()=>SeriesNotice("이 제작자의 모든 공개 시리즈를 숨길까요?",()=>
                Send("/blocks/"+s.Owner,new SeriesAction{Value=true},"제작자의 시리즈를 숨겼습니다.")));
            SeriesIcon(panel,Skin.Block,255,550,33,Ice);
            Caption(modal,"신고는 운영자가 검토합니다.",44,850,1020,75,28,Ice,true);
            SeriesButton(modal,"차단 관리",1412,850,216,75,false,()=>ShowBlocked(false,0,()=>SeriesOptions(s,back)));
        }
        void ShowBlocked(bool mine,int page=0,Action back=null){
            SeriesScreen("차단 관리",back??(()=>ShowLibrary(mine)));
            var blocked=seriesPolicy.Blocked??Array.Empty<SeriesBlock>();
            Caption(modal,$"차단한 제작자 {blocked.Length}명",44,144,720,72,30,Ice,true);
            int first=PageStart(blocked.Length,5,page,p=>ShowBlocked(mine,p,back));
            var panel=SeriesRows();
            if(blocked.Length==0)Caption(panel,"차단한 제작자가 없습니다",24,210,1536,130,35,Ice);
            for(int i=0;i<5&&first+i<blocked.Length;i++){
                var entry=blocked[first+i];var row=SeriesRow(panel,i,5);
                SeriesIcon(row,Skin.Block,36,39,36,Ice);
                Caption(row,entry.Author,94,0,1060,115,35,Color.white,true);
                SeriesButton(row,"차단 해제",1360,24,189,68,false,()=>SeriesRequest("차단 해제 중",async ()=>{
                    await GameApiClient.Request<SeriesAction>(SeriesApi+"/blocks/"+entry.Id,"POST",new SeriesAction());
                    var refreshed=await GameApiClient.Request<SeriesPage>(SeriesApi);
                    return ()=>{
                        seriesPolicy=refreshed;library=refreshed.Items.ToList();ShowBlocked(mine,page,back);
                        var toast=Surface(modal,Skin.Blue,608,714,456,80);
                        Caption(toast.transform,"차단을 해제했어요.",0,0,456,80,29,Color.white);
                        if(Application.isPlaying)Destroy(toast.gameObject,1.6f);
                    };
                }));
            }
            Caption(modal,"차단한 제작자의 시리즈는 목록에서 숨겨집니다.",44,850,570,75,26,Ice,true);
        }
        static SeriesCover StageCover(StageMissions.Mission m){
            float[] Pairs(Vector2[] points){
                var pairs=new float[2*points.Length];
                for(int i=0;i<points.Length;i++){pairs[i*2]=points[i].x;pairs[i*2+1]=points[i].y;}
                return pairs;
            }
            return new SeriesCover{Layout=Pairs(m.layout),Route=Pairs(m.route)};
        }
        void ShowSeriesStages(int page=-1){
            var series=StageMissions.CurrentSeries;
            int next=1,count=StageMissions.Count,done=0;
            for(int id=1;id<=count;id++)if(StageMissions.Best(id)>0)done++;
            while(next<count&&StageMissions.Best(next)>0)next++;
            if(page<0)page=((PracticeSceneFlow.ReturnToPracticeMenu?StageMissions.Current:next)-1)/6;
            SeriesScreen("미션 선택",()=>SeriesHub(Mine(series)));
            if(!Mine(series)&&series.Public)SeriesButton(modal,"평가 · 신고",1381,27,247,75,false,()=>{
                SeriesRequest("도전 기록을 확인하는 중",async ()=>{
                    var data=await GameApiClient.Request<SeriesPage>(SeriesApi);
                    var updated=data.Items.FirstOrDefault(s=>s.Id==series.Id&&s.Revision==series.Revision);
                    if(updated==null)throw new InvalidDataException("시리즈가 변경됐습니다. 목록에서 다시 열어 주세요.");
                    return ()=>{library=data.Items.ToList();seriesPolicy=data;SeriesOptions(updated,()=>ShowSeriesStages(page));};
                });
            });
            Caption(modal,StageMissions.CourseName,44,144,1290,72,32,Sky,true);
            EndLabel(modal,$"미션 {count}개",1628,144,278,72,28,Ice);
            int first=PageStart(count,6,page,p=>ShowSeriesStages(p));
            var panel=SeriesRows();
            for(int i=0;i<6&&first+i<count;i++){
                int id=first+i+1;
                var mission=StageMissions.Get(id);var row=SeriesRow(panel,i);
                int best=StageMissions.Best(id);bool open=StageMissions.Open(id);
                Caption(row,id.ToString("00"),4,0,96,96,30,Sky);
                TablePreview(row,StageCover(mission),106,13,140);
                Caption(row,mission.reference,270,0,1028,96,34,open?Color.white:Ice,true);
                if(best>0){
                    for(int n=0;n<3;n++){
                        int fill=Mathf.Clamp(best-n*2,0,2);
                        var star=Art("Star",row,Resources.Load<Texture2D>("StageMissions/StageListIcons"),1351+n*46,26,45,45);
                        star.uvRect=new Rect(((fill==1?2:1)*512+64)/1536f,1-456/1024f,384/1536f,392/1024f);
                        if(fill==0)star.color=RuleBlue;
                    }
                }else EndLabel(row,open?"미도전":"잠김",1480,0,163,96,27,Ice);
                SeriesIcon(row,open?Skin.Next:Skin.Lock,1514,31,34,Ice);
                if(open)Hit("Mission "+id,row,0,0,1580,96,()=>StageDialog(id));
            }
            Caption(modal,$"완료 {done} / {count}",44,850,425,75,28,Ice,true);
            SeriesButton(modal,done==0?"도전하기":"이어하기",1393,850,235,75,true,()=>StageDialog(next));
        }
        void StageDialog(int id){
            if(!StageMissions.Open(id))return;
            var m=StageMissions.Get(id);
            var box=SeriesPopup(m.reference,773,out var close);
            TablePreview(box,StageCover(m),68,108,848);
            Caption(box,$"{m.balls}구   ·   쿠션 {m.order.Count(c=>c!='O')}회   ·   남은 기회 {StageMissions.Chances-StageMissions.Spent(id)}회",
                55,546,874,75,31,Ice);
            SeriesButton(box,"취소",67,650,403,80,false,close);
            SeriesButton(box,"도전하기",513,650,403,80,true,()=>StageMissions.Enter(id));
        }
    }
}
