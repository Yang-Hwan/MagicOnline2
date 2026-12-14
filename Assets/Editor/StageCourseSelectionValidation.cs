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
public static class StageCourseSelectionValidation
{
    static StageCourseSelectionValidation()
    {
        EditorApplication.update+=()=>{
            const string request="Logs/stage-selection.request";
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
            var open=typeof(BottomMenuView).GetMethod("OpenStageSelection",BindingFlags.Instance|BindingFlags.NonPublic);
            open.Invoke(view,null);
            var modal=view.DesignRoot.Find("Stage Course Selection");
            var art=modal.GetComponentsInChildren<RawImage>().Single();
            Check(art.texture&&art.texture.width==1536&&art.texture.height==1024,"Bundled stage artwork");
            Check(modal.GetComponentsInChildren<Button>().Length==2,"Two mode cards only");
            Check(Mathf.Abs(modal.Find("Shade").GetComponent<Image>().color.a-.9f)<.001f,"90 percent backdrop");
            var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();camera.scene=scene;camera.enabled=false;
            var canvas=view.GetComponentInParent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            foreach(var size in new[]{new Vector2Int(1672,941),new Vector2Int(2340,1080)}) {
                var target=new RenderTexture(size.x,size.y,24);camera.targetTexture=target;
                var previous=RenderTexture.active;
                Texture2D capture=null;
                try {
                    Canvas.ForceUpdateCanvases();view.Resize();Canvas.ForceUpdateCanvases();
                    typeof(ModalBackdrop).GetMethod("Fit",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(modal.Find("Shade").GetComponent<ModalBackdrop>(),null);
                    foreach(var graphic in view.GetComponentsInChildren<Graphic>()){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);graphic.Rebuild(CanvasUpdate.LatePreRender);}
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                    capture=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,size.x,size.y),0,0);capture.Apply();
                    File.WriteAllBytes("Logs/stage-selection-"+size.x+".png",capture.EncodeToPNG());
                } finally {RenderTexture.active=previous;camera.targetTexture=null;if(capture)UnityEngine.Object.DestroyImmediate(capture);UnityEngine.Object.DestroyImmediate(target);}
            }
            // Switching the selected course does not consume an attempt or launch a stage.
            foreach(var name in new[]{"훈련","일반"}) {
                modal.GetComponentsInChildren<Button>().Single(b=>b.name==name).onClick.Invoke();
                Check(view.DesignRoot.Find("StageList")&&StageMissions.CourseName==name,"Mode navigates to its own stages: "+name);
                open.Invoke(view,null);modal=view.DesignRoot.Find("Stage Course Selection");
            }
            var backdrop=modal.Find("Shade").GetComponent<ModalBackdrop>();
            var outside=new UnityEngine.EventSystems.PointerEventData(null){position=new Vector2(-10000,-10000),button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
            backdrop.OnPointerDown(outside);backdrop.OnPointerClick(outside);
            Check(!view.DesignRoot.Find("Stage Course Selection"),"Outside click closes popup");
            File.WriteAllText("Logs/stage-selection-result.txt","PASS: "+checks+" checks; PC and phone-aspect renders, both mode routes, outside dismissal.");
        } catch(Exception e){File.WriteAllText("Logs/stage-selection-result.txt",e.ToString());Debug.LogException(e);}
        finally {EditorSceneManager.ClosePreviewScene(scene);}
    }
}
