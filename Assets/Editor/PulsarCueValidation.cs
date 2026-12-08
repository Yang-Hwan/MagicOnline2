using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class PulsarCueValidation
{
    const string Folder="Logs/PulsarCue/";
    static PulsarCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Pulsar Tube")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        bool previousAsync=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
        try
        {
            const string key="Gameplay/ShopCues/Pulsar";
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Pulsar through shared match renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var bodyMaterial=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(bodyMaterial.shader.name=="MagicCushion/VioletEnergyWorld"&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),"Pulsar shader compiles");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            Check(bodyMaterial.GetFloat("_PulsarReverse")==1,"Gameplay tip direction matches physical cue");
            const int samples=120;
            var frames=new byte[samples][];float minimum=float.MaxValue;int quietIndex=0;
            for(int i=0;i<samples;i++)
            {
                cue.UpdateGeometry((i+.1f)/60);frames[i]=Render("probe");
                var probe=new Texture2D(2,2);probe.LoadImage(frames[i]);float brightness=0;
                for(int y=340;y<360;y++)for(int x=280;x<432;x++)brightness+=probe.GetPixel(x,y).maxColorComponent;
                if(brightness<minimum){minimum=brightness;quietIndex=i;}UnityEngine.Object.DestroyImmediate(probe);
            }
            var quiet=new Texture2D(2,2);quiet.LoadImage(frames[quietIndex]);
            File.WriteAllBytes(Folder+"02-no-painted-electricity.png",frames[quietIndex]);
            int blueOnly=0,redOnly=0,blueSeen=0,redSeen=0,blueRun=0,redRun=0,maxRun=0,activeIndex=-1;
            bool shaftStable=true;var quietShaft=quiet.GetPixels(650,300,600,100);
            for(int i=0;i<samples;i++)
            {
                var probe=new Texture2D(2,2);probe.LoadImage(frames[i]);int blue=0,red=0;
                for(int y=340;y<360;y++)for(int x=275;x<438;x++)
                {
                    var on=probe.GetPixel(x,y);var off=quiet.GetPixel(x,y);
                    if(on.b-off.b>.07f&&on.b>on.r*1.15f)blue++;
                    if(on.r-off.r>.07f&&on.r>on.b*1.15f)red++;
                }
                bool hasBlue=blue>3,hasRed=red>3;
                if(hasBlue){blueSeen++;blueRun++;}else blueRun=0;
                if(hasRed){redSeen++;redRun++;}else redRun=0;
                maxRun=Math.Max(maxRun,Math.Max(blueRun,redRun));
                if(hasBlue&&!hasRed)blueOnly++;if(hasRed&&!hasBlue)redOnly++;
                if((hasBlue||hasRed)&&activeIndex<0)activeIndex=i;
                shaftStable &= probe.GetPixels(650,300,600,100).SequenceEqual(quietShaft);
                UnityEngine.Object.DestroyImmediate(probe);
            }
            Check(!shaftStable,"Ocean-style flow animates the shaft towards the tip");
            Check(blueSeen>0&&redSeen>0,"Both discharge colors occur");
            Check(blueOnly>0&&redOnly>0,"Each electrode fires at independent times");
            Check(maxRun<=3,"Each color vanishes after at most three 60 Hz frames");
            Check(activeIndex>=0,"Burst visible");
            var active=frames[activeIndex];File.WriteAllBytes(Folder+"01-active.png",active);
            for(int i=0;i<4&&activeIndex+i<samples;i++)File.WriteAllBytes(Folder+"burst-"+i+".png",frames[activeIndex+i]);
            cue.UpdateGeometry((activeIndex+.1f)/60);var state=cue.CaptureReplayState();
            UnityEngine.Object.DestroyImmediate(quiet);
            cue.gameObject.SetActive(false);var root=new GameObject("Replay");root.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(root,cue.ReplayArtwork,state);replay.ApplyReplayState(state);Check(active.SequenceEqual(Render("03-replay")),"Replay retains exact random discharge frame");replay.Remove();cue.gameObject.SetActive(true);
            var uiShader=Resources.Load<Shader>("Gameplay/PremiumCues/VioletEnergyUI");Check(uiShader&&!ShaderUtil.ShaderHasError(uiShader),"Shop tube shader compiles");
            var uiMaterial=new Material(uiShader){mainTexture=cue.ReplayArtwork};CueEnergyPalette.Configure(uiMaterial,PremiumCueStyle.Pulsar);uiMaterial.SetFloat("_VioletTime",.45f);
            Check(uiMaterial.GetFloat("_PulsarReverse")==0,"Shop retains original illustration direction");
            var renderer=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>();renderer.sharedMaterial=uiMaterial;Render("04-shop-direction");renderer.sharedMaterial=bodyMaterial;UnityEngine.Object.DestroyImmediate(uiMaterial);
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Independent random three-frame red/blue bursts, animated shaft, shop orientation and exact replay.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{ShaderUtil.allowAsyncCompilation=previousAsync;if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
