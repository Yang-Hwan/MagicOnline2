using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class AbyssCueValidation
{
    const string Folder="Logs/AbyssCue/";
    static AbyssCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Abyss Cutout")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        try
        {
            const string key=DailyCueArt.Prefix+"AbyssalSoul";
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Tiger through shared match renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var bodyMaterial=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(bodyMaterial.shader.name=="MagicCushion/VioletEnergyWorld"&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),"Abyss shader compiles");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            camera.backgroundColor=Color.clear;
            Texture2D Read(byte[] bytes){var result=new Texture2D(2,2);result.LoadImage(bytes);return result;}
            Color Sample(Texture2D image,float x,float y){return image.GetPixel(Mathf.RoundToInt(105+1190*x),Mathf.RoundToInt(350+(y-.5f)*1190*cue.ReplayArtwork.height/cue.ReplayArtwork.width));}
            // Capture layers independently, then check the compositing order against the real pixels.
            bodyMaterial.SetFloat("_AbyssLayer",1);cue.UpdateGeometry(.3f);var artBytes=Render("01-cutout");var art=Read(artBytes);
            bodyMaterial.SetFloat("_AbyssLayer",2);var fire=Read(Render("02-rear-fire"));
            bodyMaterial.SetFloat("_AbyssShortFlame",0);var longOnlyBytes=Render("02-long-only");var longOnly=Read(longOnlyBytes);
            bodyMaterial.SetFloat("_AbyssShortFlame",1);
            Check(!longOnlyBytes.SequenceEqual(Render("02-with-short-fire")),"Additional short broad flames are visible");
            Check(Enumerable.Range(0,50).All(j=>Sample(fire,.29f,.25f+j*.01f)==Sample(longOnly,.29f,.25f+j*.01f)),"Existing long flame tips remain unchanged");
            UnityEngine.Object.DestroyImmediate(longOnly);
            Check(Sample(fire,.073f,.5f).g>.2f&&Sample(fire,.369f,.5f).g>.2f,"Eyes and gem ignite at cue thickness centre");
            Check(Sample(fire,.374f,.5f).g>.04f,"Rounded ignition continues across root instead of a half-plane cut");
            Check(Sample(fire,.405f,.5f).maxColorComponent<.02f,"Flames do not travel towards the tip");
            float RootWidth(float x){float sum=0;for(int j=0;j<80;j++)sum+=Sample(fire,x,.1f+j*.01f).g;return sum;}
            Check(RootWidth(.36f)>RootWidth(.285f),"Broad ignition narrows and fades towards handle");
            bodyMaterial.SetFloat("_AbyssLayer",0);var composed=Read(Render("03-composite"));
            Check(Sample(art,.337f,.416f).maxColorComponent<.1f,"Dark hole between lower skeletal fingers is transparent");
            Check(Sample(art,.369f,.5f).g>.25f,"Central green gem retained");
            int covered=0,holes=0;
            for(int y=270;y<430;y++)for(int x=105;x<590;x++)
            {
                var a=art.GetPixel(x,y);var f=fire.GetPixel(x,y);var c=composed.GetPixel(x,y);
                if(a.maxColorComponent>.2f&&f.g>.25f&&Mathf.Abs(a.r-c.r)+Mathf.Abs(a.g-c.g)+Mathf.Abs(a.b-c.b)<.06f)covered++;
                if(a.maxColorComponent<.02f&&f.g>.12f&&c.g>.12f)holes++;
            }
            Check(covered>30,"Opaque bone and metal cover the rear fire");Check(holes>30,"Rear fire is visible through transparent negative spaces");
            var state=cue.CaptureReplayState();var frame=Render("04-idle");cue.UpdateGeometry(.7f);Check(!frame.SequenceEqual(Render("05-moving")),"Flames animate");
            cue.gameObject.SetActive(false);var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,cue.ReplayArtwork,state);replay.ApplyReplayState(state);Check(frame.SequenceEqual(Render("06-replay")),"Replay retains rear fire and cutout");replay.Remove();cue.gameObject.SetActive(true);
            camera.backgroundColor=new Color(.04f,.22f,.08f);Render("07-green-table");
            camera.backgroundColor=new Color(.65f,.65f,.65f);Render("08-light-background");
            var uiShader=Resources.Load<Shader>("Gameplay/PremiumCues/VioletEnergyUI");Check(uiShader&&!ShaderUtil.ShaderHasError(uiShader),"Shared shop UI shader compiles");
            UnityEngine.Object.DestroyImmediate(art);UnityEngine.Object.DestroyImmediate(fire);UnityEngine.Object.DestroyImmediate(composed);
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Rear fire, opaque ornament foreground, transparent finger gaps, retained gem, animated composite, replay and UI shader.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
