using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys.ChartData;
using Assets.Scripts.Sight.Surface.Consist;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[InitializeOnLoad]
public static class ArenaEntrancePreview
{
    static ArenaEntrancePreview(){EditorApplication.update+=()=>{
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Logs/arena-entrance.request"))return;
        File.Delete("Logs/arena-entrance.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Preview Arena Entrances")]
    public static void Run()
    {
        var scene=default(UnityEngine.SceneManagement.Scene);var saved=BackendChart.skillMatchData;
        try {
            var names=new[]{"동네 당구장","캐롬 클럽","네온 아레나","골드 라운지","마스터 홀"};
            BackendChart.skillMatchData=Enumerable.Range(0,5).Select(i=>new SkillMatchData{HallIdx=901+i,HallName=names[i],ArenaTier=i,MatchBall=3,TargetHit=10,MatchTotMin=20,PrizeCoin=1000,MaxCoin=long.MaxValue}).ToList();
            scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
            var roots=scene.GetRootGameObjects();var main=roots.SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single();
            var view=BottomMenuView.Install(main);for(var t=view.transform;t;t=t.parent)t.gameObject.SetActive(true);
            var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();camera.scene=scene;camera.enabled=false;
            var canvas=view.GetComponentInParent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Directory.CreateDirectory("Logs/ArenaEntrances");
            for(int variant=0;variant<2;variant++)
            for(int i=0;i<5;i++) {
                foreach(var hall in BackendChart.skillMatchData)hall.ArenaImage=variant==0?null:$"/arena-images/{hall.ArenaTier}-2.png";
                typeof(BottomMenuView).GetField("selectedHall",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,i);view.SelectPage(2);
                var rt=new RenderTexture(1672,941,24);camera.targetTexture=rt;
                Canvas.ForceUpdateCanvases();view.Resize();Canvas.ForceUpdateCanvases();
                foreach(var text in view.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                foreach(var graphic in view.GetComponentsInChildren<Graphic>()){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);}
                Canvas.ForceUpdateCanvases();camera.Render();
                foreach(var t in view.GetComponentsInChildren<TMP_Text>().Where(t=>t.name=="ArenaTier" || t.name.StartsWith("Value") || t.name=="ArenaTitle"))
                    if(t.isTextOverflowing)throw new Exception("Text overflow: "+t.name);
                if(view.GetComponentsInChildren<RawImage>().Where(g=>g.name=="Arena Entrance").Any(g=>!g.texture))throw new Exception("Missing entrance artwork");
                if(view.GetComponentsInChildren<RawImage>().Count(g=>g.name=="Entry Artwork")!=1)throw new Exception("Only the centred entry button should be visible");
                if(view.GetComponentsInChildren<RawImage>().Where(g=>g.name=="Arena Entrance").Any(g=>!g.GetComponentInParent<Mask>()))throw new Exception("Missing rounded entrance mask");
                foreach(var selected in view.GetComponentsInChildren<Image>().Where(g=>g.name=="Selected Sign")) {
                    var normal=selected.transform.parent.Find("Blue Sign").GetComponent<Image>();
                    if(selected.sprite!=normal.sprite || selected.rectTransform.rect!=normal.rectTransform.rect)
                        throw new Exception("Selected frame must share the exact base outline");
                }
                var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1672,941,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1672,941),0,0);image.Apply();
                File.WriteAllBytes("Logs/ArenaEntrances/"+(variant==0?"tier-":"alternate-")+i+".png",image.EncodeToPNG());RenderTexture.active=old;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);
            }
            File.WriteAllText("Logs/ArenaEntrances/result.txt","PASS: five tiers rendered, card information fits, default textures present.");
        }catch(Exception e){File.WriteAllText("Logs/arena-entrance-error.txt",e.ToString());Debug.LogException(e);}
        finally{BackendChart.skillMatchData=saved;if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);}
    }
}
