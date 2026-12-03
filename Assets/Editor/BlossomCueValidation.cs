using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class BlossomCueValidation
{
    const string Folder="Logs/BlossomCue/";
    static BlossomCueValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Blossom Cue Effects")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try
        {
            const string key=DailyCueArt.Prefix+"BlossomEntwine";
            Check(PremiumCueDesign.Style(key)==PremiumCueStyle.Blossom,"Blossom identity");
            Check(PremiumCueDesign.Style(DailyCueArt.Prefix+"PhotonEdge")==PremiumCueStyle.Photon,"Photon retained");
            var random=UnityEngine.Random.state;var geo=new CueEffectGeometry();
            geo.Build(PremiumCueStyle.Blossom,0,.25f,0);
            Check(geo.Vertices.Count==0,"No substitute leaf/flower shapes over original artwork");
            float fullyOpenTime=Mathf.PI/(2*1.8f),closedTime=Mathf.PI*1.5f/1.8f;
            geo.Build(PremiumCueStyle.Blossom,.5f,.7f,1);
            Check(geo.Vertices.Count==96,"Charge adds only four small light particles");
            Check(geo.Vertices.All(p=>p.x>0&&p.x<1&&Mathf.Abs(p.y)<.07f),"Decorations remain near cue");
            geo.BuildBlossomStrike(.1f,0);Check(geo.Vertices.Count==90,"Three petals at low power");
            geo.BuildBlossomStrike(.1f,1);Check(geo.Vertices.Count==150,"Five petals at high power");
            var petals=geo.Vertices.ToArray();geo.BuildBlossomStrike(.35f,1);Check(!petals.SequenceEqual(geo.Vertices),"Petals drift and rotate");
            Check(geo.Vertices.All(p=>p.magnitude<.06f),"Petals stay near tip");
            geo.BuildBlossomStrike(.66f,1);Check(geo.Vertices.Count==0,"Petals expire");
            geo.BuildBlossomStrike(-.1f,1);Check(geo.Vertices.Count==0,"No petals before strike");
            geo.BuildFallingBlossom(.4f,0);var falling=geo.Vertices.ToArray();Check(falling.Length==30,"One bounded falling petal");
            geo.BuildFallingBlossom(1.2f,0);Check(geo.Vertices.Average(p=>p.y)<falling.Average(p=>p.y),"Petals fall down over time");
            Check(geo.Colors.Max(c=>c.a)<.88f,"Falling petals fade before expiration");
            geo.BuildFallingBlossom(1.81f,0);Check(geo.Vertices.Count==0,"Falling petals disappear");
            Check(random.Equals(UnityEngine.Random.state),"No physics random use");
            var flowerOrders=new System.Collections.Generic.HashSet<string>();
            for(int cycle=0;cycle<8;cycle++)
            {
                var starts=Enumerable.Range(0,4).Select(i=>PremiumCueWorld.BlossomPetalStart(cycle,i)).ToArray();
                Check(Enumerable.Range(1,3).All(i=>starts[i]-starts[i-1]>.25f),"Petals do not release simultaneously");
                Check(Mathf.Abs((starts[1]-starts[0])-(starts[3]-starts[2]))>.01f,"Irregular intervals");
                var order=Enumerable.Range(0,4).Select(i=>PremiumCueWorld.BlossomFlowerIndex(cycle,i)).ToArray();
                Check(order.All(f=>f>=0&&f<4),"Valid painted flower sources");
                flowerOrders.Add(string.Join(",",order));
            }
            Check(flowerOrders.Count>3,"Flower order changes between cycles");
            var sources=Enumerable.Range(0,128).SelectMany(c=>Enumerable.Range(0,4).Select(i=>PremiumCueWorld.BlossomFlowerIndex(c,i))).ToArray();
            Check(sources.Distinct().Count()==4,"All flower locations remain available");
            Check(sources.Count(f=>f==0)>sources.Length*.4f&&sources.Count(f=>f<2)>sources.Length*.7f,"Handle flowers release more petals");
            var counts=Enumerable.Range(0,2040).Select(t=>{
                float time=3.4f+t*.01f;
                return Enumerable.Range(0,8).Sum(c=>Enumerable.Range(0,4).Count(i=>{
                    float age=time-PremiumCueWorld.BlossomPetalStart(c,i);return age>=0&&age<1.8f;
                }));
            }).ToArray();
            Check(counts.All(n=>n>=1&&n<=3)&&counts.Distinct().Count()==3,"Visible petal count varies between one, two and three");

            Check(random.Equals(UnityEngine.Random.state),"Irregular schedule preserves physics random state");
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Shared gameplay equip");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var material=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(material.shader.name=="MagicCushion/BlossomCueWorld"&&!ShaderUtil.ShaderHasError(material.shader),"Blossom shader compiled");
            Check(material.mainTexture==cue.ReplayArtwork,"Flower/leaf texture is the original cue artwork");
            Check(cue.transform.Find("MovingEffects").GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_DstBlend")==10,"Petals retain pink/green alpha-blended colors");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1400,700,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);
                UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.SetCharge(0);cue.UpdateGeometry(0);var first=Render("01-idle");var initial=cue.CaptureReplayState();
            cue.UpdateGeometry(.6f);Check(!first.SequenceEqual(Render("02-leaf-sway")),"Visible idle motion");
            Check(cue.CaptureReplayState().petals.Length==4,"At most four falling petals");
            var savedPetals=cue.CaptureReplayState();
            slider.transform.position=new Vector3(0,25,0);cue.UpdateGeometry(.7f);
            Check(cue.CaptureReplayState().petals[0].origin==savedPetals.petals[0].origin,"Released petals do not follow cue movement");
            Check(!ReferenceEquals(savedPetals.petals,cue.CaptureReplayState().petals),"Replay petal snapshots are independent");
            slider.transform.position=Vector3.zero;
            cue.UpdateGeometry(1.3f);Render("12-falling-petals");
            for(int cycle=0;cycle<2;cycle++)
            {
                var signs=new System.Collections.Generic.HashSet<float>();
                for(int i=0;i<4;i++)
                {
                    cue.UpdateGeometry(PremiumCueWorld.BlossomPetalStart(cycle,i)+.05f);
                    var petal=cue.CaptureReplayState().petals[i];
                    Check(petal.flower==PremiumCueWorld.BlossomFlowerIndex(cycle,i),"Shuffled source applied");
                    signs.Add(petal.side);
                    var side=Vector3.Cross(cue.CaptureReplayState().normal,standard.transform.TransformVector(Vector3.back).normalized).normalized;
                    Check(Vector3.Dot(petal.up,side)*petal.side<-.99f,"Petals move across cue sides");
                }
                Check(signs.Count==2,"Both sides receive petals each cycle");
            }
            cue.UpdateGeometry(PremiumCueWorld.BlossomPetalStart(2,1)+.15f);Render("13-irregular-both-sides");
            cue.UpdateGeometry(fullyOpenTime);var openFrame=Render("10-idle-open");
            cue.UpdateGeometry(closedTime);Check(!openFrame.SequenceEqual(Render("11-idle-closed")),"Original textured flowers breathe at zero power");
            cue.SetCharge(.25f);cue.UpdateGeometry(.6f);var earlyFrame=Render("03-first-flowers");
            cue.SetCharge(1);cue.UpdateGeometry(.6f);Check(!earlyFrame.SequenceEqual(Render("04-full-charge")),"Visible progressive bloom");
            cue.Strike(new Vector3(425,0,0));float flash=cue.CaptureReplayState().flash;
            cue.UpdateGeometry(flash+.25f);var impact=Render("05-petals");var impactState=cue.CaptureReplayState();
            slider.transform.position=new Vector3(0,55,0);cue.UpdateGeometry(flash+.35f);Render("06-fixed-petal-origin");
            Check(cue.CaptureReplayState().strikeContact==impactState.strikeContact,"Petals independent of returning cue");
            slider.transform.position=Vector3.zero;cue.gameObject.SetActive(false);
            var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,cue.ReplayArtwork,impactState);replay.ApplyReplayState(impactState);
            Check(impact.SequenceEqual(Render("07-replay-petals")),"Replay reproduces petal positions");
            replay.ApplyReplayState(initial);Check(first.SequenceEqual(Render("08-replay-seek")),"Seek restores buds and clears petals");
            replay.ApplyReplayState(initial);Check(first.SequenceEqual(Render("09-replay-pause")),"Paused replay stable");
            Check(random.Equals(UnityEngine.Random.state)&&!cue.GetComponentInChildren<Collider>(),"Physics isolation");
            replay.Remove();cue.Remove();
            foreach(var path in new[]{"Assets/Practice/Scenes/TableSet07.unity","Assets/Scenes/Pavilion.unity"})
            {
                var gameScene=EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots=gameScene.GetRootGameObjects();
                    Transform actualSlider=path.Contains("Practice")?roots.SelectMany(r=>r.GetComponentsInChildren<Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.ShotCtrl>(true)).Single().cueSlider:
                        roots.Single(r=>r.name=="Table").transform.Find("CuePivot/CueVertical/CueDisplacement/CueSlider");
                    var actual=PremiumCueWorld.Equip(actualSlider,key);Check(actual,"Blossom equips in "+path);
                    actual.SetCharge(.8f);actual.UpdateGeometry(.3f);actual.Strike();actual.UpdateGeometry(actual.CaptureReplayState().flash+.15f);
                    int petalVertices=actual.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount;
                    Check(actual.CaptureReplayState().style==PremiumCueStyle.Blossom&&petalVertices>=90&&petalVertices<=270&&
                        actual.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial.shader.name=="MagicCushion/BlossomCueWorld","Original-art blossom and petal effects in "+path);
                    actual.Remove();
                }
                finally{EditorSceneManager.ClosePreviewScene(gameScene);}
            }
            VerifyShop();
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Original artwork, gentle motion, periodic falling/fading petals, detached origins, bounded snapshots, strike petals, shaders, both gameplay hierarchies, deterministic replay and physics isolation. No two-client network session was started.");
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
                    type.GetField("shopProducts",flags).SetValue(menu,new[]{new Assets.Scripts.Exert.BackSys.ShopProductData{Id=99001,Kind="Cue",Name="꽃덩굴",Visual=key,PriceGem=350,Purchasable=true}});
                    type.GetMethod("DrawShopCards",flags).Invoke(menu,null);
                    var image=menu.GetComponentsInChildren<UnityEngine.UI.RawImage>().First(i=>i.name=="ProductImage");
                    var animation=image.GetComponent<BlossomCuePreviewAnimation>();
                    var preview=image.GetComponentInChildren<PremiumCuePreview>();
                    Check(animation&&preview&&!preview.raycastTarget,"Shop hooks animation without blocking clicks");
                    Check(image.material.shader.name=="MagicCushion/BlossomCueUI"&&!ShaderUtil.ShaderHasError(image.material.shader),"Masked shop shader compiled");
                    Check(image.material.HasProperty("_StencilComp"),"Shop shader supports UI masking");
                    byte[] ShopFrame(float t,string name)
                    {
                        preview.PreviewTime=t;animation.UpdateAnimation();Canvas.ForceUpdateCanvases();menu.Resize();
                        foreach(var scroll in menu.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())scroll.SendMessage("LateUpdate");
                        foreach(var g in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()){g.SetAllDirty();g.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);g.Rebuild(UnityEngine.UI.CanvasUpdate.LatePreRender);}
                        Canvas.ForceUpdateCanvases();shopCamera.Render();var old=RenderTexture.active;RenderTexture.active=shopTarget;
                        var capture=new Texture2D(1672,941,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,1672,941),0,0);capture.Apply();
                        var bytes=capture.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=old;return bytes;
                    }
                    var frame=ShopFrame(.9f,"14-shop-flowers");
                    Check(!frame.SequenceEqual(ShopFrame(2.2f,"15-shop-petals")),"Actual shop card visibly animates");
                    Check(image.material.GetFloat("_BlossomTime")==2.2f,"Shop animation clock updates");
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
