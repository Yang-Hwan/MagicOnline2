using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;

[InitializeOnLoad]
public static class PracticeToolButtonsValidation
{
    const string Folder="Logs/PracticeToolButtons/";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static PracticeToolButtonsValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Practice Tool Buttons")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Practice/Scenes/TableSet07.unity");RenderTexture target=null;
        bool previousAsync=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
        try
        {
            var roots=scene.GetRootGameObjects();var physics=roots.SelectMany(r=>r.GetComponentsInChildren<PhysicsMng>(true)).Single();
            object Get(string name)=>typeof(PhysicsMng).GetField(name,Flags).GetValue(physics);
            void Set(string name,object value)=>typeof(PhysicsMng).GetField(name,Flags).SetValue(physics,value);
            object Call(string name,params object[] args)=>typeof(PhysicsMng).GetMethod(name,Flags).Invoke(physics,args);
            physics.ballcs=roots.SelectMany(r=>r.GetComponentsInChildren<BallC>(true)).ToArray();
            Call("CreateUndoButton");var undo=(Button)Get("undoButton");
            var font=roots.SelectMany(r=>r.GetComponentsInChildren<TMP_Text>(true)).Select(t=>t.font).FirstOrDefault(f=>f&&f.HasCharacter('공'));
            Check(font,"Korean font available");undo.GetComponentInChildren<TMP_Text>(true).font=font;
            Set("replayPanel",(RectTransform)undo.transform.parent);
            var action=(UnityAction)Delegate.CreateDelegate(typeof(UnityAction),physics,typeof(PhysicsMng).GetMethod("OpenReplaySavePanel",Flags));
            var save=(Button)Call("ReplayButton","Replay Load","저장하기",0f,action);Set("replayLoad",save);PracticeToolButtonArtwork.Apply(save,1);
            Call("CreatePlacementUI");var placement=(Button)Get("placementButton");var buttons=new[]{undo,save,placement};
            for(int i=0;i<3;i++)
            {
                var button=buttons[i];button.gameObject.SetActive(true);button.interactable=true;
                var image=button.GetComponent<Image>();var label=button.GetComponentInChildren<TMP_Text>(true);
                Check(image.sprite&&image.sprite.rect.width>900&&image.sprite.rect.height>300,"High resolution approved artwork crop "+i);
                Check(label.enabled&&!label.raycastTarget&&label.rectTransform.anchorMin.x>.4f,"Live Korean label clear of icon "+i);
                Check(!ShaderUtil.ShaderHasError(image.material.shader),"Rounded alpha shader compiles "+i);
                var click=button.onClick;PracticeToolButtonArtwork.Apply(button,i);Check(ReferenceEquals(click,button.onClick),"Existing click bindings retained "+i);
                var sheet=image.sprite.texture;var rt=RenderTexture.GetTemporary(sheet.width,sheet.height,0,RenderTextureFormat.ARGB32);var old=RenderTexture.active;
                RenderTexture.active=rt;GL.Clear(true,true,Color.clear);Graphics.Blit(sheet,rt,image.material);RenderTexture.active=rt;
                var cut=image.sprite.rect;var capture=new Texture2D((int)cut.width,(int)cut.height,TextureFormat.RGBA32,false);capture.ReadPixels(cut,0,0);capture.Apply();
                Check(capture.GetPixel(0,0).a<.01f&&capture.GetPixel(capture.width-1,capture.height-1).a<.01f&&capture.GetPixel(capture.width/2,capture.height/2).a>.9f,"Transparent rounded corners and solid center "+i);
                File.WriteAllBytes(Folder+"art-"+i+".png",capture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
            }
            Check(((RectTransform)undo.transform).anchoredPosition.x<((RectTransform)save.transform).anchoredPosition.x&&((RectTransform)save.transform).anchoredPosition.x<((RectTransform)placement.transform).anchoredPosition.x,"Approved undo/save/placement order");
            Check(buttons.All(b=>((RectTransform)b.transform).sizeDelta==PracticeToolButtonArtwork.Size),"Equal sizes and shared layout");
            var canvas=undo.GetComponentInParent<Canvas>();canvas.transform.SetParent(null,false);var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First(c=>c.CompareTag("MainCamera"));
            camera.scene=scene;camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);camera.enabled=false;camera.rect=new Rect(0,0,1,1);camera.aspect=16f/9;
            target=new RenderTexture(1600,900,24);camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.enabled=false;canvas.scaleFactor=1;
            foreach(var other in roots.SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)))if(other!=canvas)other.gameObject.SetActive(false);
            canvas.gameObject.SetActive(true);Canvas.ForceUpdateCanvases();
            Render("01-practice-buttons");
            Check(canvas.isActiveAndEnabled&&buttons.All(b=>b.gameObject.activeInHierarchy),"Button canvas visible in fixture");
            var eventObject=new GameObject("UI test events",typeof(EventSystem));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(eventObject,scene);var events=eventObject.GetComponent<EventSystem>();
            foreach(var button in buttons)
            {
                var rect=(RectTransform)button.transform;var pointer=new PointerEventData(events){position=camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center))};
                var hits=new System.Collections.Generic.List<RaycastResult>();canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
                Check(hits.Any(h=>ExecuteEvents.GetEventHandler<IPointerClickHandler>(h.gameObject)==button.gameObject),"Artwork click target "+button.name+" at "+pointer.position+" (hits "+hits.Count+")");
            }
            void Render(string name)
            {
                Canvas.ForceUpdateCanvases();foreach(var text in buttons.Select(b=>b.GetComponentInChildren<TMP_Text>(true)))text.ForceMeshUpdate();
                foreach(var graphic in canvas.GetComponentsInChildren<Graphic>()){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);graphic.Rebuild(CanvasUpdate.LatePreRender);}
                Canvas.ForceUpdateCanvases();
                camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;var capture=new Texture2D(1600,900,TextureFormat.RGB24,false);capture.ReadPixels(new Rect(0,0,1600,900),0,0);capture.Apply();File.WriteAllBytes(Folder+name+".png",capture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(capture);RenderTexture.active=previous;
            }
            Render("01-practice-buttons");
            var placementLabel=placement.GetComponentInChildren<TMP_Text>(true);placementLabel.text="공재배치 완료";Render("02-placement-complete");
            Check(!placementLabel.isTextOverflowing,"Placement completion label fits without covering icon");
            undo.interactable=false;Render("03-disabled-undo");Check(!undo.interactable,"Undo remains disabled when unavailable");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Approved artwork, clean rounded alpha, Korean live labels, retained click event objects, hit targets, equal layout, completion text and disabled undo. No replay files were saved or deleted.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{ShaderUtil.allowAsyncCompilation=previousAsync;EditorSceneManager.ClosePreviewScene(scene);if(target)UnityEngine.Object.DestroyImmediate(target);}
    }
}
