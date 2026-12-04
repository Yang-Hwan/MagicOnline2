using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class CobraRigValidation
{
    const string Folder="Logs/CobraRig/";
    static CobraRigValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Cobra Rig")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Mesh source=null;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try
        {
            const string key=DailyCueArt.Prefix+"CobraSovereign";
            Check(PremiumCueDesign.Style(key)==PremiumCueStyle.CobraRig,"Cobra rig identity");
            var random=UnityEngine.Random.state;
            Check(Resources.Load<Texture2D>("Gameplay/PremiumCues/CobraTurnNine"),"Nine-view atlas bundled");
            Check(Resources.Load<Texture2D>("Gameplay/PremiumCues/CobraRigidCue"),"Restored rigid cue bundled");
            Check(Resources.Load<Texture2D>("Gameplay/PremiumCues/CobraCoils"),"Isolated snake coils bundled");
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
            var cue=PremiumCueWorld.Equip(slider.transform,key);Check(cue,"Equip Cobra rig through shared renderer");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(cue,camera);
            var material=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(material.shader.name=="MagicCushion/CobraRigWorld"&&!ShaderUtil.ShaderHasError(material.shader)&&material.mainTexture==DailyCueArt.Load(key),"Original texture retained and Cobra rig shader compiled");
            byte[] Render(string name)
            {
                camera.Render();var old=RenderTexture.active;RenderTexture.active=target;
                var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();
                var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;
            }
            cue.UpdateGeometry(0);
            Check(cue.transform.Find("IllustratedBody").GetComponent<MeshFilter>().sharedMesh.uv.Min(v=>v.x)<0,"Head mesh includes leftward turn overscan");
            var original=Render("01-neutral");
            cue.UpdateGeometry(2.4f);var toward=Render("02-toward-viewer");var state=cue.CaptureReplayState();
            cue.UpdateGeometry(.8f);var away=Render("03-away-from-viewer");
            Check(!original.SequenceEqual(toward)&&!toward.SequenceEqual(away),"Small-angle seventeen-view turn changes direction");
            material.SetFloat("_RigLayer",1);cue.UpdateGeometry(0);var rigid=Render("04-rigid-base");
            foreach(float t in new[]{1f,3f,6f,9f}){cue.UpdateGeometry(t);Check(rigid.SequenceEqual(Render("04-rigid-base-"+t)),"Rigid cue pixels never bend or animate");}
            material.SetFloat("_RigLayer",3);cue.UpdateGeometry(0);var coils=Render("05-coils");
            material.SetFloat("_RigLayer",4);var alphaBytes=Render("body-alpha");
            material.SetFloat("_RigLayer",0);var fullBytes=Render("body-visible-over-cue");
            var alphaImage=new Texture2D(2,2);alphaImage.LoadImage(alphaBytes);
            var coilImage=new Texture2D(2,2);coilImage.LoadImage(coils);
            var fullImage=new Texture2D(2,2);fullImage.LoadImage(fullBytes);
            var rigidImage=new Texture2D(2,2);rigidImage.LoadImage(rigid);
            int opaque=0,visible=0,cueVisible=0;
            for(int y=330;y<370;y++)for(int x=330;x<550;x++)
                if(alphaImage.GetPixel(x,y).r>.999f){opaque++;if(Vector4.Distance(coilImage.GetPixel(x,y),fullImage.GetPixel(x,y))<.008f)visible++;if(Vector4.Distance(rigidImage.GetPixel(x,y),fullImage.GetPixel(x,y))<.008f)cueVisible++;}
            Check(visible>50&&cueVisible>50,"Both front snake bands and rigid cue between rear bands remain visible");
            UnityEngine.Object.DestroyImmediate(rigidImage);
            UnityEngine.Object.DestroyImmediate(alphaImage);UnityEngine.Object.DestroyImmediate(coilImage);UnityEngine.Object.DestroyImmediate(fullImage);
            material.SetFloat("_RigLayer",3);

            cue.UpdateGeometry(1.5f);Check(!coils.SequenceEqual(Render("06-coils-moving")),"Only isolated snake body texture flexes");
            material.SetFloat("_RigLayer",2);
            var poses=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<17;i++)
            {
                float t=Mathf.Asin((i-8)/8f)/.3926991f;if(t<0)t+=16;
                material.SetFloat("_PoseOverride",i);cue.UpdateGeometry(t);poses.Add(Convert.ToBase64String(Render("head-"+i)));
            }
            Check(poses.Count==17,"Seventeen continuous positions from one coherent head image");
            material.SetFloat("_PoseOverride",-1);material.SetFloat("_RigLayer",2);
            cue.UpdateGeometry(3.21f);var resting=Render("head-rest-start");
            cue.UpdateGeometry(5.2f);Check(resting.SequenceEqual(Render("head-rest-middle")),"Head sprite remains fixed during four-second pause");
            cue.UpdateGeometry(7.19f);Check(resting.SequenceEqual(Render("head-rest-end")),"Head pause lasts until cycle restarts");
            cue.UpdateGeometry(7.5f);var nextLook=Render("head-next-look");Check(!resting.SequenceEqual(nextLook),"Head resumes looking after pause");
            material.SetFloat("_PoseOverride",8.1f);var subframeA=Render("subframe-a");
            material.SetFloat("_PoseOverride",8.2f);var subframeB=Render("subframe-b");
            Check(!subframeA.SequenceEqual(subframeB),"Head features move continuously inside a single sprite interval");
            Check(material.GetTexture("_HeadAtlas")&&material.GetVector("_HeadRect4").z>.25f,"Single original profile retained for all turns");
            material.SetFloat("_PoseOverride",-1);

            material.SetFloat("_RigLayer",0);

            var frontImage=new Texture2D(2,2);frontImage.LoadImage(original);
            var sideImage=new Texture2D(2,2);sideImage.LoadImage(toward);
            Check(frontImage.GetPixels(650,300,600,100).SequenceEqual(sideImage.GetPixels(650,300,600,100)),"Original shaft remains unchanged");
            UnityEngine.Object.DestroyImmediate(frontImage);UnityEngine.Object.DestroyImmediate(sideImage);
            var lateFrame=toward;
            cue.gameObject.SetActive(false);var replayNode=new GameObject("Replay");replayNode.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayNode,cue.ReplayArtwork,state);replay.ApplyReplayState(state);
            Check(lateFrame.SequenceEqual(Render("05-replay")),"Exact replay pose restored");
            replay.ApplyReplayState(state);Check(lateFrame.SequenceEqual(Render("06-replay-paused")),"Paused pose remains stable");
            Check(random.Equals(UnityEngine.Random.state)&&!cue.GetComponentInChildren<Collider>(),"Physics and random state unchanged");
            replay.Remove();cue.gameObject.SetActive(true);
            // Magnify the head/neck boundary at every turn pose to catch sprite-box clipping.
            camera.orthographicSize=95;camera.transform.position=new Vector3(-350,30,-100);
            for(int pose=0;pose<=16;pose++)
            {
                material.SetFloat("_PoseOverride",pose);
                Render("neck-closeup-"+pose.ToString("D2"));
            }
            material.SetFloat("_PoseOverride",-1);
            cue.Remove();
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
                    var actual=PremiumCueWorld.Equip(actualSlider,key);Check(actual,"Cobra rig equips in "+path);
                    actual.UpdateGeometry(.1f);
                    Check(actual.transform.Find("MovingEffects").GetComponent<MeshFilter>().sharedMesh.vertexCount==0,"No unrelated particles in "+path);
                    actual.Remove();
                }
                finally{EditorSceneManager.ClosePreviewScene(gameScene);}
            }
            VerifyShop();
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Single continuous head/neck profile without frame replacement, rigid restored cue, independently moving front/rear coils, shop rendering/clicks, replay, and both scene hierarchies. No two-client session started.");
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
                    type.GetField("shopProducts",flags).SetValue(menu,new[]{new Assets.Scripts.Exert.BackSys.ShopProductData{Id=99001,Kind="Cue",Name="킹 코브라",Visual=key,PriceGem=350,Purchasable=true}});
                    type.GetMethod("DrawShopCards",flags).Invoke(menu,null);
                    var image=menu.GetComponentsInChildren<UnityEngine.UI.RawImage>().First(i=>i.name=="ProductImage");
                    var preview=image.GetComponentInChildren<PremiumCuePreview>();
                    Check(preview&&!preview.raycastTarget,"Shop hooks animation without blocking clicks");
                    Check(preview.material.shader.name=="MagicCushion/PremiumCueUI"&&!ShaderUtil.ShaderHasError(preview.material.shader),"Masked shop shader compiled");
                    Check(image.material.shader.name=="MagicCushion/CobraRigUI"&&!ShaderUtil.ShaderHasError(image.material.shader),"Cobra rig UI shader compiled");
                    Check(preview.material.HasProperty("_StencilComp"),"Shop shader supports UI masking");
                    byte[] ShopFrame(float t,string name)
                    {
                        preview.PreviewTime=t;image.GetComponent<CobraRigPreviewAnimation>().UpdateAnimation();Canvas.ForceUpdateCanvases();menu.Resize();
                        foreach(var scroll in menu.GetComponentsInChildren<UnityEngine.UI.ScrollRect>())scroll.SendMessage("LateUpdate");
                        foreach(var g in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()){g.SetAllDirty();g.Rebuild(UnityEngine.UI.CanvasUpdate.PreRender);g.Rebuild(UnityEngine.UI.CanvasUpdate.LatePreRender);}
                        Canvas.ForceUpdateCanvases();shopCamera.Render();var old=RenderTexture.active;RenderTexture.active=shopTarget;
                        var capture=new Texture2D(1672,941,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,1672,941),0,0);capture.Apply();
                        var bytes=capture.EncodeToPNG();File.WriteAllBytes(Folder+name+".png",bytes);UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=old;return bytes;
                    }
                    var frame=ShopFrame(0,"07-shop-neutral");
                    Check(!frame.SequenceEqual(ShopFrame(2.4f,"08-shop-turn")),"Actual shop card visibly animates");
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
