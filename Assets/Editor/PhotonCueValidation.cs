using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PhotonCueValidation
{
    const string Folder="Logs/PhotonCue/";
    static PhotonCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Photon Cue Effects")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try
        {
            const string key=DailyCueArt.Prefix+"PhotonEdge";
            Check(PremiumCueDesign.Style(key)==PremiumCueStyle.Photon,"Photon identity");
            Check(PremiumCueDesign.Style(DailyCueArt.Prefix+"SteamLegend")==PremiumCueStyle.Illustrated,"Steam skin unchanged");
            var random=UnityEngine.Random.state;
            var geo=new CueEffectGeometry();geo.Build(PremiumCueStyle.Photon,0,.3f);
            var a=geo.Vertices.ToArray();Check(a.Length>50&&a.Length<2000,"Bounded idle geometry");
            Check(a.All(p=>p.x>.3f&&p.x<1.01f&&Mathf.Abs(p.y)<.025f),"Glow stays close to blade");
            geo.Build(PremiumCueStyle.Photon,.4f,.3f);Check(!a.SequenceEqual(geo.Vertices),"Light packets move");
            var low=geo.Colors.Sum(c=>c.a);geo.Build(PremiumCueStyle.Photon,.4f,1);
            Check(geo.Colors.Sum(c=>c.a)>low,"Charge increases light intensity");
            geo.BuildPhotonStrike(.05f,.9f,false);Check(geo.Vertices.Count>0,"Stroke afterimage");
            geo.BuildPhotonStrike(.05f,.9f,true);Check(geo.Vertices.Count>0,"Contact flash");
            geo.BuildPhotonStrike(.23f,.9f,true);Check(geo.Vertices.Count==0,"Contact flash expires");
            geo.BuildPhotonStrike(-.1f,.9f,false);Check(geo.Vertices.Count==0,"No flash before impact");
            Check(random.Equals(UnityEngine.Random.state),"Effects preserve physics random state");
            var surface=PremiumCueWorld.SurfaceContact(Vector3.zero,Vector3.forward,Vector3.zero,.03f);
            Check(Vector3.Distance(surface,new Vector3(0,0,-.03f))<.00001f,"Flash at cue-ball surface");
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Photon through shared match renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var material=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(material.shader.name=="MagicCushion/PhotonCueWorld"&&!ShaderUtil.ShaderHasError(material.shader),"Photon shader compiled");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.SetCharge(0);cue.UpdateGeometry(0);var idle=Render("01-idle");var idleState=cue.CaptureReplayState();
            cue.SetCharge(1);cue.UpdateGeometry(.4f);var charged=Render("02-charged");
            Check(!idle.SequenceEqual(charged)&&material.GetFloat("_Charge")==1,"Charged frame visibly differs");
            cue.Strike(new Vector3(425,0,0));var strike=cue.CaptureReplayState();cue.UpdateGeometry(strike.flash+.04f);var impact=Render("03-impact");
            var impactState=cue.CaptureReplayState();
            Check(Vector3.Distance(impactState.strikeContact,new Vector3(425,0,0))<.001f,"Contact recorded independently of cue transform");
            slider.transform.position=new Vector3(0,70,0);cue.UpdateGeometry(strike.flash+.07f);Render("04-moving-afterimage");
            Check(cue.CaptureReplayState().strikeContact==impactState.strikeContact,"Moving cue does not drag contact flash");
            slider.transform.position=Vector3.zero;cue.gameObject.SetActive(false);
            var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,cue.ReplayArtwork,impactState);replay.ApplyReplayState(impactState);
            Check(impact.SequenceEqual(Render("05-replay-impact")),"Replay restores exact impact frame");
            replay.ApplyReplayState(idleState);Check(idle.SequenceEqual(Render("06-replay-seek")),"Replay seek clears future impact");
            replay.ApplyReplayState(idleState);Check(idle.SequenceEqual(Render("07-replay-paused")),"Paused replay stable");
            Check(!cue.GetComponentInChildren<Collider>()&&random.Equals(UnityEngine.Random.state),"No physics or random changes");
            replay.Remove();cue.Remove();
            foreach(var path in new[]{"Assets/Practice/Scenes/TableSet07.unity","Assets/Scenes/Pavilion.unity"})
            {
                var gameScene=EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots=gameScene.GetRootGameObjects();
                    Transform actualSlider=path.Contains("Practice")?
                        roots.SelectMany(r=>r.GetComponentsInChildren<Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.ShotCtrl>(true)).Single().cueSlider:
                        roots.SelectMany(r=>r.GetComponentsInChildren<Assets.Scripts.Sight.Vital.Pavilion.ShotCtrl>(true)).Single().cueSlider;
                    // Multiplayer assigns this field in Awake after network initialization.
                    if(!actualSlider)actualSlider=roots.Single(r=>r.name=="Table").transform.Find("CuePivot/CueVertical/CueDisplacement/CueSlider");
                    var actual=PremiumCueWorld.Equip(actualSlider,key);Check(actual,"Photon equips in "+path);
                    actual.SetCharge(.8f);actual.UpdateGeometry(.3f);actual.Strike();actual.UpdateGeometry(actual.CaptureReplayState().flash+.03f);
                    Check(actual.CaptureReplayState().style==PremiumCueStyle.Photon && actual.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount>100,"Photon effects in "+path);
                    actual.Remove();
                }
                finally{EditorSceneManager.ClosePreviewScene(gameScene);}
            }
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Blade glow, charge/light flow, short afterimage, anchored contact flash, bounded geometry, shaders, both gameplay scene hierarchies, deterministic replay seek/pause and physics isolation. No two-client network session was started.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
