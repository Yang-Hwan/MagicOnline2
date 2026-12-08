using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Often;
[InitializeOnLoad]
public static class GameplayViewportValidation
{
    static GameplayViewportValidation(){EditorApplication.update+=()=>{if(!File.Exists("Logs/gameplay-viewport.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/gameplay-viewport.request");Run();};}
    [MenuItem("Tools/Gameplay/Validate 16 by 9 Viewport")]
    public static void Run(){int checks=0;Directory.CreateDirectory("Logs/Viewport");
        void Check(bool v,string message){if(!v)throw new Exception(message);checks++;}
        try{
            foreach(var path in new[]{"Assets/Practice/Scenes/TableSet07.unity","Assets/Scenes/Pavilion.unity"}){
                var scene=EditorSceneManager.OpenPreviewScene(path);
                try{
                    var camera=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First(c=>c.CompareTag("MainCamera"));camera.scene=scene;camera.enabled=false;
                    var go=new GameObject("Viewport validation");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    var viewport=go.AddComponent<GameplayViewport>();viewport.Initialize(camera);
                    var replayHud=new GameObject("Replay HUD fixture",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(replayHud,scene);
                    var replayScaler=replayHud.GetComponent<CanvasScaler>();replayScaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;replayScaler.referenceResolution=new Vector2(1920,1080);replayScaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
                    foreach(var size in new[]{new Vector2Int(2304,1440),new Vector2Int(1920,1080),new Vector2Int(2560,1080),new Vector2Int(2048,1536)}){
                        var target=new RenderTexture(size.x,size.y,24);camera.targetTexture=target;viewport.ApplySize(size.x,size.y);Canvas.ForceUpdateCanvases();
                        // A mobile recording includes its original letterbox rectangle. The
                        // replay camera, HUD and current device's margins must agree after seek.
                        foreach(var recorded in new[]{new Vector2Int(1920,1080),new Vector2Int(2304,1440),new Vector2Int(2560,1080)}){
                            viewport.SetReplayView(recorded.x,recorded.y,GameplayViewport.Fit(recorded.x,recorded.y));
                            viewport.ApplySize(size.x,size.y);Canvas.ForceUpdateCanvases();
                            var replayPixels=camera.pixelRect;
                            Check(Mathf.Abs(replayPixels.width/replayPixels.height-16f/9f)<.001f,"Replay aspect across source/device sizes");
                            foreach(var c in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)).Where(c=>c.isRootCanvas&&c.isActiveAndEnabled&&c.name!="Gameplay black margins"&&c.renderMode!=RenderMode.WorldSpace)){
                                Check(c.worldCamera==camera,"Replay HUD uses replay camera");
                                var corners=new Vector3[4];((RectTransform)c.transform).GetWorldCorners(corners);
                                var bottom=camera.WorldToScreenPoint(corners[0]);var top=camera.WorldToScreenPoint(corners[2]);
                                Check(Mathf.Abs(bottom.y-replayPixels.yMin)<2&&Mathf.Abs(top.y-replayPixels.yMax)<2,"Replay HUD stays inside visible margins");
                            }
                        }
                        viewport.ClearReplayView();viewport.ApplySize(size.x,size.y);Canvas.ForceUpdateCanvases();
                        Check(MatchReplayStateCapture.IsRemovedOverlay("Gameplay black margins"),"Old recording margins are replaced by device margins");
                        var expected=GameplayViewport.Fit(size.x,size.y);var pixels=camera.pixelRect;
                        Check(Mathf.Abs(pixels.width/pixels.height-16f/9f)<.001f,"Camera ratio "+size);
                        Check(Mathf.Abs(pixels.center.x-size.x*.5f)<1&&Mathf.Abs(pixels.center.y-size.y*.5f)<1,"Centered viewport "+size);
                        Check(expected.x>=0&&expected.y>=0&&expected.xMax<=1.001f&&expected.yMax<=1.001f,"No cropping "+size);
                        if(size.x==2304)Check(Mathf.Abs(pixels.y-72)<1&&Mathf.Abs(pixels.height-1296)<1,"Galaxy Tab 72-pixel top/bottom bars");
                        foreach(var canvas in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)).Where(c=>c.name!="Gameplay black margins"&&c.isRootCanvas&&c.renderMode!=RenderMode.WorldSpace)){
                            Check(canvas.renderMode==RenderMode.ScreenSpaceCamera&&canvas.worldCamera==camera,"HUD bound to gameplay camera");
                            if(canvas.isActiveAndEnabled)Check(Mathf.Abs(((RectTransform)canvas.transform).rect.width/((RectTransform)canvas.transform).rect.height-16f/9f)<.01f,"HUD ratio "+size);
                        }
                        var point=camera.ViewportToWorldPoint(new Vector3(.3f,.6f,5));var screen=camera.WorldToScreenPoint(point);var returned=camera.ScreenToWorldPoint(screen);
                        Check(Vector3.Distance(point,returned)<.0001f,"Pointer projection round trip");
                        foreach(var graphic in go.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Graphic>()).Where(g=>g.isActiveAndEnabled)){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);}
                        var previous=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,Color.black);camera.Render();RenderTexture.active=target;
                        var image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();File.WriteAllBytes("Logs/Viewport/"+scene.name+"-"+size.x+"x"+size.y+".png",image.EncodeToPNG());RenderTexture.active=previous;
                        UnityEngine.Object.DestroyImmediate(image);camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);
                    }
                    UnityEngine.Object.DestroyImmediate(go);
                }finally{EditorSceneManager.ClosePreviewScene(scene);}
            }
            File.WriteAllText("Logs/Viewport/result.txt","PASS: "+checks+" checks across practice/multiplayer scenes, tablet/phone/16:9 ratios, HUD and pointer projections");
        }catch(Exception e){File.WriteAllText("Logs/Viewport/result.txt",e.ToString());Debug.LogException(e);}
    }
}
