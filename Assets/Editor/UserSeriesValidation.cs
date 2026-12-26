using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Sight.Surface.Consist;

[InitializeOnLoad]
public static class UserSeriesValidation
{
    internal static void LoadTestSeries(){
        var series=new MissionSeries{Title="테스트",Id="editor",Owner="fixture"};
        foreach(int balls in new[]{3,4}){
            var replay=UserMissionReplay.Analyze(File.ReadAllBytes($"Server/GameApi.Tests/Fixtures/shot{balls}.bytes"),true);
            series.Missions.Add(new SeriesEntry{Id=balls.ToString(),Title="미션",Analysis=replay});
        }
        StageMissions.UseSeries(series);
    }
    static UserSeriesValidation(){
        EditorApplication.update+=()=>{
            const string request="Logs/user-series.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
            try {
                var roots=scene.GetRootGameObjects();
                var view=BottomMenuView.Install(roots.SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single());
                view.transform.parent.gameObject.SetActive(true);view.SelectPage(1);
                var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();
                camera.scene=scene;camera.enabled=false;
                var canvas=view.GetComponentInParent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                void Capture(string name){
                    var target=new RenderTexture(1672,941,24);camera.targetTexture=target;
                    var previous=RenderTexture.active;Texture2D shot=null;
                    try {
                        Canvas.ForceUpdateCanvases();view.Resize();Canvas.ForceUpdateCanvases();
                        foreach(var g in view.GetComponentsInChildren<Graphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);g.Rebuild(CanvasUpdate.LatePreRender);}
                        Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                        shot=new Texture2D(1672,941,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,1672,941),0,0);shot.Apply();
                        File.WriteAllBytes("Logs/user-series-"+name+".png",shot.EncodeToPNG());
                    }finally{RenderTexture.active=previous;camera.targetTexture=null;if(shot)UnityEngine.Object.DestroyImmediate(shot);UnityEngine.Object.DestroyImmediate(target);}
                }
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                void Show(string method,params object[] args)=>typeof(BottomMenuView).GetMethod(method,flags).Invoke(view,args);
                void Click(string name)=>view.DesignRoot.GetComponentsInChildren<Button>().First(b=>b.name==name).onClick.Invoke();
                Capture("menu");
                object Field(string name)=>typeof(BottomMenuView).GetField(name,flags).GetValue(view);
                int Count(string prefix)=>view.DesignRoot.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith(prefix,StringComparison.Ordinal));
                void Check(bool ok,string label){if(!ok)throw new Exception(label);}
                var series=new MissionSeries{Title="나의 첫 쓰리뱅크",Id=Guid.NewGuid().ToString("N"),Author="고릴라",Public=true};
                typeof(BottomMenuView).GetField("working",flags).SetValue(view,series);
                typeof(BottomMenuView).GetField("seriesPolicy",flags).SetValue(view,new SeriesPage{
                    Linked=true,Games=25,CreatorRank=1,Slots=SeriesRules.Slots[1],Coins=100000,
                    Blocked=new[]{new SeriesBlock{Author="큐초보"},new SeriesBlock{Author="막강당구"}}});
                string[] titles={"긴 쿠션부터 공략","두께 조절 연습","코너로 돌아오기","짧은 각 만들기","절반 두께로 밀기","얇게 스쳐 맞히기"};
                var covers=(System.Collections.Generic.Dictionary<string,SeriesCover>)Field("slotCovers");
                var shots=new System.Collections.Generic.List<UserMissionReplay>();
                var readSlot=typeof(BottomMenuView).GetMethod("ReadSlotCover",BindingFlags.NonPublic|BindingFlags.Static);
                UserMissionReplay Sample(int balls){
                    var file=$"Server/GameApi.Tests/Fixtures/shot{balls}.bytes";
                    var replay=UserMissionReplay.Analyze(File.ReadAllBytes(file),true);
                    var preview=(SeriesCover)readSlot.Invoke(null,new object[]{file});
                    Check(preview.Layout.SequenceEqual(replay.Cover().Layout)&&preview.Route.SequenceEqual(replay.Cover().Route),"Card geometry");
                    return replay;
                }
                var three=Sample(3);
                var four=Sample(4);
                for(int i=0;i<18;i++){
                    var a=i==3||i==5||i==9||i==15?four:three;
                    var cover=a.Cover();
                    shots.Add(a);
                    covers[Path.Combine("Preview",$"slot{shots.Count:00}.bin")]=cover;
                    if(shots.Count<=6)series.Missions.Add(new SeriesEntry{Id=Guid.NewGuid().ToString("N"),Title=titles[shots.Count-1],Analysis=a,Data=Convert.ToBase64String(a.Bytes)});
                }
                Check(shots.Count==18,"Missing replay sources");
                covers[Path.Combine("Preview","slot19.bin")]=shots[3].Cover();
                Show("SlotGrid","Preview","개별 리플레이",30,(Action)(()=>{}));
                Check(Count("Slot ")==18,"18 slots");
                for(int n=1;n<=7;n++)Click("Slot "+n);
                Capture("slots");Click("Next");
                Check(Count("Slot ")==1,"Empty slots must not be selectable");
                Click("Slot 19");Click("Previous");
                var selection=(System.Collections.IList)Field("picked");
                Check(selection.Count==8,"Selection across replay pages");
                Click("Slot 2");Check(selection.Count==7,"Deselect after navigating");
                Click("선택 해제");Check(selection.Count==0,"Clear selection across pages");
                var encoded=JsonUtility.ToJson(series);
                var sample=series.Missions.First(m=>m.Analysis.Bytes[4]==3).Analysis;
                using(var stream=new MemoryStream()){
                    var offset=sample.Bytes[24]==0?25:57;
                    stream.Write(sample.Bytes,0,offset);
                    ReplayCueSnapshot.Write(new BinaryWriter(stream),StageMissions.CreateCue());
                    stream.Write(sample.Bytes,offset,sample.Bytes.Length-offset);
                    var equipment=stream.ToArray();equipment[4]=6;
                    var converted=UserMissionReplay.Analyze(equipment,true);
                    Check(UserMissionReplay.Preview(equipment).Layout.SequenceEqual(sample.Cover().Layout),"v6 cover");
                    if(!converted.Bytes.SequenceEqual(sample.Bytes))throw new Exception("Cue snapshot conversion");
                }
                if(encoded.Contains("Analysis")||JsonUtility.FromJson<MissionSeries>(encoded).Missions.Count!=6)
                    throw new Exception("Invalid Unity payload");
                // Exercise the exact JsonUtility request body, separately from draft serialization.
                var payload=typeof(BottomMenuView).GetMethod("SeriesPayload",BindingFlags.NonPublic|BindingFlags.Static);
                var sampleWrite=new MissionSeries{Id=Guid.NewGuid().ToString("N"),Title="기본형",Missions=series.Missions.Take(5).ToList(),
                    Cover=shots[0].Cover(),Votes=17,Recommended=true,ConfirmFee=SeriesRules.Fee};
                string EncodeWrite()=>JsonUtility.ToJson(payload.Invoke(null,new object[]{sampleWrite}));
                var privateJson=EncodeWrite();
                var sent=JsonUtility.FromJson<MissionSeries>(privateJson);
                Check(sent.Missions.Count==5&&sent.Missions[0].Data==sampleWrite.Missions[0].Data&&sent.Title==sampleWrite.Title&&
                    sent.Id==sampleWrite.Id&&!sent.Public&&!new[]{"Cover","Author","Votes","Recommended","Confirm","Analysis"}.Any(privateJson.Contains),
                    "Private series must contain only write fields");
                sampleWrite.Revision=1;sampleWrite.OrderIds=new[]{sampleWrite.Id};sampleWrite.ConfirmReset=true;
                var reset=JsonUtility.FromJson<MissionSeries>(EncodeWrite());
                Check(reset.Revision==1&&reset.OrderIds.Single()==sampleWrite.Id&&reset.ConfirmReset&&reset.ConfirmFee==0,"Private reset consent");
                sampleWrite.Public=true;sampleWrite.ConfirmReset=false;
                var publish=JsonUtility.FromJson<MissionSeries>(EncodeWrite());
                Check(publish.Public&&publish.ConfirmFee==SeriesRules.Fee&&!publish.ConfirmReset&&publish.Missions.Count==5,"Public fee consent");
                // Only generated fixture data, never a player's local draft.
                File.WriteAllText("Logs/user-series-private.json",privateJson);
                var picked=(System.Collections.IList)typeof(BottomMenuView).GetField("picked",flags).GetValue(view);
                var pick=typeof(BottomMenuView).GetNestedType("Pick",BindingFlags.NonPublic);
                foreach(var entry in series.Missions){
                    var instance=Activator.CreateInstance(pick);
                    pick.GetField("Label").SetValue(instance,"기술연습 "+(picked.Count+1).ToString("00"));
                    pick.GetField("Item").SetValue(instance,entry);
                    picked.Add(instance);
                }
                var error=Activator.CreateInstance(pick);
                pick.GetField("Label").SetValue(error,"안쪽으로 돌려치기");
                pick.GetField("Error").SetValue(error,"상대 수구 접촉");
                pick.GetField("Cover").SetValue(error,shots[9].Cover());
                picked.Insert(3,error);
                Show("Results",0);Capture("analysis");Click("Preview");Capture("demo");Click("닫기");
                series.Missions.Clear();Click("6개 추가");Capture("edit");
                Check(series.Missions.Count==6,"Foul included");
                Click("Rename");Capture("rename");Click("취소");
                var first=series.Missions[0];view.DesignRoot.GetComponentsInChildren<SeriesDrag>().First().Drop(0,2);
                Check(series.Missions[2]==first,"Mission drag");
                series.Missions.Add(new SeriesEntry{Id=Guid.NewGuid().ToString("N"),Title="페이지 경계",Analysis=shots[7]});
                Show("MissionEditor");
                view.DesignRoot.GetComponentsInChildren<Button>().Last(b=>b.name=="Down").onClick.Invoke();
                Check(series.Missions[5].Title=="페이지 경계"&&Count("Up")==1,"Cross page");
                Click("Up");series.Missions.RemoveAt(6);
                var library=(System.Collections.Generic.List<MissionSeries>)Field("library");
                library.Add(new MissionSeries{Id=Guid.NewGuid().ToString("N"),Title="옆돌리기 집중 연습",Count=10,Public=true,Rank=3,
                    Votes=48,Players=162,Cover=shots[8].Cover(),Owner=Assets.Scripts.Exert.BackSys.GameApiClient.UserId});
                Click("시리즈 순서");view.DesignRoot.GetComponentsInChildren<SeriesDrag>().First().Drop(0,1);
                Capture("sort");Click("순서 적용");
                var order=(System.Collections.Generic.List<MissionSeries>)Field("customOrder");
                Check(order[0].Id==series.Id,"Series drag");
                Click("등록 검토");Capture("review");Click("비공개");Check(!series.Public,"Private toggle");Click("공개");
                Click("공개 등록");Capture("fee");Click("취소");Check(series.ConfirmFee==0,"Fee cancellation");
                series.Official=true;series.Owner=Guid.NewGuid().ToString();series.Count=6;series.Votes=427;series.Players=1284;
                series.Rank=SeriesRules.Grade(series.Players,series.Votes);series.Played=3;series.Completes=462;
                series.CreatorRank=4;series.Weekly=83;series.Cover=series.Missions[0].Analysis.Cover();
                StageMissions.UseSeries(series);Show("ShowSeriesStages",-1);Capture("play");
                Check(Count("Mission ")==1,"Locked mission");Click("Mission 1");Capture("challenge");Click("취소");
                StageMissions.ClearSeries();
                library.Add(series);
                string[] names={"길게 치는 뒤돌리기","초보 탈출 옆돌리기","한 끗 차이, 4구","코너를 노려라","실전 앞돌리기","무회전의 비밀","얇게 맞히는 4구","대회전 모음","장단장 연습","공개 시리즈의 아주 긴 제목을 카드에서 표시하는 방법을 확인합니다"};
                string[] authors={"초크한스푼","쿠션장인","하이런","파란나비","차분한큐","동그니","정타왕"};
                for(int i=0;i<14;i++){
                    int players=628-i*54,votes=231-i*29;
                    if(i>=7){players=55;votes=18;}
                    if(i==10){players=321;votes=104;}
                    library.Add(new MissionSeries{Id=Guid.NewGuid().ToString("N"),Title=i==10?"비껴치기 모음":names[i%10],Count=5+i,Public=i<11,Official=i%3==0,PublishedAt=i+1,
                        Owner=i>=10?Assets.Scripts.Exert.BackSys.GameApiClient.UserId:Guid.NewGuid().ToString(),Author=authors[i%7],
                        Players=players,Votes=votes,Completes=players/(i%3+2),Rank=SeriesRules.Grade(players,votes),Cover=shots[i==10?13:i+3].Cover()});
                }
                Show("ShowLibrary",true);Capture("mine");Click("Options");Capture("manage");Click("Close dialog");
                Click("전체");Capture("library");Check(Count("Series ")==8,"8 cards");
                Click("Next");Check(Count("Series ")==5,"Last page");Capture("last");Click("Previous");
                Click("공식 미션");Capture("official");Check(Count("Series ")==5,"Official public only");
                Check(view.DesignRoot.GetComponentsInChildren<SeriesGraphic>().Count(x=>x.name=="Official badge")==5,"Official badges");
                Click("인기");Check(Count("Series ")==8,"Popular tab");
                Click("최신");Check(view.DesignRoot.GetComponentsInChildren<Button>().First(x=>x.name.StartsWith("Series ")).name=="Series "+library.Single(x=>x.PublishedAt==11).Id,"Latest tab");
                Click("전체");
                Click("Sort");Capture("dropdown");Click("인기순");Check(Count("Series ")==8,"Popularity");Click("Sort");Click("명예의 전당");Check(Count("Series ")==1,"Hall filter");
                Click("Series "+series.Id);Capture("detail");Click("평가 · 신고");Capture("vote");
                Click("시리즈 신고");Click("미션 오류");Capture("report");Click("취소");Click("차단 관리");Capture("blocked");
                Show("ShowLibrary",false);Click("More");Click("등급과 보상");Capture("guide");
                Click("제작자 등급");Capture("creator");Click("기준 보기");Capture("criteria");
                File.WriteAllText("Logs/user-series-result.txt","PASS 8 cards, 18 replay previews, selection, analysis, drag, paging, review, stage locks, filters, community");
            } catch(Exception e){File.WriteAllText("Logs/user-series-result.txt",e.ToString());}
            finally{StageMissions.ClearSeries();EditorSceneManager.ClosePreviewScene(scene);}
        };
    }
}
