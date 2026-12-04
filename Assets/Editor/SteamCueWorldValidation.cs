using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class SteamCueWorldValidation
{
    const string Folder="Logs/SteamCueWorld/";
    static SteamCueWorldValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        try{File.Delete(Folder+"run.request");}catch(IOException){return;} Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Steam Cue World")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder); var scene=EditorSceneManager.NewPreviewScene(); RenderTexture target=null; Mesh sourceMesh=null; int checks=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try{
            var cameraRoot=new GameObject("Camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraRoot,scene);
            var camera=cameraRoot.GetComponent<Camera>();camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=240;camera.aspect=2;camera.transform.position=new Vector3(0,0,-100);camera.farClipPlane=2000;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.1f,.055f);
            target=new RenderTexture(1400,700,24);camera.targetTexture=target;
            var slider=new GameObject("Slider");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(slider,scene);
            var cue3d=new GameObject("Cue3D");cue3d.transform.SetParent(slider.transform,false);
            var standard=new GameObject("Standard3DCue",typeof(MeshFilter),typeof(MeshRenderer));standard.transform.SetParent(cue3d.transform,false);
            sourceMesh=new Mesh();sourceMesh.vertices=new[]{new Vector3(-.01f,-.01f,0),new Vector3(.01f,.01f,1)};sourceMesh.RecalculateBounds();standard.GetComponent<MeshFilter>().sharedMesh=sourceMesh;
            standard.transform.localScale=Vector3.one*850;standard.transform.localRotation=Quaternion.Euler(0,-90,0);standard.transform.localPosition=new Vector3(425,0,0);
            var random=UnityEngine.Random.state;
            var cue=PremiumCueWorld.Equip(slider.transform,DailyCueArt.Prefix+"SteamLegend");
            Check(cue&&!standard.GetComponent<MeshRenderer>().enabled,"Steam cue equipped through gameplay path");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(cue,camera);
            var material=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(material.shader.name=="MagicCushion/SteamCueWorld"&&!ShaderUtil.ShaderHasError(material.shader),"Gameplay shader compiled");
            Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("Gameplay/PremiumCues/SteamCueUI")),"Shared UI shader still compiled");
            byte[] Render(string file){camera.Render();var old=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+file+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;}
            cue.UpdateGeometry(0);var first=Render("01-match-start");var initial=cue.CaptureReplayState();
            var vertices=cue.transform.Find("IllustratedBody").GetComponent<MeshFilter>().sharedMesh.vertices.ToArray();
            cue.UpdateGeometry(.8f);var later=Render("02-match-moving");var state=cue.CaptureReplayState();
            Check(!first.SequenceEqual(later),"Smoke and wheels animate in match render");
            Check(vertices.SequenceEqual(cue.transform.Find("IllustratedBody").GetComponent<MeshFilter>().sharedMesh.vertices),"Animation does not distort cue geometry");
            Check(random.Equals(UnityEngine.Random.state)&&!cue.GetComponentInChildren<Collider>(),"No physics or random-state changes");
            var art=cue.ReplayArtwork;cue.gameObject.SetActive(false);
            var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,art,state);replay.ApplyReplayState(state);
            Check(state.steam,"Replay records steam skin identity");
            Check(later.SequenceEqual(Render("03-replay")),"Replay frame exactly matches recorded match frame");
            replay.ApplyReplayState(initial);Check(first.SequenceEqual(Render("04-replay-seek")),"Seeking restores initial animation");
            replay.ApplyReplayState(initial);Check(first.SequenceEqual(Render("05-replay-paused")),"Paused replay is stable");
            replay.Remove();cue.gameObject.SetActive(true);
            camera.orthographicSize=105;camera.transform.position=new Vector3(-300,0,-100);
            // Render one complete forward wheel revolution with the production shader.
            // Close-ups expose the fixed hub, eccentric pin, rigid beam and sliding crosshead.
            Directory.CreateDirectory(Folder+"linkage");
            var frames=new System.Collections.Generic.HashSet<string>();
            for(int frame=0;frame<60;frame++)
            {
                cue.UpdateGeometry(frame*(Mathf.PI*2/1.9f)/60);
                var pixels=Render("linkage/frame-"+frame.ToString("D3"));
                frames.Add(Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(pixels)));
            }
            Check(frames.Count==60,"Every frame of the linkage revolution moves");
            cue.gameObject.SetActive(false);
            var ordinary=PremiumCueWorld.Equip(slider.transform,DailyCueArt.Prefix+"AmberNoir");
            Check(ordinary.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial.shader.name=="MagicCushion/PremiumCue","Other cue shader unchanged");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Gameplay equip, shader compilation, animated frames, fixed geometry, unchanged physics/random state, exact replay, seek/pause, other skin isolation.");
        }catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(sourceMesh)UnityEngine.Object.DestroyImmediate(sourceMesh);}
    }
}
