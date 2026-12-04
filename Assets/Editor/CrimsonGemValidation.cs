using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class CrimsonGemValidation
{
    const string Folder="Logs/CrimsonGem/";
    static CrimsonGemValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Crimson Gem")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        try
        {
            const string key="Gameplay/PremiumCues/CrimsonFlame";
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Crimson through shared match renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var bodyMaterial=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(bodyMaterial.shader.name=="MagicCushion/VioletEnergyWorld"&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),"Crimson shader compiles");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            bodyMaterial.SetFloat("_VioletTime",.45f);var bright=Render("01-reflection");
            bodyMaterial.SetFloat("_VioletTime",2);var quiet=Render("02-quiet");Check(!bright.SequenceEqual(quiet),"Gem reflection crosses original facets");
            var a=new Texture2D(2,2);a.LoadImage(bright);var b=new Texture2D(2,2);b.LoadImage(quiet);
            Check(a.GetPixels(600,300,650,100).SequenceEqual(b.GetPixels(600,300,650,100)),"Reflection leaves shaft artwork unchanged");
            UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b);
            var effects=cue.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh;
            Check(effects.vertexCount>0,"Body flames and gem glints are present");
            cue.UpdateGeometry(1.2f);var state=cue.CaptureReplayState();var frame=Render("03-composite");
            cue.gameObject.SetActive(false);var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,cue.ReplayArtwork,state);replay.ApplyReplayState(state);Check(frame.SequenceEqual(Render("04-replay")),"Gem and sparkle replay reproduces frame");replay.Remove();
            var ui=Resources.Load<Shader>("Gameplay/PremiumCues/VioletEnergyUI");Check(ui&&!ShaderUtil.ShaderHasError(ui),"Shop reflection shader compiles");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Gem reflection, retained shaft, shared effects, replay and UI shader.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
