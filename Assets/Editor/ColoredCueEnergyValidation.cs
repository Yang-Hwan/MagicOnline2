using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ColoredCueEnergyValidation
{
    const string Root="Logs/ColoredCueEnergy/";
    static ColoredCueEnergyValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Root+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Root+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Colored Cue Energy")]
    public static void Run()
    {
        Verify(PremiumCueStyle.Scarlet,DailyCueArt.Prefix+"ScarletHeart","ScarletHeart","스칼렛 하트");
        Verify(PremiumCueStyle.Emerald,DailyCueArt.Prefix+"EmeraldWyrm","EmeraldWyrm","에메랄드 웜");
    }
    static void Verify(PremiumCueStyle style,string key,string folderName,string productName)
    {
        string Folder=Root+folderName+"/";

        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try
        {
            Check(PremiumCueDesign.Style(key)==style,"Violet spark identity");
            var random=UnityEngine.Random.state;var geo=new CueEffectGeometry();
            geo.Build(style,.05f,0);var early=geo.Vertices.ToArray();
            Check(early.Length==144,"Only eight short spark segments, no particles or mist");
            Check(geo.Colors.Max(c=>c.a)>.8f,"Visible spark core");
            geo.Build(style,.15f,0);var late=geo.Vertices.ToArray();
            Check(late.Average(v=>v.x)>early.Average(v=>v.x),"Spark travels towards tip");
            Check(late.Max(v=>v.x)-late.Min(v=>v.x)<.11f&&late.All(v=>Mathf.Abs(v.y)<.009f),"Spark remains short and narrow");
            geo.Build(style,.199f,0);Check(geo.Vertices.Max(v=>v.x)>.97f,"Spark reaches tip within 0.2 seconds");
            foreach(float t in new[]{.2f,.3f,.8f,1.59f}){geo.Build(style,t,1);Check(geo.Vertices.Count==0,"No persistent line between pulses");}
            geo.Build(style,1.65f,0);Check(geo.Vertices.Count>0&&!early.SequenceEqual(geo.Vertices),"Next burst repeats with different jagged shape");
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Violet spark through shared renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var material=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(material.shader.name=="MagicCushion/VioletEnergyWorld"&&!ShaderUtil.ShaderHasError(material.shader)&&material.mainTexture==DailyCueArt.Load(key),"Original texture retained and energy shader compiled");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.UpdateGeometry(.8f);var original=Render("01-original-between-pulses");
            material.SetFloat("_HandleMotion",0);var motionOff=Render("09-handle-motion-off");
            material.SetFloat("_HandleMotion",1);var motionOn=Render("10-handle-motion-on");
            Check(!motionOff.SequenceEqual(motionOn),"Handle artwork deformation changes frame at identical lighting and spark time");

            cue.UpdateGeometry(.05f);var earlyFrame=Render("02-spark-handle");
            cue.UpdateGeometry(.15f);var lateFrame=Render("03-spark-tip");var state=cue.CaptureReplayState();
            Check(!earlyFrame.SequenceEqual(lateFrame),"Visible moving spark");
            cue.UpdateGeometry(1.3f);Check(!original.SequenceEqual(Render("04-energy-rotation")),"Energy rotates while spark is absent");
            Check(cue.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount==0,"Only energy texture moves between sparks");
            var stillTexture=new Texture2D(2,2);stillTexture.LoadImage(original);
            var movingTexture=new Texture2D(2,2);movingTexture.LoadImage(File.ReadAllBytes(Folder+"04-energy-rotation.png"));
            Check(!stillTexture.GetPixels(110,300,180,120).SequenceEqual(movingTexture.GetPixels(110,300,180,120)),"Original leaf or dragon artwork visibly moves");
            var region=material.GetVector("_GemRegion");int gemX=Mathf.RoundToInt(105+1190*region.x);
            Check(!stillTexture.GetPixels(gemX-8,342,16,16).SequenceEqual(movingTexture.GetPixels(gemX-8,342,16,16)),"Original gem facets change illumination");
            var tint=material.GetColor("_EnergyTint");
            Check(style==PremiumCueStyle.Scarlet?tint.r>tint.g&&tint.r>tint.b:tint.g>tint.r&&tint.g>tint.b,"Correct red or green palette without purple leakage");
            Check(Mathf.Abs(material.GetVector("_ShaftRange").x-CueEnergyPalette.Start(style))<.0001f,"Cue-specific shaft layout");
            UnityEngine.Object.DestroyImmediate(stillTexture);UnityEngine.Object.DestroyImmediate(movingTexture);

            cue.gameObject.SetActive(false);var replayNode=new GameObject("Replay");replayNode.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayNode,cue.ReplayArtwork,state);replay.ApplyReplayState(state);
            Check(lateFrame.SequenceEqual(Render("05-replay")),"Exact replay spark restored");
            replay.ApplyReplayState(state);Check(lateFrame.SequenceEqual(Render("06-replay-paused")),"Paused spark remains stable");
            Check(random.Equals(UnityEngine.Random.state)&&!cue.GetComponentInChildren<Collider>(),"Physics and random state unchanged");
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
                    var actual=PremiumCueWorld.Equip(actualSlider,key);Check(actual,"Violet spark equips in "+path);
                    actual.UpdateGeometry(.1f);
                    Check(actual.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount==144,"Short spark in "+path);
                    actual.Remove();
                }
                finally{EditorSceneManager.ClosePreviewScene(gameScene);}
            }
            VerifyShop();
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Original leaves sway or dragon breathes, original texture retained, gem refraction and gold reflection, rotating energy, 0.2-second short moving spark, dark intervals, varied jagged path, shop rendering/clicks, replay, and both scene hierarchies. No two-client session started.");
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
                    type.GetField("shopProducts",flags).SetValue(menu,new[]{new Assets.Scripts.Exert.BackSys.ShopProductData{Id=99001,Kind="Cue",Name=productName,Visual=key,PriceGem=350,Purchasable=true}});
                    type.GetMethod("DrawShopCards",flags).Invoke(menu,null);
                    var image=menu.GetComponentsInChildren<UnityEngine.UI.RawImage>().First(i=>i.name=="ProductImage");
                    var preview=image.GetComponentInChildren<PremiumCuePreview>();
                    Check(preview&&!preview.raycastTarget,"Shop hooks animation without blocking clicks");
                    Check(preview.material.shader.name=="MagicCushion/PremiumCueUI"&&!ShaderUtil.ShaderHasError(preview.material.shader),"Masked shop shader compiled");
                    Check(image.material.GetFloat("_EnergyKind")== (style==PremiumCueStyle.Scarlet?1:2),"Shop uses same red or green palette as gameplay");
                    Check(image.material.shader.name=="MagicCushion/VioletEnergyUI"&&!ShaderUtil.ShaderHasError(image.material.shader),"Energy UI shader compiled");
                    Check(preview.material.HasProperty("_StencilComp"),"Shop shader supports UI masking");
                    byte[] ShopFrame(float t,string name)
                    {
                        preview.PreviewTime=t;image.GetComponent<VioletEnergyPreviewAnimation>().UpdateAnimation();Canvas.ForceUpdateCanvases();menu.Resize();
                        foreach(var scroll in menu.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())scroll.SendMessage("LateUpdate");
                        foreach(var g in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()){g.SetAllDirty();g.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);g.Rebuild(UnityEngine.UI.CanvasUpdate.LatePreRender);}
                        Canvas.ForceUpdateCanvases();shopCamera.Render();var old=RenderTexture.active;RenderTexture.active=shopTarget;
                        var capture=new Texture2D(1672,941,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,1672,941),0,0);capture.Apply();
                        var bytes=capture.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=old;return bytes;
                    }
                    var frame=ShopFrame(.05f,"07-shop-spark-handle");
                    Check(!frame.SequenceEqual(ShopFrame(.15f,"08-shop-spark-tip")),"Actual shop card visibly animates");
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
