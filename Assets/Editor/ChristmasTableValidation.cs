using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Pavilion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ChristmasTableValidation
{
    static ChristmasTableValidation()
    {
        EditorApplication.update+=()=>{
            const string request="Logs/season-preview.request";
            if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            File.Delete(request);
            try { Run(); File.WriteAllText("Logs/season-result.txt","PASS"); }
            catch(Exception ex){File.WriteAllText("Logs/season-result.txt",ex.ToString()); Debug.LogException(ex);}
        };
    }

    [MenuItem("Tools/Magic Online/Preview Christmas tables")]
    public static void Run()
    {
        var s=new BackendChart.Season{Enabled=true,Halls=new[]{3},Snow=true,Lights=true};
        if(s.Applies(true,0)||s.Applies(false,2)||!s.Applies(false,3))throw new Exception("Invalid hall filter");
        s.Practice=s.AllHalls=true;
        foreach(bool practice in new[]{false,true})
        {
            var scene=EditorSceneManager.OpenPreviewScene(practice?PracticeSceneFlow.ScenePath:"Assets/Scenes/Pavilion.unity");
            var prev=RenderTexture.active;
            var rt=new RenderTexture(1920,1080,24);
            try
            {
                var roots=scene.GetRootGameObjects();
                var panel=roots.SelectMany(r=>r.GetComponentsInChildren<RectTransform>(true)).First(t=>t.name=="PnlMatch");
                for(Transform t=panel;t;t=t.parent)t.gameObject.SetActive(true);
                var canvas=panel.GetComponentInParent<Canvas>();
                var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First(c=>c.CompareTag("MainCamera"));
                camera.scene=scene; camera.targetTexture=rt;camera.aspect=16f/9;camera.rect=new Rect(0,0,1,1);
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=.5f;
                var table=roots.SelectMany(r=>r.GetComponentsInChildren<SpriteRenderer>(true)).First(t=>t.name=="TableBg");
                if(!practice)ArenaTableSkins.Apply(table,2,"");
                var original=table.sprite;
                var hud=MatchHudView.Install(panel,practice);
                hud.SetPlayerName(0,"Player 1");hud.SetPlayerName(1,"Player 2");
                ChristmasTable.Install(panel,practice,s);
                Canvas.ForceUpdateCanvases();
                typeof(MatchHudView).GetMethod("RefreshLayout",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);
                Canvas.ForceUpdateCanvases();
                var layer=panel.Find(ChristmasTable.LayerName);
                if(!layer||table.sprite!=original||layer.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget))throw new Exception("Overlay error");
                var cabin=layer.Find("Winter cabin").GetComponent<RawImage>();
                var valley=layer.Find("Winter valley").GetComponent<RawImage>();
                if(cabin.uvRect.xMin<0 || cabin.uvRect.xMax>.5f || valley.uvRect.xMin<.5f || valley.uvRect.xMax>1
                    || !Mathf.Approximately(cabin.uvRect.width,340f/1024) || cabin.uvRect.width!=valley.uvRect.width)
                    throw new Exception("Unexpected 16:9 forest crop");
                if(cabin.rectTransform.anchorMin.x!=0 || valley.rectTransform.anchorMax.x!=1
                    || !Mathf.Approximately(cabin.rectTransform.anchorMax.x,146f/1920)
                    || !Mathf.Approximately(valley.rectTransform.anchorMin.x,1-146f/1920))
                    throw new Exception("Forest must stay inside the table edges");
                if(!cabin.texture || cabin.texture!=valley.texture || cabin.material.shader.name!="MagicCushion/ChristmasForest"
                    || ShaderUtil.ShaderHasError(cabin.material.shader) || !cabin.material.shader.isSupported)
                    throw new Exception("Forest texture or shader unavailable");
                camera.Render(); RenderTexture.active=rt;
                var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                File.WriteAllBytes("Logs/season-"+(practice?"practice":"match")+".png",tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally{RenderTexture.active=prev;EditorSceneManager.ClosePreviewScene(scene);UnityEngine.Object.DestroyImmediate(rt);}
        }
    }
}
