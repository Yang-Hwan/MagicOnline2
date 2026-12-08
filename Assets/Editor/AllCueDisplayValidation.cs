using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class AllCueDisplayValidation
{
    const string Folder="Logs/AllCueDisplay/";
    static AllCueDisplayValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate All Cue Displays")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        bool previousAsync=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
        try
        {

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
            var keys=Directory.GetFiles("Assets/Resources/Gameplay/DailyCues20261126","*.png")
                .Concat(Directory.GetFiles("Assets/Resources/Gameplay/ShopCues","*.png"))
                .Concat(Directory.GetFiles("Assets/Resources/Gameplay/ClassicCues20261206","*.png"))
                .Select(p=>p.Replace("\\","/").Replace("Assets/Resources/","").Replace(".png",""))
                .Concat(new[]{"Gameplay/PremiumCues/ThunderGod","Gameplay/PremiumCues/Nebula","Gameplay/PremiumCues/CrimsonFlame"}).OrderBy(k=>k).ToArray();
            foreach(var key in keys){
            string label=key.Substring(key.LastIndexOf('/')+1);
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,key+": equipped");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var bodyMaterial=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(bodyMaterial.shader.isSupported&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),key+": shader supported");
            Check(!standard.GetComponent<MeshRenderer>().enabled,key+": original mesh replaced");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+label+"-"+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.UpdateGeometry(.4f);var active=Render("match");
            var state=cue.CaptureReplayState();cue.gameObject.SetActive(false);
            var root=new GameObject("Replay");root.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(root,cue.ReplayArtwork,state);replay.ApplyReplayState(state);
            Check(active.SequenceEqual(Render("replay")),"Replay preserves body and orientation");
            replay.Remove();cue.Remove();
            }
            standard.GetComponent<MeshRenderer>().enabled=true;
            var doubleTap=DoubleTapCue.Equip(slider.transform);Check(doubleTap!=null,"DoubleTap prefab equips");
            Check(!standard.GetComponent<MeshRenderer>().enabled,"DoubleTap replaces original mesh");
            foreach(var renderer in standard.GetComponentsInChildren<MeshRenderer>())
                foreach(var material in renderer.sharedMaterials)if(material)Check(material.shader.isSupported&&!ShaderUtil.ShaderHasError(material.shader),"DoubleTap shader supported");
            Check(PremiumCueDesign.Style("")==PremiumCueStyle.None,"Basic cue retains original mesh path");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. "+keys.Length+" illustrated cues: equip, render, shader, replay equality. DoubleTap prefab and basic fallback also checked.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{ShaderUtil.allowAsyncCompilation=previousAsync;if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
