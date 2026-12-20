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
    static UserSeriesValidation(){
        EditorApplication.update+=()=>{
            const string request="Logs/user-series.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
            var old=StageMissions.SelectedCourse;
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
                Show("OpenStageSelection");Capture("menu");
                var series=new MissionSeries{Title="쓰리뱅크",Id=Guid.NewGuid().ToString("N"),Author="플레이어",Public=true};
                typeof(BottomMenuView).GetField("working",flags).SetValue(view,series);
                Show("SeriesDetails",false);Capture("new");
                Click("+   시리즈 만들기");Capture("slots");
                foreach(var file in Directory.EnumerateFiles("Assets/Resources/StageCourses/training","*.bytes").OrderBy(f=>f)){
                    var a=UserMissionReplay.Analyze(File.ReadAllBytes(file),true);
                    if(a.Order.IndexOf('O')<3)continue;
                    series.Missions.Add(new SeriesEntry{Id=Guid.NewGuid().ToString("N"),Title="쓰리뱅크 "+(series.Missions.Count+1),Analysis=a,Data=Convert.ToBase64String(a.Bytes)});
                    if(series.Missions.Count==6)break;
                }
                var encoded=JsonUtility.ToJson(series);
                var sample=series.Missions.First(m=>m.Analysis.Bytes[4]==3).Analysis;
                using(var stream=new MemoryStream()){
                    var offset=sample.Bytes[24]==0?25:57;
                    stream.Write(sample.Bytes,0,offset);
                    ReplayCueSnapshot.Write(new BinaryWriter(stream),StageMissions.CreateCue());
                    stream.Write(sample.Bytes,offset,sample.Bytes.Length-offset);
                    var equipment=stream.ToArray();equipment[4]=6;
                    var converted=UserMissionReplay.Analyze(equipment,true);
                    if(!converted.Bytes.SequenceEqual(sample.Bytes))throw new Exception("Cue snapshot conversion");
                }
                if(encoded.Contains("Analysis")||JsonUtility.FromJson<MissionSeries>(encoded).Missions.Count!=6)
                    throw new Exception("Invalid Unity payload");
                var picked=(System.Collections.IList)typeof(BottomMenuView).GetField("picked",flags).GetValue(view);
                var pick=typeof(BottomMenuView).GetNestedType("Pick",BindingFlags.NonPublic);
                foreach(var entry in series.Missions){
                    var instance=Activator.CreateInstance(pick);
                    pick.GetField("Label").SetValue(instance,"기술연습 "+(picked.Count+1).ToString("00"));
                    pick.GetField("Item").SetValue(instance,entry);
                    picked.Add(instance);
                }
                Show("Results",0);Capture("analysis");
                series.Missions.Clear();Click("6개 미션 추가");Capture("edit");
                var first=series.Missions[0];view.DesignRoot.GetComponentsInChildren<SeriesDrag>().First().Drop(0,2);
                if(series.Missions[2]!=first)throw new Exception("Mission drag");
                var library=(System.Collections.Generic.List<MissionSeries>)typeof(BottomMenuView).GetField("library",flags).GetValue(view);
                library.Add(new MissionSeries{Id=Guid.NewGuid().ToString("N"),Title="뒤돌리기",Count=3,Owner=Assets.Scripts.Exert.BackSys.GameApiClient.UserId});
                Click("시리즈 순서 편집  (선택)");
                view.DesignRoot.GetComponentsInChildren<SeriesDrag>().First().Drop(0,1);Capture("sort");Click("순서 적용");
                var order=(System.Collections.Generic.List<MissionSeries>)typeof(BottomMenuView).GetField("customOrder",flags).GetValue(view);
                if(order[0].Id!=series.Id)throw new Exception("Series drag");
                Click("등록 검토   ›");Capture("review");
                StageMissions.UseSeries(series);Show("OpenStages");Capture("play");
                if(!view.DesignRoot.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.name=="Number"&&t.textInfo.characterCount>=2&&!t.isTextTruncated))
                    throw new Exception("Stage number missing");
                File.WriteAllText("Logs/user-series-result.txt","PASS "+StageMissions.Count);
            } catch(Exception e){File.WriteAllText("Logs/user-series-result.txt",e.ToString());}
            finally{StageMissions.Select(old);EditorSceneManager.ClosePreviewScene(scene);}
        };
    }
}
