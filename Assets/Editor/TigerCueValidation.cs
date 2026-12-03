using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class TigerCueValidation
{
    const string Folder="Logs/TigerCue/";
    static TigerCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Tiger Cue Animation")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try
        {
            const string key=DailyCueArt.Prefix+"GoldenTiger";
            Check(PremiumCueDesign.Style(key)==PremiumCueStyle.Tiger,"Tiger identity");
            var random=UnityEngine.Random.state;
            var geo=new CueEffectGeometry();geo.Build(PremiumCueStyle.Tiger,0,.4f);
            Check(geo.Vertices.Count==0,"No unrelated particles added to Tiger");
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
            Check(bodyMaterial.shader.name=="MagicCushion/TigerCueWorld"&&!ShaderUtil.ShaderHasError(bodyMaterial.shader),"Original Tiger artwork renderer retained");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.SetCharge(0);cue.UpdateGeometry(.9f);
            Check(bodyMaterial.GetFloat("_ZTest")==8&&bodyMaterial.renderQueue==2990,"Cue artwork ignores ball depth and draws before UI");
            var baseline=Render("layer-baseline");
            var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(blocker,scene);
            blocker.transform.position=new Vector3(0,0,-10);blocker.transform.localScale=new Vector3(1000,500,1);
            var blockerMaterial=new Material(Shader.Find("Unlit/Color"));blockerMaterial.color=Color.magenta;blocker.GetComponent<Renderer>().sharedMaterial=blockerMaterial;
            var overlap=Render("layer-ball-in-front");var layerA=new Texture2D(2,2);layerA.LoadImage(baseline);var layerB=new Texture2D(2,2);layerB.LoadImage(overlap);
            int visible=0;for(int x=650;x<1250;x++){var ca=layerA.GetPixel(x,350);var cb=layerB.GetPixel(x,350);if(ca.maxColorComponent>.15f&&Mathf.Abs(ca.r-cb.r)+Mathf.Abs(ca.g-cb.g)+Mathf.Abs(ca.b-cb.b)<.06f)visible++;}
            Check(visible>200,"Cue remains visible over opaque geometry closer to camera");
            var ui=new GameObject("Foreground cue UI",typeof(RectTransform),typeof(Canvas));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ui,scene);
            var overlay=ui.GetComponent<Canvas>();overlay.renderMode=RenderMode.ScreenSpaceCamera;overlay.worldCamera=camera;overlay.planeDistance=1;
            var panel=new GameObject("UI panel",typeof(RectTransform),typeof(UnityEngine.UI.Image));panel.transform.SetParent(ui.transform,false);
            var rect=(RectTransform)panel.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;panel.GetComponent<UnityEngine.UI.Image>().color=Color.red;
            Canvas.ForceUpdateCanvases();var top=Render("layer-ui-on-top");var layerUI=new Texture2D(2,2);layerUI.LoadImage(top);var topPixel=layerUI.GetPixel(900,350);
            Check(topPixel.r>.95f&&topPixel.g<.05f&&topPixel.b<.05f,"Cue UI draws above cue skin");
            UnityEngine.Object.DestroyImmediate(ui);UnityEngine.Object.DestroyImmediate(blocker);UnityEngine.Object.DestroyImmediate(blockerMaterial);
            UnityEngine.Object.DestroyImmediate(layerA);UnityEngine.Object.DestroyImmediate(layerB);UnityEngine.Object.DestroyImmediate(layerUI);
            var idle=Render("01-tiger-breath");var state=cue.CaptureReplayState();
            bodyMaterial.SetFloat("_HeadAmount",0);cue.UpdateGeometry(.9f);var inhale=Render("breath-in");
            cue.UpdateGeometry(2.7f);var exhale=Render("breath-out");
            Check(!inhale.SequenceEqual(exhale),"Tiger chest and back breathe without head movement");
            var a=new Texture2D(2,2);a.LoadImage(inhale);var b=new Texture2D(2,2);b.LoadImage(exhale);
            Check(a.GetPixels(650,300,600,100).SequenceEqual(b.GetPixels(650,300,600,100)),"Rigid shaft stays exactly unchanged during breathing");
            Check(a.GetPixels(120,310,100,20).SequenceEqual(b.GetPixels(120,310,100,20)),"Paws and gem remain anchored");
            UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b);
            bodyMaterial.SetFloat("_BreathAmount",0);bodyMaterial.SetFloat("_HeadAmount",1);
            cue.UpdateGeometry(.8f);var headLook=Render("head-look");cue.UpdateGeometry(2.4f);
            Check(!headLook.SequenceEqual(Render("head-return")),"Head moves continuously with no sprite replacement");
            cue.UpdateGeometry(3.21f);var rest=Render("head-rest");cue.UpdateGeometry(7.19f);
            Check(rest.SequenceEqual(Render("head-rest-end")),"Head rests for four seconds between movements");
            bodyMaterial.SetFloat("_BreathAmount",1);

            Check(state.petals==null,"No falling snowflakes added to Tiger");
            cue.UpdateGeometry(1.6f);Check(!idle.SequenceEqual(Render("02-flow-sparkle")),"World effect visibly animates");
            slider.transform.position=Vector3.zero;cue.gameObject.SetActive(false);
            var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,cue.ReplayArtwork,state);replay.ApplyReplayState(state);
            Check(idle.SequenceEqual(Render("03-replay")),"Replay reproduces Tiger light exactly");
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
                    var actual=PremiumCueWorld.Equip(actualSlider,key);Check(actual,"Tiger equips in "+path);
                    actual.SetCharge(.8f);actual.UpdateGeometry(.3f);actual.Strike();actual.UpdateGeometry(actual.CaptureReplayState().flash+.03f);
                    Check(actual.CaptureReplayState().style==PremiumCueStyle.Tiger && actual.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount==0,"Tiger effects in "+path);
                    actual.Remove();
                }
                finally{EditorSceneManager.ClosePreviewScene(gameScene);}
            }
            VerifyShop();
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Original Tiger artwork, chest/back breathing, continuous occasional head motion, anchored paws/gem, rigid shaft, replay, shop UI and both gameplay hierarchies. No two-client network session was started.");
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
                    type.GetField("shopProducts",flags).SetValue(menu,new[]{new Assets.Scripts.Exert.BackSys.ShopProductData{Id=99001,Kind="Cue",Name="황금 호랑이",Visual=key,PriceGem=350,Purchasable=true}});
                    type.GetMethod("DrawShopCards",flags).Invoke(menu,null);
                    var image=menu.GetComponentsInChildren<UnityEngine.UI.RawImage>().First(i=>i.name=="ProductImage");
                    var preview=image.GetComponentInChildren<PremiumCuePreview>();
                    Check(preview&&!preview.raycastTarget,"Shop hooks animation without blocking clicks");
                    Check(preview.material.shader.name=="UI/Default"&&!ShaderUtil.ShaderHasError(preview.material.shader),"Masked shop shader compiled");
                    Check(image.GetComponent<TigerCuePreviewAnimation>()&&image.material.shader.name=="MagicCushion/TigerCueUI"&&!ShaderUtil.ShaderHasError(image.material.shader),"Shared Tiger UI animation shader compiled");
                    Check(preview.material.HasProperty("_StencilComp"),"Shop shader supports UI masking");
                    byte[] ShopFrame(float t,string name)
                    {
                        preview.PreviewTime=t;image.GetComponent<TigerCuePreviewAnimation>().UpdateAnimation();Canvas.ForceUpdateCanvases();menu.Resize();
                        foreach(var scroll in menu.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())scroll.SendMessage("LateUpdate");
                        foreach(var g in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()){g.SetAllDirty();g.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);g.Rebuild(UnityEngine.UI.CanvasUpdate.LatePreRender);}
                        Canvas.ForceUpdateCanvases();shopCamera.Render();var old=RenderTexture.active;RenderTexture.active=shopTarget;
                        var capture=new Texture2D(1672,941,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,1672,941),0,0);capture.Apply();
                        var bytes=capture.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=old;return bytes;
                    }
                    var frame=ShopFrame(.9f,"05-shop-tiger");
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
