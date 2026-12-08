using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Sight.Surface.Pavilion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MatchMenuValidation
{
    static MatchMenuValidation(){
        if(File.Exists("Logs/MatchMenu.after-compile")){File.Delete("Logs/MatchMenu.after-compile");File.WriteAllText("Logs/MatchMenu.request","run");}
        EditorApplication.update+=()=>{
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/MatchMenu.request"))return;
        if(File.ReadAllText("Logs/MatchMenu.request").Trim()=="refresh"){File.WriteAllText("Logs/MatchMenu.request","run");AssetDatabase.Refresh();return;}
        File.Delete("Logs/MatchMenu.request");Run();
    };}
    static void Check(bool condition,string label){if(!condition)throw new Exception(label);}
    [MenuItem("Tools/Magic Online/Validate Match Menu")]
    public static void Run()
    {
        Directory.CreateDirectory("Logs/MatchMenu");
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;
        try{
            var go=new GameObject("Match menu preview",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            var camGo=new GameObject("Preview Camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo,scene);
            var camera=camGo.GetComponent<Camera>();camera.scene=scene;camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.10f,.10f);
            target=new RenderTexture(1672,941,24);camera.targetTexture=target;
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();
            int left=0;bool ownTurn=true;var view=MatchMenuView.Open(go.transform,()=>left++,()=>ownTurn);
            Check(left==0,"Opening menu must never leave a match");
            Check(go.GetComponentsInChildren<Button>().Length==3,"Exactly three menu options");
            Render("menu");
            ownTurn=false;Find("Forfeit").onClick.Invoke();
            Check(!go.GetComponentsInChildren<Button>().Any(b=>b.name=="ConfirmForfeit")&&left==0,"Opponent turn cannot open confirmation or leave");
            Check(go.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>{t.ForceMeshUpdate();return t.GetParsedText()==MatchMenuView.ForfeitTurnMessage;}),"Exact opponent-turn notice including styled text");
            var notice=go.transform.Find("MatchMenuOverlay/Design/ForfeitTurnNotice");
            view.ShowForfeit();Check(go.transform.Find("MatchMenuOverlay/Design/ForfeitTurnNotice")==notice,"Repeat clicks reuse one notice");
            Render("forfeit-opponent-turn");
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            double expiry=(double)typeof(MatchMenuView).GetField("forfeitNoticeUntil",flags).GetValue(view);
            Check(expiry-Time.unscaledTimeAsDouble<=3.01&&expiry-Time.unscaledTimeAsDouble>2.5,"Notice lifetime is three unscaled seconds");
            var tick=typeof(MatchMenuView).GetMethod("ExpireForfeitNotice",flags);
            tick.Invoke(view,new object[]{expiry-.01});Check(notice,"Notice remains before three seconds");
            tick.Invoke(view,new object[]{expiry});Check(!notice,"Notice disappears at three seconds");
            Check(go.GetComponentsInChildren<Button>().Length==3,"Menu remains after notification expires");
            ownTurn=true;
            view.ShowForfeit();Check(left==0,"Opening confirmation must not leave");Render("forfeit");
            Find("Cancel").onClick.Invoke();Check(left==0&&!go.transform.Find("MatchMenuOverlay"),"Cancel only closes");
            view.ShowForfeit();ownTurn=false;Find("ConfirmForfeit").onClick.Invoke();
            Check(left==0&&!go.GetComponentsInChildren<Button>().Any(b=>b.name=="ConfirmForfeit"),"Turn change while confirming cannot forfeit");
            Check(go.transform.Find("MatchMenuOverlay/Design/ForfeitTurnNotice"),"Turn change returns to menu with notice");
            ownTurn=true;
            view.ShowForfeit();Find("ConfirmForfeit").onClick.Invoke();Check(left==1,"Confirm invokes leave exactly once");
            view.ShowSettings();
            Check(go.GetComponentsInChildren<Button>().Length==0,"Settings has no title/close/apply buttons");
            var sliders=go.GetComponentsInChildren<Slider>();Check(sliders.Length==2,"Music and game volume sliders");
            foreach(var slider in sliders){float initial=slider.value;foreach(float value in new[]{0f,.3f,.8f,1f}){
                slider.SetValueWithoutNotify(value);Canvas.ForceUpdateCanvases();var corners=new Vector3[4];slider.fillRect.GetWorldCorners(corners);
                Check(Mathf.Abs(corners[2].x-slider.handleRect.TransformPoint(slider.handleRect.rect.center).x)<.1f,"Slider fill follows handle");
            }slider.SetValueWithoutNotify(initial);}
            Render("settings");
            var backdrop=go.GetComponentInChildren<ModalBackdrop>();
            var pointer=new PointerEventData(null){position=new Vector2(-10000,-10000),button=PointerEventData.InputButton.Left};
            backdrop.OnPointerDown(pointer);backdrop.OnPointerClick(pointer);
            Check(!go.transform.Find("MatchMenuOverlay"),"Outside click closes popup");
            var products=new[]{"AurumClassic","MidnightLapis","CrimsonFlame","FrostBloom","AmberNoir"}.Select((key,i)=>new ShopProductData{Id=i+1,Kind="Cue",Owned=true,Name=new[]{"골드 큐","블루 큐","레드 큐","서리 큐","앰버 큐"}[i],Visual="Gameplay/DailyCues20261126/"+key}).ToArray();
            view.PreviewCues(products);Canvas.ForceUpdateCanvases();
            var scroll=go.GetComponentInChildren<ScrollRect>();
            Check(scroll.content.childCount==6,"Owned cues plus basic cue");
            float visible=scroll.viewport.rect.height-3*(MatchMenuView.CueRowHeight+MatchMenuView.CueGap);
            Check(Mathf.Abs(visible-MatchMenuView.CueRowHeight*.5f)<.01f,"Exactly 3.5 rows");
            Check(scroll.vertical&&!scroll.horizontal&&scroll.GetComponent<RectMask2D>(),"Vertical clipped drag list");
            var populate=typeof(MatchMenuGraphic).GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new[]{typeof(VertexHelper)},null);
            void CheckScrollbarBounds(){
                Canvas.ForceUpdateCanvases();
                foreach(var graphic in scroll.verticalScrollbar.GetComponentsInChildren<MatchMenuGraphic>()){
                    var bounds=graphic.rectTransform.rect;
                    using(var vertices=new VertexHelper()){
                        populate.Invoke(graphic,new object[]{vertices});
                        var vertex=UIVertex.simpleVert;
                        for(int i=0;i<vertices.currentVertCount;i++){
                            vertices.PopulateUIVertex(ref vertex,i);var p=vertex.position;
                            Check(p.x>=bounds.xMin-.01f&&p.x<=bounds.xMax+.01f&&p.y>=bounds.yMin-.01f&&p.y<=bounds.yMax+.01f,"Scrollbar mesh stays inside its narrow track/handle");
                        }
                    }
                }
            }
            CheckScrollbarBounds();
            Render("cues");scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
            Check(scroll.content.anchoredPosition.y>0,"Dragging can expose remaining cues");CheckScrollbarBounds();Render("cues-bottom");
            var initialProfile=new MatchEquipmentProfile{CueId=1};var changed=new MatchEquipmentProfile{CueId=2};
            var snapshot=new MatchEquipmentSnapshot{Players=new[]{initialProfile,new MatchEquipmentProfile()},CueSelections=new[]{new MatchCueSelection{Seat=0,FirstShot=4,Profile=changed}}};
            Check(snapshot.ForShot(0,3).CueId==1&&snapshot.ForShot(0,4).CueId==2&&snapshot.Players[0].CueId==1,"Cue changes preserve earlier shots and initial snapshot");
            view.Close();
            File.WriteAllText("Logs/MatchMenu/result.txt","PASS: own-turn-only surrender, opponent-turn notice/exact text, three-second unscaled expiry, repeated-click reuse, confirmation turn recheck, menu routing, confirmation/cancel, outside dismissal, two sliders and fill alignment, 3.5 clipped rows, scroll to final cue, immutable per-shot cue history. Six renders saved.");
            Debug.Log("MatchMenuValidation PASS");
            Button Find(string name)=>go.GetComponentsInChildren<Button>().Single(b=>b.name==name);
            void Render(string name){
                Canvas.ForceUpdateCanvases();foreach(var graphic in go.GetComponentsInChildren<Graphic>()){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);graphic.Rebuild(CanvasUpdate.LatePreRender);}Canvas.ForceUpdateCanvases();camera.Render();
                var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1672,941,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1672,941),0,0);image.Apply();File.WriteAllBytes("Logs/MatchMenu/"+name+".png",image.EncodeToPNG());RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);
            }
        }catch(Exception e){File.WriteAllText("Logs/MatchMenu/result.txt","FAIL: "+e);Debug.LogException(e);throw;}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
