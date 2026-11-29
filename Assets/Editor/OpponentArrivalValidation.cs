using System;
using System.IO;
using Assets.Scripts.Often;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class OpponentArrivalValidation
{
    static OpponentArrivalValidation()
    {
        EditorApplication.update += () => {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Logs/opponent-arrival.request")) return;
            File.Delete("Logs/opponent-arrival.request"); Run();
        };
    }
    [MenuItem("Tools/Magic Online/Preview Opponent Arrival")]
    public static void Run()
    {
        var scene=EditorSceneManager.NewPreviewScene(); RenderTexture target=null; Texture2D background=null;
        try
        {
            var root=new GameObject("Arrival preview",typeof(RectTransform),typeof(Canvas));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            var camGo=new GameObject("Preview camera",typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo,scene);
            var camera=camGo.GetComponent<Camera>(); camera.scene=scene;camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            target=new RenderTexture(1600,900,24);camera.targetTexture=target;
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();
            var design=new GameObject("Design",typeof(RectTransform)).GetComponent<RectTransform>();design.SetParent(root.transform,false);design.sizeDelta=new Vector2(1600,900);
            background=new Texture2D(2,2);background.LoadImage(File.ReadAllBytes("Logs/BottomMenu/practice-hud-3.png"));
            var bg=new GameObject("Practice screenshot",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();bg.transform.SetParent(design,false);bg.rectTransform.sizeDelta=design.sizeDelta;bg.texture=background;
            var notice=design.gameObject.AddComponent<OpponentArrivalNotice>();notice.Build();
            var content=design.Find("Arrival banner");var group=content.GetComponent<CanvasGroup>();var flare=content.Find("Moving golden light").GetComponent<RectTransform>();
            notice.Present(0,true);if(group.alpha!=0)throw new Exception("Entry must start transparent");float start=flare.anchoredPosition.x;
            notice.Present(.3f,true);if(content.localScale.x<=1)throw new Exception("Missing entrance scale pulse");
            notice.Present(1.32f,true);if(flare.anchoredPosition.x<=start+600)throw new Exception("Light did not travel");
            notice.Present(1.5f,true);if(group.alpha>.001f)throw new Exception("Exit must fade");
            notice.Present(.75f,false);if(!content.Find("Headline").GetComponent<TMP_Text>().text.Contains("나갔습니다"))throw new Exception("Opponent departure text missing");
            notice.Present(.75f,true);
            Canvas.ForceUpdateCanvases();foreach(var t in root.GetComponentsInChildren<TMP_Text>())t.ForceMeshUpdate();
            foreach(var g in root.GetComponentsInChildren<Graphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);}Canvas.ForceUpdateCanvases();camera.Render();
            var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes("Logs/opponent-arrival-preview.png",image.EncodeToPNG());RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);
            File.WriteAllText("Logs/opponent-arrival-result.txt","PASS: entry scale/fade, moving light, 1.5s exit, opponent departure, rendered preview.");
        }
        catch(Exception e){File.WriteAllText("Logs/opponent-arrival-result.txt","FAIL: "+e);Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);if(background)UnityEngine.Object.DestroyImmediate(background);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
