using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class FrostCueValidation
{
    const string Folder="Logs/FrostCue/";
    static FrostCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Frost Cue Effects")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try
        {
            const string key=DailyCueArt.Prefix+"FrostBloom";
            Check(PremiumCueDesign.Style(key)==PremiumCueStyle.Frost,"Frost identity");
            var random=UnityEngine.Random.state;
            var geo=new CueEffectGeometry();geo.Build(PremiumCueStyle.Frost,0,.4f);
            var first=geo.Vertices.ToArray();Check(first.Length>0&&first.Length<2000,"Bounded flowing light and sparkle geometry");
            Check(Enumerable.Range(0,5).Count(i=>geo.Colors.Skip(i*48+24).Take(24).Max(c=>c.a)>.5f)>=3,"Moving mote cores remain visibly opaque, independent of sparkles");

            Check(Enumerable.Range(0,5).All(i=>Mathf.Abs(geo.Vertices[i*48].y)<.00001f),"All five motes travel on the cue centerline");
            geo.Build(PremiumCueStyle.Frost,.6f,.4f);Check(!first.SequenceEqual(geo.Vertices),"Light and sparkles animate");
            geo.BuildFallingFrost(.4f,0);Check(geo.Vertices.Count==324,"Six branched snowflake arms");
            float early=geo.Vertices.Average(p=>p.y);geo.BuildFallingFrost(1.4f,0);
            Check(geo.Vertices.Average(p=>p.y)<early,"Snowflakes drift away");
            Check(geo.Colors.Max(c=>c.a)<.85f,"Snowflakes fade");
            geo.BuildFallingFrost(1.81f,0);Check(geo.Vertices.Count==0,"Snowflakes expire");
            for(int cycle=0;cycle<8;cycle++)
            {
                var starts=Enumerable.Range(0,8).Select(i=>PremiumCueWorld.FallingStart(PremiumCueStyle.Frost,cycle,i)).ToArray();
                Check(starts.Distinct().Count()==8,"Eight distinct releases per flower cycle, twice the flower rate");
                Check(Enumerable.Range(0,4).All(i=>starts[i*2]==PremiumCueWorld.BlossomPetalStart(cycle,i)&&Mathf.Abs(starts[i*2+1]-starts[i*2]-.16f)<.0001f),"Double staggered release schedule");
            }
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Frost through shared match renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var bodyMaterial=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(bodyMaterial.shader.name=="MagicCushion/FrostCueWorld"&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),"Static snowflake cleanup world shader compiled");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.SetCharge(0);cue.UpdateGeometry(.9f);var idle=Render("01-snowflakes");var state=cue.CaptureReplayState();
            Check(state.petals.Length==8,"Eight bounded snowflake snapshots");
            Check(state.petals.Count(p=>p.size>0&&state.time-p.started<1.8f)>=3,"Multiple visible snowflakes");
            cue.UpdateGeometry(1.6f);Check(!idle.SequenceEqual(Render("02-flow-sparkle")),"World effect visibly animates");
            var origin=cue.CaptureReplayState().petals[0].origin;slider.transform.position=new Vector3(0,70,0);cue.UpdateGeometry(1.61f);
            Check(cue.CaptureReplayState().petals[0].origin==origin,"Existing snowflakes detached from cue movement");
            slider.transform.position=Vector3.zero;cue.gameObject.SetActive(false);
            var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,cue.ReplayArtwork,state);replay.ApplyReplayState(state);
            Check(idle.SequenceEqual(Render("03-replay")),"Replay reproduces snowflakes and light exactly");
            replay.ApplyReplayState(state);Check(idle.SequenceEqual(Render("04-paused")),"Paused replay stable");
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
                    var actual=PremiumCueWorld.Equip(actualSlider,key);Check(actual,"Frost equips in "+path);
                    actual.SetCharge(.8f);actual.UpdateGeometry(.3f);actual.Strike();actual.UpdateGeometry(actual.CaptureReplayState().flash+.03f);
                    Check(actual.CaptureReplayState().style==PremiumCueStyle.Frost && actual.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount>100,"Frost effects in "+path);
                    actual.Remove();
                }
                finally{EditorSceneManager.ClosePreviewScene(gameScene);}
            }
            VerifyShop();
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Six-arm snowflakes, double emission rate, flowing light, sparkles, detached origins, replay, shop UI and both gameplay hierarchies. No two-client network session was started.");
            void VerifyShop()
            {
                var shopScene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");RenderTexture shopTarget=null;
                try
                {
                    var roots=shopScene.GetRootGameObjects();
                    var menu=Assets.Scripts.Sight.Surface.Consist.BottomMenuView.Install(roots.SelectMany(r=>r.GetComponentsInChildren<Assets.Scripts.Sight.Surface.Consist.MainSwipe>(true)).Single());
                    menu.transform.parent.gameObject.SetActive(true);
                    var canvas=menu.GetComponentInParent<Canvas>();var shopCamera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();
                    shopCamera.scene=shopScene;shopCamera.enabled=false;shopCamera.rect=new Rect(0,0,1,1);shopCamera.clearFlags=CameraClearFlags.SolidColor;shopCamera.backgroundColor=Color.black;
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=shopCamera;canvas.planeDistance=1;
                    shopTarget=new RenderTexture(1672,941,24);shopCamera.targetTexture=shopTarget;
                    Canvas.ForceUpdateCanvases();menu.Resize();Canvas.ForceUpdateCanvases();
                    const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                    var type=typeof(Assets.Scripts.Sight.Surface.Consist.BottomMenuView);
                    type.GetField("shopFilter",flags).SetValue(menu,2);menu.SelectPage(4);
                    type.GetField("shopProducts",flags).SetValue(menu,new[]{new Assets.Scripts.Exert.BackSys.ShopProductData{Id=99001,Kind="Cue",Name="프로스트 블룸",Visual=key,PriceGem=350,Purchasable=true}});
                    type.GetMethod("DrawShopCards",flags).Invoke(menu,null);
                    var image=menu.GetComponentsInChildren<UnityEngine.UI.RawImage>().First(i=>i.name=="ProductImage");
                    var preview=image.GetComponentInChildren<PremiumCuePreview>();
                    Check(preview&&!preview.raycastTarget,"Shop hooks animation without blocking clicks");
                    Check(preview.material.shader.name=="MagicCushion/PremiumCueUI"&&!ShaderUtil.ShaderHasError(preview.material.shader),"Masked shop shader compiled");
                    Check(image.GetComponent<FrostCuePreviewArtwork>()&&image.material.shader.name=="MagicCushion/FrostCueUI"&&!ShaderUtil.ShaderHasError(image.material.shader),"Static snowflake cleanup UI shader compiled");
                    Check(preview.material.HasProperty("_StencilComp"),"Shop shader supports UI masking");
                    byte[] ShopFrame(float t,string name)
                    {
                        preview.PreviewTime=t;Canvas.ForceUpdateCanvases();menu.Resize();
                        foreach(var scroll in menu.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())scroll.SendMessage("LateUpdate");
                        foreach(var g in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()){g.SetAllDirty();g.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);g.Rebuild(UnityEngine.UI.CanvasUpdate.LatePreRender);}
                        Canvas.ForceUpdateCanvases();shopCamera.Render();var old=RenderTexture.active;RenderTexture.active=shopTarget;
                        var capture=new Texture2D(1672,941,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,1672,941),0,0);capture.Apply();
                        var bytes=capture.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=old;return bytes;
                    }
                    var frame=ShopFrame(.9f,"05-shop-snowflakes");
                    Check(!frame.SequenceEqual(ShopFrame(2.2f,"06-shop-flow")),"Actual shop card visibly animates");
                    var button=menu.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="BuyCue");
                    var events=roots.SelectMany(r=>r.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true)).First();
                    var data=new UnityEngine.EventSystems.PointerEventData(events){position=shopCamera.WorldToScreenPoint(button.transform.TransformPoint(((RectTransform)button.transform).rect.center))};
                    var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(data,hits);
                    Check(hits.Count>0&&UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hits[0].gameObject)==button.gameObject,"Animated shop card purchase remains clickable");
                }
                finally{if(shopTarget)UnityEngine.Object.DestroyImmediate(shopTarget);EditorSceneManager.ClosePreviewScene(shopScene);}
            }
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(source)UnityEngine.Object.DestroyImmediate(source);}
    }
}
