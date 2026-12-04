using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class OlympianElectricityValidation
{
    const string Folder="Logs/OlympianElectricity/";
    static OlympianElectricityValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        try{File.Delete(Folder+"run.request");}catch(IOException){return;} Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Olympian Electricity")]
    public static void Run()
    {
        // Reimport the shared include explicitly so repeated render checks cannot
        // accidentally validate a shader cached before the latest effect edit.
        AssetDatabase.ImportAsset("Assets/Resources/Gameplay/PremiumCues/OlympianElectricity.cginc",ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/Resources/Gameplay/PremiumCues/VioletEnergyWorld.shader",ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset("Assets/Resources/Gameplay/PremiumCues/VioletEnergyUI.shader",ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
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
            var cue=PremiumCueWorld.Equip(slider.transform,DailyCueArt.Prefix+"OlympianThunder");
            Check(cue&&!standard.GetComponent<MeshRenderer>().enabled,"Olympian cue equipped through gameplay path");
            typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(cue,camera);
            var material=cue.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
            Check(material.shader.name=="MagicCushion/VioletEnergyWorld"&&!ShaderUtil.ShaderHasError(material.shader),"Gameplay shader compiled");
            Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("Gameplay/PremiumCues/VioletEnergyUI")),"Shared UI shader still compiled");
            byte[] Render(string file){camera.Render();var old=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1400,700,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,700),0,0);image.Apply();var bytes=image.EncodeToPNG();File.WriteAllBytes(Folder+file+".png",bytes);UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;return bytes;}
            cue.UpdateGeometry(0);var first=Render("01-match-start");var initial=cue.CaptureReplayState();
            var still=new Texture2D(2,2);still.LoadImage(first);
            var vertices=cue.transform.Find("IllustratedBody").GetComponent<MeshFilter>().sharedMesh.vertices.ToArray();
            cue.UpdateGeometry(.23f);var later=Render("02-match-moving");var state=cue.CaptureReplayState();
            var moved=new Texture2D(2,2);moved.LoadImage(later);
            Check(!still.GetPixels(700,300,500,100).SequenceEqual(moved.GetPixels(700,300,500,100)),"Golden surface streams animate towards the tip");
            UnityEngine.Object.DestroyImmediate(still);UnityEngine.Object.DestroyImmediate(moved);
            Check(!first.SequenceEqual(later),"Electrical core animates in match render");
            Check(vertices.SequenceEqual(cue.transform.Find("IllustratedBody").GetComponent<MeshFilter>().sharedMesh.vertices),"Animation does not distort cue geometry");
            Check(random.Equals(UnityEngine.Random.state)&&!cue.GetComponentInChildren<Collider>(),"No physics or random-state changes");
            var art=cue.ReplayArtwork;cue.gameObject.SetActive(false);
            var replayRoot=new GameObject("Replay");replayRoot.transform.SetParent(standard.transform,false);
            var replay=PremiumCueWorld.CreateReplay(replayRoot,art,state);replay.ApplyReplayState(state);
            Check(state.style==PremiumCueStyle.Olympian,"Replay records Olympian skin identity");
            Check(later.SequenceEqual(Render("03-replay")),"Replay frame exactly matches recorded match frame");
            replay.ApplyReplayState(initial);Check(first.SequenceEqual(Render("04-replay-seek")),"Seeking restores initial animation");
            replay.ApplyReplayState(initial);Check(first.SequenceEqual(Render("05-replay-paused")),"Paused replay is stable");
            replay.Remove();cue.gameObject.SetActive(true);
            camera.orthographicSize=240;camera.transform.position=new Vector3(0,0,-100);
            // Render rapid irregular discharges with the production shader.
            // Close-up retains the metal casing around the animated blue core.
            Directory.CreateDirectory(Folder+"frames");
            var frames=new System.Collections.Generic.HashSet<string>();
            using var digest=System.Security.Cryptography.SHA256.Create();
            for(int frame=0;frame<180;frame++)
            {
                cue.UpdateGeometry(frame/30f);
                var pixels=Render("frames/frame-"+frame.ToString("D3"));
                frames.Add(Convert.ToBase64String(digest.ComputeHash(pixels)));
            }
            Check(frames.Count==180,"Continuous core and independent discharge streams animate every frame");
            var isolated=new CueEffectGeometry();
            isolated.BuildOlympianBolt(.1f,23);Check(isolated.Vertices.Count>0,"Individual bolt is visible during its lifetime");
            var firstBolt=isolated.Vertices.ToArray();
            var widths=Enumerable.Range(0,20).Select(i=>Vector3.Distance(firstBolt[i*30],firstBolt[i*30+29])).ToArray();
            Check(widths.Zip(widths.Skip(1),(a,b)=>b>a).Any(v=>v)&&widths.Zip(widths.Skip(1),(a,b)=>b<a).Any(v=>v),"Bolt widths locally thicken and narrow instead of uniformly tapering");
            Check(isolated.Colors.Any(c=>c.a>0&&c.a<.15f)&&isolated.Colors.Any(c=>c.a>.3f),"Translucent blue halo surrounds bright local cores");
            isolated.Vertices.Clear();isolated.Colors.Clear();isolated.Indices.Clear();
            isolated.BuildOlympianBolt(.2f,23);Check(isolated.Vertices.Count==0,"Individual bolt disappears at exactly 0.2 seconds");
            isolated.BuildOlympianBolt(.1f,91);Check(!firstBolt.SequenceEqual(isolated.Vertices),"New discharges have different origins and branches");
            var counts=new System.Collections.Generic.HashSet<int>();
            var schedule=new System.Text.StringBuilder();
            for(int window=0;window<30;window++)
            {
                int count=CueEffectGeometry.OlympianBurstCount(window);counts.Add(count);
                Check(count>=1&&count<=4,"One to four events per two-second window");
                float previousEnd=window*2;
                schedule.Append(window*2).Append("-").Append(window*2+2).Append("s: ").Append(count).Append(" events, starts:");
                for(int burst=0;burst<count;burst++)
                {
                    float start=CueEffectGeometry.OlympianBurstStart(window,burst);
                    Check(start>previousEnd&&start+.2f<(window+1)*2,"Separate bursts leave quiet intervals and fit within window");
                    isolated.Build(PremiumCueStyle.Olympian,start+.1f,0,includeTipFlow:false);Check(isolated.Vertices.Count>0,"Each event contains a growing wrapped discharge");
                    isolated.Build(PremiumCueStyle.Olympian,start+.201f,0,includeTipFlow:false);Check(isolated.Vertices.Count==0,"External electricity disappears after event");
                    previousEnd=start+.2f;schedule.Append(' ').Append(start.ToString("F3"));
                }
                schedule.AppendLine();
            }
            Check(counts.Count==4,"Burst frequency varies across all four counts");
            File.WriteAllText(Folder+"schedule.txt",schedule.ToString());
            float longest=0;
            for(int seed=0;seed<100;seed++)
            {
                var bolt=new CueEffectGeometry();bolt.BuildOlympianBolt(.1f,seed);
                int bends=CueEffectGeometry.OlympianMainBends(seed),branches=CueEffectGeometry.OlympianSideBranches(seed);
                Check(bends==1&&branches>=1&&branches<=3,"Main leader bends once and has 1-3 visible branches");
                Check(bolt.Vertices.Count>=(28+branches*6)*30,"Irregular main path and asymmetric branching geometry are present");
                longest=Mathf.Max(longest,bolt.Vertices.Max(v=>v.x)-bolt.Vertices.Min(v=>v.x));
            }
            Check(longest>.45f,"Horizontal bolts extend along a substantial length of the cue");
            bool handleWrap=false,tipWrap=false;
            for(int seed=0;seed<50;seed++)
            {
                float turns=Mathf.Abs((CueEffectGeometry.OlympianWrapPhase(1,.1f,seed)-CueEffectGeometry.OlympianWrapPhase(0,.1f,seed))/(Mathf.PI*2));
                Check(turns>=.4999f&&turns<=1.5001f,"Helix varies between 0.5 and 1.5 turns");
                var range=CueEffectGeometry.OlympianWrapRange(seed);
                handleWrap|=range.y<range.x;tipWrap|=range.y>range.x;
                var wrap=new CueEffectGeometry();wrap.BuildOlympianWrap(.16f,seed,false);
                Check(wrap.Vertices.Count<180*30,"Rear sections of helix are omitted");
                for(int i=0;i<wrap.Vertices.Count;i+=30)
                {
                    var a=(wrap.Vertices[i]+wrap.Vertices[i+29])*.5f;
                    var b=(wrap.Vertices[i+1]+wrap.Vertices[i+26])*.5f;
                    float t=((a.x+b.x)*.5f-range.x)/(range.y-range.x);
                    if(Mathf.Cos(CueEffectGeometry.OlympianWrapPhase(t,.16f,seed))<-.001f)throw new Exception("Rear helix draws over cue");
                }
            }
            Check(handleWrap&&tipWrap,"Helical electricity travels towards handle and tip");
            Check(Enumerable.Range(0,100).Select(CueEffectGeometry.OlympianTrunkCount).Distinct().Count()==3,"Simultaneous trunk counts include 1, 2 and 3");
            for(int seed=0;seed<50;seed++)
            {
                var main=new CueEffectGeometry();main.BuildOlympianWrap(.16f,seed,false);
                var forks=new CueEffectGeometry();forks.BuildOlympianWrap(.16f,seed,true);
                Check(forks.Vertices.Count>main.Vertices.Count,"Visible smaller branches survive rear-face clipping");
                var shortWrap=new CueEffectGeometry();shortWrap.BuildOlympianWrap(.16f,seed,false,.3f);
                Check(shortWrap.Vertices.Count>0,"Short 0.3-turn trunk renders");
            }
            Check(Enumerable.Range(0,50).Any(i=>CueEffectGeometry.OlympianWrapPhase(1,0,i)>CueEffectGeometry.OlympianWrapPhase(0,0,i))&&Enumerable.Range(0,50).Any(i=>CueEffectGeometry.OlympianWrapPhase(1,0,i)<CueEffectGeometry.OlympianWrapPhase(0,0,i)),"Both winding directions are used");
            var growing=new CueEffectGeometry();growing.BuildOlympianWrap(.03f,23,false);
            var grown=new CueEffectGeometry();grown.BuildOlympianWrap(.15f,23,false);
            Check(!growing.Vertices.SequenceEqual(grown.Vertices),"Leader endpoint extends even when the visible segment count is unchanged");
            int sharedVertices=Mathf.Min(60,growing.Vertices.Count-30);
            Check(sharedVertices>0&&growing.Vertices.Take(sharedVertices).SequenceEqual(grown.Vertices.Take(sharedVertices)),"Existing straight edges stay fixed while the tip grows");
            var finishedWrap=new CueEffectGeometry();finishedWrap.BuildOlympianWrap(.2f,23);
            Check(finishedWrap.Vertices.Count==0,"Helical discharge ends at 0.2 seconds");
            int wrapEvents=Enumerable.Range(0,30).Sum(w=>Enumerable.Range(0,CueEffectGeometry.OlympianBurstCount(w)).Count(b=>CueEffectGeometry.OlympianHasWrap(w,b)));
            int totalEvents=Enumerable.Range(0,30).Sum(w=>CueEffectGeometry.OlympianBurstCount(w));
            Check(wrapEvents==totalEvents,"Every discharge is wrapped; no straight discharge mode remains");
            File.WriteAllText(Folder+"wrap-ratio.txt",wrapEvents+" / "+totalEvents);
            File.WriteAllText(Folder+"wrap-events.txt",string.Join(", ",Enumerable.Range(0,3).SelectMany(w=>Enumerable.Range(0,CueEffectGeometry.OlympianBurstCount(w)).Where(b=>CueEffectGeometry.OlympianHasWrap(w,b)).Select(b=>CueEffectGeometry.OlympianBurstStart(w,b).ToString("F3")))));
            cue.transform.Find("MovingEffects").GetComponent<MeshRenderer>().enabled=false;
            cue.UpdateGeometry(.8f);var coreOnly=Render("06-core-without-external-bolts");
            cue.UpdateGeometry(.95f);Check(!coreOnly.SequenceEqual(Render("07-continuous-core")),"Core keeps circulating independently of external discharge");
            cue.transform.Find("MovingEffects").GetComponent<MeshRenderer>().enabled=true;
            cue.UpdateGeometry(CueEffectGeometry.OlympianBurstStart(0,0)+.1f);Render("08-multiple-external-bolts");
            cue.gameObject.SetActive(false);
            var ordinary=PremiumCueWorld.Equip(slider.transform,DailyCueArt.Prefix+"AmberNoir");
            Check(ordinary.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial.shader.name=="MagicCushion/PremiumCue","Other cue shader unchanged");
            ordinary.gameObject.SetActive(false);
            foreach(var key in new[]{"OceanSovereign","InfernalDemon","SilverCyborg","DarkKnight","AbyssalSoul"})
            {
                var variant=PremiumCueWorld.Equip(slider.transform,DailyCueArt.Prefix+key);
                typeof(PremiumCueWorld).GetField("cameraView",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(variant,camera);
                var variantMaterial=variant.transform.Find("IllustratedBody").GetComponent<MeshRenderer>().sharedMaterial;
                Check(variantMaterial.GetFloat("_EnergyKind")== (key=="OceanSovereign"?4:key=="SilverCyborg"?6:key=="DarkKnight"?7:key=="AbyssalSoul"?8:5),key+" selects its own energy palette");
                float moment=CueEffectGeometry.OlympianBurstStart(0,0)+.1f;
                variant.UpdateGeometry(moment);var frame=Render(key+"-discharge");var saved=variant.CaptureReplayState();
                var geometry=new CueEffectGeometry();geometry.Build(PremiumCueDesign.Style(DailyCueArt.Prefix+key),moment,0);
                if(key=="AbyssalSoul")
                {
                    bool hasEmbers=false;
                    for(int sample=0;sample<80;sample++){geometry.Build(PremiumCueStyle.Abyss,sample*.05f,0);hasEmbers|=geometry.Vertices.Count>0;}
                    Check(hasEmbers,"AbyssalSoul emits intermittent embers");
                }
                else Check(geometry.Vertices.Count>0,key+" emits wrapped discharge");
                Check(geometry.Colors.All(c=>(key=="OceanSovereign"||key=="AbyssalSoul")?c.g>=c.r&&c.g>=c.b:key=="SilverCyborg"?c.b>=c.g&&c.b>=c.r:c.r>=c.g&&c.r>=c.b),key+" uses requested discharge hue");
                variant.UpdateGeometry(moment+.05f);Check(!frame.SequenceEqual(Render(key+"-moving")),key+" animates");
                variant.gameObject.SetActive(false);
                var variantReplayRoot=new GameObject(key+"Replay");variantReplayRoot.transform.SetParent(standard.transform,false);
                var replayVariant=PremiumCueWorld.CreateReplay(variantReplayRoot,variant.ReplayArtwork,saved);replayVariant.ApplyReplayState(saved);
                Check(frame.SequenceEqual(Render(key+"-replay")),key+" replays the exact recorded frame");
                replayVariant.gameObject.SetActive(false);variant.gameObject.SetActive(true);
                Directory.CreateDirectory(Folder+key);
                for(int f=0;f<60;f++){variant.UpdateGeometry(f/30f);Render(key+"/frame-"+f.ToString("D3"));}
                variant.gameObject.SetActive(false);
            }
            foreach(var style in new[]{PremiumCueStyle.Olympian,PremiumCueStyle.Ocean,PremiumCueStyle.Infernal,PremiumCueStyle.Silver,PremiumCueStyle.Dark})
            {
                var full=new CueEffectGeometry();var wrapOnly=new CueEffectGeometry();
                full.Build(style,.1f,0);wrapOnly.Build(style,.1f,0,includeTipFlow:false);
                Check(full.Vertices.Count-wrapOnly.Vertices.Count==234,"Five photon packets and eight fast electrical segments coexist");
                full.Build(style,.2f,0);wrapOnly.Build(style,.2f,0,includeTipFlow:false);
                Check(full.Vertices.Count-wrapOnly.Vertices.Count==90,"Fast electrical travel ends at 0.2 seconds while photon flow continues");
            }
            VerifyShop();
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Gameplay equip, shader compilation, animated frames, fixed geometry, unchanged physics/random state, exact replay, seek/pause, other skin isolation.");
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
                    type.GetField("shopProducts",flags).SetValue(menu,new[]{new Assets.Scripts.Exert.BackSys.ShopProductData{Id=99001,Kind="Cue",Name="올림피안 썬더",Visual=DailyCueArt.Prefix+"OlympianThunder",PriceGem=350,Purchasable=true}});
                    type.GetMethod("DrawShopCards",flags).Invoke(menu,null);
                    var image=menu.GetComponentsInChildren<UnityEngine.UI.RawImage>().First(i=>i.name=="ProductImage");
                    var preview=image.GetComponentInChildren<PremiumCuePreview>();
                    Check(preview&&!preview.raycastTarget,"Shop hooks animation without blocking clicks");
                    Check(preview.material.shader.name=="MagicCushion/PremiumCueUI"&&!ShaderUtil.ShaderHasError(preview.material.shader),"Masked shop shader compiled");
                    Check(image.material.GetFloat("_EnergyKind")== 3,"Shop uses Olympian electricity");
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
                    var frame=ShopFrame(.23f,"07-shop-spark-handle");
                    Check(!frame.SequenceEqual(ShopFrame(.8f,"08-shop-spark-tip")),"Actual shop card visibly animates");
                    var button=menu.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="BuyCue");
                    var events=roots.SelectMany(r=>r.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true)).First();
                    var data=new UnityEngine.EventSystems.PointerEventData(events){position=shopCamera.WorldToScreenPoint(button.transform.TransformPoint(((RectTransform)button.transform).rect.center))};
                    var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(data,hits);
                    Check(hits.Count>0&&UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hits[0].gameObject)==button.gameObject,"Animated shop card purchase remains clickable");
                }
                finally{if(shopTarget)UnityEngine.Object.DestroyImmediate(shopTarget);EditorSceneManager.ClosePreviewScene(shopScene);}
            }
        }catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);if(sourceMesh)UnityEngine.Object.DestroyImmediate(sourceMesh);}
    }
}
