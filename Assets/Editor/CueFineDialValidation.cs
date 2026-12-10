using System;
using System.IO;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class CueFineDialValidation
{
    static CueFineDialValidation(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/CueFineDial/run.request"))return;
        File.Delete("Logs/CueFineDial/run.request");
        try{Run();}catch(Exception e){File.WriteAllText("Logs/CueFineDial/error.txt",e.ToString());Debug.LogException(e);}
    }
    static void ValidateViewportPlacement(Action<bool,string> check)
    {
        var scene=EditorSceneManager.NewPreviewScene();
        try
        {
            var host=new GameObject("Dial viewport fixture",typeof(RectTransform),typeof(CanvasRenderer),typeof(CueFineDialGraphic));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host,scene);
            var cameraObject=new GameObject("Camera",typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;
            var handle=new GameObject("Handle").transform;handle.SetParent(host.transform,false);
            var cue=new GameObject("Cue").transform;cue.SetParent(host.transform,false);
            var view=CueFineDial.Install(host.GetComponent<CueFineDialGraphic>(),handle,cue,()=>camera,()=>true);
            var canvas=host.GetComponentInChildren<Canvas>();
            var face=canvas.GetComponentInChildren<CueFineDialGraphic>();
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1000,800),new Vector2Int(2560,1080)})
            {
                var target=new RenderTexture(size.x,size.y,24);
                try
                {
                    camera.targetTexture=target;camera.rect=GameplayViewport.Fit(size.x,size.y);
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                    foreach(float scale in new[]{1f,1.5f})
                    {
                        canvas.scaleFactor=scale;Canvas.ForceUpdateCanvases();view.Advance(0,0,false);Canvas.ForceUpdateCanvases();
                        var expected=CueFineDial.Center(camera.pixelRect);
                        var actual=RectTransformUtility.WorldToScreenPoint(camera,face.rectTransform.position);
                        check(Vector2.Distance(actual,expected)<1,"Dial screen/canvas coordinates agree "+size+" scale "+scale);
                        var corners=new Vector3[4];face.rectTransform.GetWorldCorners(corners);
                        var bottom=camera.WorldToScreenPoint(corners[0]);var top=camera.WorldToScreenPoint(corners[2]);
                        check(bottom.x>=camera.pixelRect.xMin-1&&top.x<=camera.pixelRect.xMax+1&&bottom.y>=camera.pixelRect.yMin-1&&top.y<=camera.pixelRect.yMax+1,"Whole dial inside viewport "+size);
                        check(Mathf.Abs(top.x-bottom.x-CueFineDial.Diameter(camera.pixelRect))<1,"Dial pixel size preserved "+size);
                    }
                }
                finally{camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);}
            }
        }
        finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
    public static void Run()
    {
        int checks=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
        foreach(float angle in new[]{0f,90f,180f,270f,37f})
            foreach(int side in new[]{-1,1})
            {
                Vector2 rotated=Quaternion.Euler(0,0,angle)*new Vector2(side*30,5);
                Check(CueFineDial.SideAt(rotated,angle)==side,"rotating hit half "+angle+" / "+side);
            }
        Check(CueFineDial.SideAt(Vector2.right,180)==-1,"upside-down screen right is local left");
        Check(CueFineDial.SideAt(Vector2.left,180)==1,"upside-down screen left is local right");
        Check(CueFineDial.StepDegrees==.05f,"existing fine step preserved");
        ValidateViewportPlacement(Check);
        var scene=EditorSceneManager.NewPreviewScene();
        try
        {
            var cameraObject=new GameObject("Dial preview camera",typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.GetComponent<Camera>();camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
            camera.orthographic=true;camera.orthographicSize=160;camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.07f,.09f);
            var root=new GameObject("Preview",typeof(RectTransform),typeof(Canvas));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
            for(int i=0;i<4;i++){
                var go=new GameObject("Dial "+i,typeof(RectTransform),typeof(CanvasRenderer),typeof(CueFineDialGraphic));go.transform.SetParent(root.transform,false);
                var face=go.GetComponent<CueFineDialGraphic>();face.rectTransform.sizeDelta=Vector2.one*220;
                face.rectTransform.localPosition=new Vector3((i-1.5f)*250,0,0);face.rectTransform.localRotation=Quaternion.Euler(0,0,i*90);face.SetPressed(i==2?-1:0);
            }
            Canvas.ForceUpdateCanvases();var rt=new RenderTexture(1200,320,24);camera.targetTexture=rt;camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
            var image=new Texture2D(1200,320,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,320),0,0);image.Apply();Directory.CreateDirectory("Logs/CueFineDial");File.WriteAllBytes("Logs/CueFineDial/rotation-preview.png",image.EncodeToPNG());
            RenderTexture.active=previous;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);
            var handle=new GameObject("Legacy handle").transform;handle.SetParent(root.transform,false);
            var cue=new GameObject("Cue direction").transform;cue.SetParent(root.transform,false);cue.rotation=Quaternion.LookRotation(Vector3.up);
            bool allowed=true;
            var view=CueFineDial.Install(root.GetComponentInChildren<CueFineDialGraphic>(),handle,cue,()=>camera,()=>allowed);
            var bounds=camera.pixelRect;float diameter=CueFineDial.Diameter(bounds);
            Vector2 center=CueFineDial.Center(bounds);
            Check(root.GetComponentInChildren<CueFineDialGraphic>().mainTexture is Texture2D art && art.width>1000,"generated artwork loaded");
            foreach(var size in new[]{new Rect(0,0,1368,768),new Rect(0,120,2400,1080),new Rect(0,0,1600,1200)}){
                float d=CueFineDial.Diameter(size);var c=CueFineDial.Center(size);
                Check(Mathf.Abs(d/Mathf.Min(size.height*.19f,size.width*.066f)-1.1f)<.0001f,"ten percent larger");
                Check(Mathf.Abs(c.y-d*.5f-size.yMin-32*size.height/768f)<.001f,"bottom margin matches left control");
                Check(c.x+d*.5f<=size.xMax,"enlarged dial stays on screen");
            }
            var left=center+Vector2.left*diameter*.25f;var right=center+Vector2.right*diameter*.25f;
            Check(CueFineDial.Contains(left),"circular hit target");
            view.BeginPress(left);Check(view.EndPress(left)==0 && view.IsExpanded,"first click expands without rotating");
            view.Advance(Time.unscaledTime,.15f,false);
            view.BeginPress(left);Check(view.EndPress(left)==-1,"one left click");
            view.BeginPress(right);Check(view.EndPress(right)==1,"one right click");
            view.BeginPress(left);view.TrackPress(left+Vector2.up*20);Check(view.EndPress(left)==0,"drag cancels even after returning");
            view.BeginPress(left);allowed=false;Check(view.EndPress(left)==0,"turn change cancels pending click");allowed=true;
            cue.rotation=Quaternion.LookRotation(Vector3.down);
            view.BeginPress(right);Check(view.EndPress(right)==-1,"live rotated screen right clicks left");
            Check(!CueFineDial.Contains(center+Vector2.right*diameter*4),"outside enlarged circular input region");
            view.BeginPress(right);view.CancelPress();Check(view.EndPress(right)==0,"cancelled press cannot rotate");
            var halo=center+Vector2.left*diameter*1.6f;
            Check(CueFineDial.Contains(halo),"invisible halo accepts clicks outside visible enlarged dial");
            view.BeginPress(halo);Check(view.EndPress(halo)==1,"rotated halo uses the dial local half");
            view.Advance(Time.unscaledTime+2.9f,0,false);Check(view.IsExpanded,"remains open before three seconds");
            view.Advance(Time.unscaledTime+4,0,true);Check(view.IsExpanded,"does not close during held click");
            view.Advance(Time.unscaledTime+4,.15f,false);Check(!view.IsExpanded,"three-second idle closes dial");
            view.BeginPress(left);view.EndPress(left);view.Advance(Time.unscaledTime,.15f,false);
            Check(CueFineDial.ConsumeOutsidePointer(center+Vector2.left*diameter*4,true,false)&&!view.IsExpanded,"outside down collapses and consumes gesture");
            Check(CueFineDial.ConsumeOutsidePointer(left,false,false),"outside gesture remains consumed while moving");
            Check(CueFineDial.ConsumeOutsidePointer(left,false,true),"outside release is consumed");
            Check(!CueFineDial.ConsumeOutsidePointer(left,false,false),"next gesture unblocked");
            view.Advance(Time.unscaledTime,.15f,false);view.BeginPress(left);view.EndPress(left);
            allowed=false;view.Advance(Time.unscaledTime,0,false);Check(!view.IsExpanded,"shot or turn change closes immediately");allowed=true;
            UnityEngine.Object.DestroyImmediate(view);
            File.WriteAllText("Logs/CueFineDial/result.json","{\"passed\":true,\"checks\":"+checks+"}");
        }
        finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
