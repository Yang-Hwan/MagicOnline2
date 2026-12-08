using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class HuntsmanCueValidation
{
    const string Folder="Logs/HuntsmanCue/";
    static HuntsmanCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Huntsman Display")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        bool previousAsync=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
        try
        {
            const string key="Gameplay/ShopCues/Huntsman";
            var cameraNode=new GameObject("Camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraNode,scene);
            var camera=cameraNode.GetComponent<Camera>();camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=250;camera.aspect=2;camera.transform.position=new Vector3(0,0,-100);camera.farClipPlane=2000;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.09f,.055f);
            target=new RenderTexture(1400,700,24);camera.targetTexture=target;
            var slider=new GameObject("CueSlider");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(slider,scene);
            var cue3d=new GameObject("Cue3D");cue3d.transform.SetParent(slider.transform,false);
            var standard=new GameObject("Standard3DCue",typeof(MeshFilter),typeof(MeshRenderer));standard.transform.SetParent(cue3d.transform,false);
            source=new Mesh();source.vertices=new[]{new Vector3(-.01f,-.01f,0),new Vector3(.01f,.01f,1)};source.RecalculateBounds();standard.GetComponent<MeshFilter>().sharedMesh=source;
            standard.transform.localScale=Vector3.one*850;standard.transform.localRotation=Quaternion.Euler(0,-90,0);standard.transform.localPosition=new Vector3(425,0,0);
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Huntsman through shared match renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var bodyMaterial=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(bodyMaterial.shader.name=="MagicCushion/PremiumCue"&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),"Illustrated shader compiles");
            Check(!standard.GetComponent<MeshRenderer>().enabled,"Original mesh replaced");
            Check(cue.ReplayArtwork.width>cue.ReplayArtwork.height*8,"Transparent margins cropped");
            Check(cue.transform.Find("IllustratedBody").GetComponent<MeshFilter>().sharedMesh.uv[0].x==1,"Butt faces the grip, tip faces the ball");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.UpdateGeometry(.4f);var active=Render("01-huntsman-match");
            var state=cue.CaptureReplayState();cue.gameObject.SetActive(false);
            var root=new GameObject("Replay");root.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(root,cue.ReplayArtwork,state);replay.ApplyReplayState(state);
            Check(active.SequenceEqual(Render("02-huntsman-replay")),"Replay preserves body and orientation");
            replay.Remove();cue.gameObject.SetActive(true);
            Check(PremiumCueDesign.Style("Gameplay/ShopCues/Pulsar")==PremiumCueStyle.Pulsar,"Pulsar special style preserved");
            Check(PremiumCueDesign.Style("Gameplay/ShopCues/Inferno")==PremiumCueStyle.Inferno,"Inferno special style preserved");
            Check(PremiumCueDesign.Style("Gameplay/ShopCues/Seraphim")==PremiumCueStyle.Illustrated,"Legacy shop cues use complete artwork");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Huntsman illustrated match rendering, cropped artwork, physical tip direction, replay equivalence and existing cue styles.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{ShaderUtil.allowAsyncCompilation=previousAsync;if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
