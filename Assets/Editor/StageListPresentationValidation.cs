using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;

// Opt-in preview-scene validation; never changes the user's open scenes or saved progress.
[InitializeOnLoad]
public static class StageListPresentationValidation
{
    static StageListPresentationValidation()
    {
        EditorApplication.update+=()=>{
            const string request="Logs/stage-list.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);Run();
        };
    }
    static void Run()
    {
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
        int checks=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try {
            var roots=scene.GetRootGameObjects();
            var legacy=roots.SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single();
            var view=BottomMenuView.Install(legacy);view.transform.parent.gameObject.SetActive(true);view.SelectPage(1);
            var open=typeof(BottomMenuView).GetMethod("OpenStages",BindingFlags.Instance|BindingFlags.NonPublic);
            StageMissions.Select(StageMissions.Course.Normal);open.Invoke(view,null);
            var modal=view.DesignRoot.Find("StageList");
            File.WriteAllText("Logs/stage-list-tree.txt",string.Join("\n",modal.GetComponentsInChildren<Transform>(true).Select(t=>t.name+" active="+t.gameObject.activeInHierarchy)));

            var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();camera.scene=scene;camera.enabled=false;
            var canvas=view.GetComponentInParent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            foreach(var size in new[]{new Vector2Int(1672,941),new Vector2Int(2340,1080)}) {
                var target=new RenderTexture(size.x,size.y,24);camera.targetTexture=target;
                var previous=RenderTexture.active;
                Texture2D capture=null;
                try {
                    Canvas.ForceUpdateCanvases();view.Resize();Canvas.ForceUpdateCanvases();
                    var listScroll=modal.GetComponentInChildren<ScrollRect>();listScroll.Rebuild(CanvasUpdate.PostLayout);listScroll.horizontalNormalizedPosition=0;listScroll.content.anchoredPosition=Vector2.zero;listScroll.horizontalScrollbar.size=1672/listScroll.content.rect.width;listScroll.horizontalScrollbar.SetValueWithoutNotify(0);listScroll.onValueChanged.Invoke(Vector2.zero);

                    foreach(var graphic in view.GetComponentsInChildren<Graphic>()){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);graphic.Rebuild(CanvasUpdate.LatePreRender);}
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                    capture=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,size.x,size.y),0,0);capture.Apply();
                    File.WriteAllBytes("Logs/stage-list-"+size.x+".png",capture.EncodeToPNG());
                } finally {RenderTexture.active=previous;camera.targetTexture=null;if(capture)UnityEngine.Object.DestroyImmediate(capture);UnityEngine.Object.DestroyImmediate(target);}
            }
            foreach(var course in new[]{StageMissions.Course.Training,StageMissions.Course.Normal}){
                StageMissions.Select(course);open.Invoke(view,null);modal=view.DesignRoot.Find("StageList");
                var scroll=modal.GetComponentInChildren<ScrollRect>();
                scroll.horizontalNormalizedPosition=1;Canvas.ForceUpdateCanvases();scroll.onValueChanged.Invoke(Vector2.right);
                Check(modal.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.name=="Number"&&t.text==StageMissions.Count.ToString("00")),"Last mission reachable: "+course);
                Check(modal.GetComponentsInChildren<Transform>().Count(t=>t.name=="Mission preview")<=8,"Virtualized cards");
                modal.GetComponentsInChildren<Button>().Single(b=>b.name=="Back").onClick.Invoke();
                Check(view.DesignRoot.Find("Stage Course Selection"),"Back to mode choice");
            }
            File.WriteAllText("Logs/stage-list-result.txt","PASS: "+checks+" checks; PC and phone-aspect renders, both catalog ends, virtualized previews and back navigation.");
        } catch(Exception e){File.WriteAllText("Logs/stage-list-result.txt",e.ToString());Debug.LogException(e);}
        finally {EditorSceneManager.ClosePreviewScene(scene);}
    }
}
