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
        List<MissionSeries> library=new List<MissionSeries>();
        List<MissionSeries> customOrder;
        static readonly Color Ice=new Color(.52f,.87f,1);
        static readonly Color Mint=new Color(.34f,1,.64f);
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
            Caption(frame.transform,title,12,0,w-24,h,Mathf.Min(h*.47f,41),primary?Color.black:Color.white);
            Hit(title,parent,x,y,w,h,()=>run());
        }
        void SeriesScreen(string title,Action back,string sub=""){
            CloseModal();modal=Node("User Missions",design,0,0,Width,Height);
            Box("Backdrop",modal,0,0,Width,Height,Color.black).raycastTarget=true;
            Art("Stage background",modal,Resources.Load<Texture2D>("StageMissions/StageListBackground"),0,0,Width,Height);
            Box("Footer",modal,0,816,Width,125,new Color(.012f,.042f,.11f,.98f));
            Box("Rule",modal,0,816,Width,2,Ice);
            Caption(modal,title,196,22,920,100,62,Color.white,true).fontStyle|=FontStyles.Italic;
            Caption(modal,string.IsNullOrEmpty(sub)?"스테이지":sub,1270,47,327,71,32,Yellow);
            if(back!=null)Hit("Back",modal,28,16,156,128,()=>back());
        }
        ScrollRect SeriesScroll(float x,float y,float w,float h,float height){
            var view=Node("Scroll",modal,x,y,w,h);
            view.gameObject.AddComponent<RectMask2D>();view.gameObject.AddComponent<Image>().color=Color.clear;
            var scroll=view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view;scroll.content=Node("Items",view,0,0,w,Mathf.Max(height,h));
            scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=54;
            return scroll;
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
                if(this&&screen&&screen==modal)SeriesNotice(ex is GameApiException e && e.Status==409?
                    "시리즈가 변경됐습니다. 목록에서 다시 열어 주세요.":
                    ex is InvalidDataException?ex.Message:"요청을 완료하지 못했습니다. 연결을 확인해 주세요.");
                Debug.LogWarning("Series "+ex.GetType().Name);
            }finally{if(wait)Dispose(wait.gameObject);}
        }
        void SeriesHub(bool mine){
            SeriesScreen("유저 미션",OpenStageSelection);
            SeriesRequest("시리즈를 불러오는 중",async ()=>{
                var page=await GameApiClient.Request<SeriesPage>(SeriesApi);
                return ()=>{library=page.Items.ToList();ShowLibrary(mine);};
            });
        }
        void ShowLibrary(bool mine){
            SeriesScreen("유저 미션",OpenStageSelection);
            SeriesButton(modal,"공개 시리즈",70,160,350,78,!mine,()=>ShowLibrary(false));
            SeriesButton(modal,"내 시리즈",436,160,350,78,mine,()=>ShowLibrary(true));
            var items=library.Where(s=>mine?Mine(s):s.Public).ToList();
            if(mine&&items.Count>1)SeriesButton(modal,"순서 편집",1280,160,320,78,false,()=>ArrangeSeries(false));
            var scroll=SeriesScroll(70,258,1532,542,items.Count*132);
            if(items.Count==0)Caption(modal,"아직 등록된 시리즈가 없습니다",80,400,1512,150,41,Ice);
            if(File.Exists(DraftPath))SeriesButton(modal,"임시저장 불러오기",70,836,520,86,false,ResumeSeries);
            for(int i=0;i<items.Count;i++){
                var s=items[i];var row=Surface(scroll.content,Skin.Panel,0,i*132,1532,120).transform;
                Caption(row,(i+1).ToString("00"),10,0,116,120,42,Yellow);
                Caption(row,s.Title,145,6,720,65,40,Color.white,true);
                Caption(row,s.Author+"    ·    미션 "+s.Count+"개    ·    "+(s.Public?"공개":"비공개"),145,67,730,40,26,Ice,true);
                Hit("Play",row,0,0,910,120,()=>LoadSeries(s,false));
                if(mine)SeriesButton(row,"편집",965,19,240,82,false,()=>LoadSeries(s,true));
                SeriesButton(row,"도전하기",1222,19,285,82,true,()=>LoadSeries(s,false));
            }
            SeriesButton(modal,"+   새 시리즈 만들기",1060,836,540,86,true,()=>{
                working=new MissionSeries{Id=NewIdentity(),Owner=GameApiClient.UserId,Author=nickname?nickname.text:""};
                picked.Clear();customOrder=null;folderIndex=0;slotPage=0;SeriesDetails();
            });
        }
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
        void ResumeSeries(){
            string file=DraftPath;
            SeriesRequest("임시저장을 불러오는 중",async ()=>{
                var data=JsonUtility.FromJson<MissionSeries>(File.ReadAllText(file));
                if(!Mine(data))throw new InvalidDataException("계정을 확인해 주세요");
                await Task.Run(()=>{foreach(var m in data.Missions)m.Analysis=UserMissionReplay.Analyze(Convert.FromBase64String(m.Data));});
                return ()=>{
                    working=data;customOrder=null;picked.Clear();folderIndex=0;slotPage=0;
                    if(data.OrderIds!=null&&data.OrderIds.Length>0){
                        customOrder=library.Where(s=>Mine(s)&&s.Id!=data.Id).Append(data)
                            .OrderBy(s=>Array.IndexOf(data.OrderIds,s.Id)<0?int.MaxValue:Array.IndexOf(data.OrderIds,s.Id)).ToList();
                    }
                    MissionEditor();
                };
            });
        }
        void LoadSeries(MissionSeries s,bool edit){
            SeriesRequest("미션을 준비하는 중",async ()=>{
                var data=await GameApiClient.Request<MissionSeries>(SeriesApi+"/"+s.Id,timeoutSeconds:45);
                await Task.Run(()=>{foreach(var m in data.Missions)m.Analysis=UserMissionReplay.Analyze(Convert.FromBase64String(m.Data));});
                return ()=>{
                    if(edit){working=data;picked.Clear();customOrder=null;folderIndex=0;slotPage=0;MissionEditor();}
                    else{StageMissions.UseSeries(data);OpenStages();}
                };
            });
        }
        SeriesGraphic TablePreview(Transform parent,UserMissionReplay a,float x,float y,float width){
            var g=Surface(parent,Skin.Felt,x,y,760,372);
            g.rectTransform.localScale=Vector3.one*(width/760f);
            g.Shot=a;
            g.Balls=new RectTransform[a?.Balls??3];
            for(int i=0;i<g.Balls.Length;i++){
                var b=Art("Ball",g.transform,Resources.Load<Texture2D>("StageMissions/StageListIcons"),0,0,40,40);
                b.uvRect=new Rect((Mathf.Min(i,2)*512+64)/1536f,1-968/1024f,384/1536f,392/1024f);
                b.rectTransform.pivot=Vector2.one*.5f;g.Balls[i]=b.rectTransform;
                b.rectTransform.anchoredPosition=new Vector2(155+i*210,i==1?-102:-244);
            }
            if(a!=null)g.PositionBalls(0);
            return g;
        }
        void SeriesDetails(bool review=false){
            bool has=working.Missions.Count>0;
            void Back(){if(has)MissionEditor();else ShowLibrary(true);}
            SeriesScreen(review?"시리즈 등록 검토":has?"시리즈 정보 수정":"새 시리즈 만들기",Back,"유저 미션");
            Surface(modal,Skin.Panel,70,185,728,570);
            Surface(modal,Skin.Panel,825,185,770,570);
            TablePreview(modal,working.Missions.FirstOrDefault()?.Analysis,105,227,658);
            var cover=Caption(modal,working.Title.Length==0?"시리즈 제목":working.Title,110,570,650,86,52,Yellow);
            Caption(modal,working.Author+"     ·     미션 "+working.Missions.Count+"개",113,657,643,60,30,Ice);
            Caption(modal,"시리즈 제목",875,222,580,60,34,Ice,true);
            var input=GInput("Series title",modal,875,295,670,88,"제목을 입력해 주세요",40);
            input.textComponent.fontSize=36;input.text=working.Title;
            input.onValueChanged.AddListener(v=>{working.Title=v;cover.text=v;});
            Caption(modal,"공개 설정",875,417,590,60,34,Ice,true);
            void Visibility(bool show){working.Public=show;SeriesDetails(review);}
            SeriesButton(modal,"공개",875,490,323,86,working.Public,()=>Visibility(true));
            SeriesButton(modal,"비공개",1220,490,325,86,!working.Public,()=>Visibility(false));
            Caption(modal,working.Public?"모든 플레이어가 도전할 수 있어요":"내 시리즈에서 나만 볼 수 있어요",875,594,675,60,30,Color.white,true);
            if(review)Caption(modal,"검증 완료    "+working.Missions.Count+" / "+working.Missions.Count,875,664,670,60,34,Mint,true);
            SeriesButton(modal,"이전",70,836,270,86,false,Back);
            SeriesButton(modal,review?(working.Public?"시리즈 공개 등록":"비공개 저장"):has?"수정 완료":"+   시리즈 만들기",1050,836,548,86,true,()=>{
                working.Title=input.text.Trim();
                if(working.Title.Length==0){SeriesNotice("시리즈 제목을 입력해 주세요");return;}
                if(review)SubmitSeries();else if(has)MissionEditor();else SlotSelection();
            });
        }
        void SubmitSeries(){
            if(working.Missions.Count==0||string.IsNullOrWhiteSpace(working.Title)){SeriesNotice("제목과 미션을 확인해 주세요");return;}
            working.OrderIds=customOrder?.Select(s=>s.Id).ToArray()??Array.Empty<string>();
            SeriesRequest("시리즈를 등록하는 중",async ()=>{
                await GameApiClient.Request<MissionSeries>(SeriesApi,"POST",working,timeoutSeconds:60);
                return ()=>{
                    try{
                        if(File.Exists(DraftPath)&&JsonUtility.FromJson<MissionSeries>(File.ReadAllText(DraftPath)).Id==working.Id)
                            File.Delete(DraftPath);
                    }catch(IOException){Debug.LogWarning("시리즈 임시 파일을 정리할 수 없습니다");}
                    working=null;customOrder=null;picked.Clear();SeriesHub(true);
                };
            });
        }

        sealed class Pick {
            public string Path,Label,Error;
            public SeriesEntry Item;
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
            if(Path.GetFileName(path)=="stage-reference")return "스테이지 참고용";
            var file=Path.Combine(path,"name.txt");
            return File.Exists(file)?File.ReadAllText(file).Trim():"개별 리플레이";
        }
        void SlotSelection(){
            var folders=Folders();folderIndex=Mathf.Clamp(folderIndex,0,folders.Count-1);
            var path=folders[folderIndex];int total=Path.GetFileName(path)=="stage-reference"?100:30;
            SeriesScreen("리플레이 선택",()=>{if(working.Missions.Count==0)SeriesDetails();else MissionEditor();},working.Title);
            SeriesButton(modal,FolderName(path)+"     ▼",80,181,640,85,false,()=>{
                SeriesScreen("폴더 선택",SlotSelection);
                var scroll=SeriesScroll(120,182,1432,615,folders.Count*98);
                for(int i=0;i<folders.Count;i++){
                    int k=i;SeriesButton(scroll.content,FolderName(folders[i]),0,i*98,1430,88,k==folderIndex,()=>{
                        folderIndex=k;slotPage=0;SlotSelection();
                    });
                }
            });
            Caption(modal,"다중 선택",1280,181,290,85,35,Yellow);
            Surface(modal,Skin.Check,1270,198,50,50).color=Yellow;
            if(total>30)SeriesButton(modal,(slotPage+1)+" / 4    ›",750,181,230,85,false,()=>{slotPage=(slotPage+1)%4;SlotSelection();});
            Surface(modal,Skin.Panel,68,293,1536,483);
            for(int i=0;i<30&&i+30*slotPage<total;i++){
                int n=i+30*slotPage+1;
                var file=Path.Combine(path,$"slot{n:00}.bin");
                var found=picked.Find(p=>p.Path==file);
                bool exists=File.Exists(file);
                float x=96+i%10*149,y=321+i/10*144;
                var cell=Surface(modal,found!=null?Skin.Gold:exists?Skin.Blue:Skin.Panel,x,y,136,132);
                Caption(cell.transform,n.ToString("00"),5,9,126,114,52,found!=null?Color.black:exists?Color.white:new Color(.27f,.4f,.55f));
                if(found!=null)Surface(cell.transform,Skin.Check,96,4,34,34).color=Color.black;
                if(exists)Hit("Slot "+n,modal,x,y,136,132,()=>{
                    if(found!=null)picked.Remove(found);
                    else picked.Add(new Pick{Path=file,Label=FolderName(path)+"  "+n.ToString("00")});
                    SlotSelection();
                });
            }
            Caption(modal,picked.Count+"개 선택",70,835,300,86,41,Yellow,true);
            SeriesButton(modal,"선택 해제",700,836,325,86,false,()=>{picked.Clear();SlotSelection();});
            SeriesButton(modal,"미션 분석하기   ›",1050,836,548,86,true,AnalyzePicked);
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
            Results(Mathf.Max(0,picked.FindIndex(p=>p.Item!=null)));
        }
        static string RouteText(UserMissionReplay a){
            int i=0;
            return string.Join(" → ",StageMissions.RequiredOrder(a.Order).Select(c=>c=='L'?"왼쪽":c=='R'?"오른쪽":c=='T'?"위":c=='B'?"아래":a.Objects[i++]==a.Objects[0]?"적구1":"적구2"));
        }
        void Results(int focus){
            SeriesScreen("자동 분석 결과",SlotSelection,working.Title);
            int valid=picked.Count(p=>p.Item!=null);
            Caption(modal,$"득점 확인    {valid} / {picked.Count}",75,162,450,77,37,Mint,true);
            Box("Track",modal,529,188,1060,23,new Color(.04f,.15f,.19f));
            Box("Progress",modal,529,188,1060f*valid/picked.Count,23,Mint);
            var list=SeriesScroll(70,257,620,525,picked.Count*106);
            for(int i=0;i<picked.Count;i++){
                int k=i;var p=picked[i];
                var row=Surface(list.content,i==focus?Skin.Selected:Skin.Panel,0,i*106,620,98).transform;
                Caption(row,p.Label,24,4,566,47,32,Color.white,true);
                Caption(row,p.Error??"득점 확인",24,51,554,39,25,p.Item!=null?Mint:new Color(1,.5f,.43f),true);
                if(p.Item!=null)Surface(row,Skin.Check,540,24,58,50).color=Mint;
                Hit("Preview",row,0,0,620,98,()=>Results(k));
            }
            list.content.anchoredPosition=Vector2.up*Mathf.Clamp((focus-2)*106,0,Mathf.Max(0,picked.Count*106-525));
            Surface(modal,Skin.Panel,718,257,880,525);
            var a=picked[focus].Item?.Analysis;
            if(a!=null){
                var table=TablePreview(modal,a,781,275,750);
                int banks=a.Order.IndexOf('O');
                string type=banks>=3?"쓰리뱅크":banks==2?"투뱅크":banks==1?"원뱅크":"일반";
                Caption(modal,a.Balls+"구   ·   "+type,761,657,496,46,32,Yellow,true);
                Caption(modal,RouteText(a),761,710,790,57,30,Color.white,true);
                SeriesButton(modal,"시범보기",1290,649,268,61,false,table.Play);
            }else Caption(modal,picked[focus].Error,760,448,790,110,39,Color.white);
            SeriesButton(modal,"다시 선택",70,836,320,86,false,SlotSelection);
            if(valid>0)SeriesButton(modal,valid+"개 미션 추가",1040,836,558,86,true,()=>{
                working.Missions.AddRange(picked.Where(p=>p.Item!=null).Select(p=>p.Item));
                picked.Clear();MissionEditor();
            });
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
        void MissionEditor(float offset=0){
            SeriesScreen("미션 순서 편집",()=>SeriesNotice("저장하지 않은 변경을 닫을까요?",()=>ShowLibrary(true)),working.Missions.Count+"개 미션");
            Caption(modal,working.Title,77,158,670,88,42,Yellow,true);
            SeriesButton(modal,"정보 수정",773,158,241,79,false,()=>SeriesDetails());
            SeriesButton(modal,"+ 미션 추가",1256,158,340,79,false,SlotSelection);
            var items=working.Missions;
            var scroll=SeriesScroll(71,258,1530,543,items.Count*126);
            scroll.content.anchoredPosition=Vector2.up*Mathf.Clamp(offset,0,Mathf.Max(0,items.Count*126-543));
            for(int i=0;i<items.Count;i++){
                var m=items[i];var row=SortRow(scroll,items,i,MissionEditor);
                TablePreview(row,m.Analysis,220,10,194);
                var input=GInput("Mission title",row,448,10,808,58,"미션 제목",40);
                input.textComponent.fontSize=31;input.text=m.Title;input.onValueChanged.AddListener(v=>m.Title=v);
                Caption(row,RouteText(m.Analysis),462,70,804,40,24,Ice,true);
                SeriesButton(row,"삭제",1305,22,200,73,false,()=>SeriesNotice("이 미션을 목록에서 뺄까요?",()=>{
                    items.Remove(m);MissionEditor(scroll.content.anchoredPosition.y);
                }));
            }
            SeriesButton(modal,"임시저장",70,836,318,86,false,()=>{
                if(File.Exists(DraftPath))SeriesNotice("이 기기의 이전 임시저장을 교체할까요?",SaveDraft);
                else SaveDraft();
            });
            SeriesButton(modal,"시리즈 순서 편집  (선택)",435,836,565,86,false,()=>ArrangeSeries(true));
            SeriesButton(modal,"등록 검토   ›",1113,836,485,86,true,()=>{
                if(items.Count==0||items.Any(m=>string.IsNullOrWhiteSpace(m.Title))){SeriesNotice("미션을 추가하고 제목을 확인해 주세요");return;}
                SeriesDetails(true);
            });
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
                SeriesScreen("내 시리즈 순서 편집",Back,duringEdit?"선택 단계":"내 시리즈");
                var scroll=SeriesScroll(71,172,1530,625,list.Count*126);
                scroll.content.anchoredPosition=Vector2.up*offset;
                for(int i=0;i<list.Count;i++){
                    var s=list[i];var row=SortRow(scroll,list,i,Render);
                    Caption(row,s.Title,242,0,721,116,39,Color.white,true);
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
