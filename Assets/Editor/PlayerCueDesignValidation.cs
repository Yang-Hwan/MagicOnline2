using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class PlayerCueDesignValidation
{
    const string Folder="Logs/PlayerCueDesign/";
    static PlayerCueDesignValidation(){EditorApplication.update+=()=>{
        if(File.Exists(Folder+"refresh.request")&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode){File.Delete(Folder+"refresh.request");AssetDatabase.Refresh();return;}
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Player Cue Design")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;RenderTexture target=null;
        void Check(bool value,string label){if(!value)throw new Exception(label);checks++;}
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        try
        {
            var roots=scene.GetRootGameObjects();
            var view=BottomMenuView.Install(roots.SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single());
            for(var t=view.transform;t;t=t.parent)t.gameObject.SetActive(true);
            void Set(string name,object value)=>typeof(BottomMenuView).GetField(name,flags).SetValue(view,value);
            object Call(string name,params object[] args)=>typeof(BottomMenuView).GetMethod(name,flags).Invoke(view,args);
            Transform Find(string name)=>view.DesignRoot.GetComponentsInChildren<RectTransform>().FirstOrDefault(r=>r.name==name&&r.gameObject.activeInHierarchy);
            var canvas=view.GetComponentInParent<Canvas>();
            var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();camera.enabled=false;camera.scene=scene;camera.rect=new Rect(0,0,1,1);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            target=new RenderTexture(1672,941,24);camera.targetTexture=target;
            var events=roots.SelectMany(r=>r.GetComponentsInChildren<EventSystem>(true)).First();var raycaster=canvas.GetComponent<GraphicRaycaster>();
            void Prepare()
            {
                view.Resize();Canvas.ForceUpdateCanvases();
                foreach(var backdrop in view.GetComponentsInChildren<ModalBackdrop>())typeof(ModalBackdrop).GetMethod("Fit",flags).Invoke(backdrop,null);
                foreach(var text in view.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                foreach(var graphic in view.GetComponentsInChildren<Graphic>()){graphic.SetAllDirty();graphic.Rebuild(CanvasUpdate.PreRender);graphic.Rebuild(CanvasUpdate.LatePreRender);}
                Canvas.ForceUpdateCanvases();camera.Render();
            }
            void Capture(string name)
            {
                Prepare();Prepare();var previous=RenderTexture.active;RenderTexture.active=target;
                var png=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);png.ReadPixels(new Rect(0,0,target.width,target.height),0,0);png.Apply();File.WriteAllBytes(Folder+name+".png",png.EncodeToPNG());UnityEngine.Object.DestroyImmediate(png);RenderTexture.active=previous;
            }
            void Tap(Transform control)
            {
                Prepare();var rect=(RectTransform)control;
                var data=new PointerEventData(events){position=camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)),button=PointerEventData.InputButton.Left};
                var hits=new List<RaycastResult>();raycaster.Raycast(data,hits);Check(hits.Count>0,"Control is raycastable: "+control.name);
                var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);Check(handler==control.gameObject,"Correct click target: "+control.name);
                ExecuteEvents.Execute(handler,data,ExecuteEvents.pointerClickHandler);
            }
            Call("OpenPlayerPage",0);
            string[] keys={"ScarletHeart","BlossomEntwine","AmberNoir","SapphirePrism","FrostBloom","GoldenTiger","WalnutHeritage"};
            string[] names={"스칼렛 하트","꽃덩굴","앰버 느와르","사파이어 프리즘","프로스트 블룸","황금 호랑이","월넛 헤리티지"};
            var items=keys.Select((key,i)=>new ShopProductData{Id=700+i,Kind="Cue",Name=names[i],Visual="Gameplay/DailyCues20261126/"+key,Owned=true,Equipped=i==0,CuePending=35,CueAbility=new CueAbilitySettings{Initial=new[]{85,85,85,85,85},Maximum=new[]{100,100,100,100,100}},CueBowls=new CueBowlState()}).ToArray();
            items[1].CueBowls.Filled=new[]{20,0,30,8,0};items[1].CueBowls.Drunk[4]=true;
            Set("playerItems",items);
            Set("playerInformation",new MatchPlayerInfo{Nickname="타이거우즈20",Level=12,LevelProgress=680,TotalPrize=30000000,Total=new PlayerRecord{Wins=60,Losses=40},ThreeBall=new PlayerRecord{Wins=38,Losses=22},FourBall=new PlayerRecord{Wins=22,Losses=18}});
            Call("DrawPlayerHeader");Call("DrawPlayerRecords");Call("DrawPlayerLocker");Prepare();
            var first=Find("PlayerCue700");var flower=Find("PlayerCue701");
            Check(first&&flower,"Owned cue cards generated from production menu");
            Check(first.Find("GradeWreath").GetComponent<Image>().sprite,"Laurel grade artwork on owned card");
            Check(((RectTransform)first).rect.width<500,"Compact three-card list");
            Check(first.Find("EquipState").GetComponent<TMP_Text>().text=="장착중"&&!flower.Find("EquipState"),"Equipped status only on equipped cue");
            Check(!first.Find("DetailHint")&&!first.Find("BuyCue")&&!first.Find("EquipCue"),"No detail hint, purchase or equip action on list");
            Check(!flower.GetComponentsInChildren<TMP_Text>().Any(t=>new[]{"파워","조준","스핀","시간","장착하기"}.Any(s=>t.text.Contains(s))),"No ability or equip labels on list");
            var badge=(RectTransform)flower.Find("GrowthNotice");
            Check(badge&&badge.anchoredPosition.x>300&&badge.anchoredPosition.y< -170,"Growth status anchored bottom-right");
            Check(!first.Find("GrowthNotice"),"No growth badge without an eligible visible ability");
            var artwork=flower.Find("CueSkin").GetComponent<RawImage>();
            Check(artwork.texture&&artwork.texture.name.StartsWith("Gameplay/CueShop/Display/"),"Independent diagonal display illustration");
            Check(!flower.Find("CueSkin/AnimatedCueEffects"),"No gameplay skin effects attached to marketing art");
            Check(Find("LockerCueFace").GetComponent<Image>().sprite&&Find("LockerMessagesFace").GetComponent<Image>().sprite,"Both locker tabs use rounded image art");
            Capture("01-owned-cues");
            var scroll=Find("CueViewport").GetComponent<ScrollRect>();Check(scroll.horizontal&&!scroll.vertical,"Horizontal drag preserved");
            scroll.horizontalNormalizedPosition=1;scroll.onValueChanged.Invoke(new Vector2(1,0));Prepare();Check(scroll.content.anchoredPosition.x< -1000,"Later owned cards reachable");
            scroll.horizontalNormalizedPosition=0;scroll.onValueChanged.Invoke(Vector2.zero);Prepare();
            Tap(flower.Find("CueDetails"));var dialog=Find("CueDetailCard");Check(dialog,"Card opens detail modal");
            var growth=dialog.Find("GrowthPanel");
            Check(dialog.Find("Face").GetComponent<Image>().sprite.texture.name=="CuePanel","Textured gradient background image");
            Check(dialog.Find("GradeWreath").GetComponent<Image>().sprite,"Laurel grade artwork in details");
            foreach(int stat in new[]{0,4,2,3})Check(growth.Find("AbilityIcon"+stat).GetComponent<Image>().sprite,"Ability icon: "+stat);
            Check(dialog.Find("EquipCueLabel").GetComponent<TMP_Text>().text=="장착하기","Unequipped cue has equip action");
            Check(growth.GetComponentsInChildren<TMP_Text>().Count(t=>t.name.StartsWith("StatLevel"))==4&&!growth.Find("StatLevel1"),"Four unified abilities");
            Check(growth.Find("StatCurrent0").GetComponent<TMP_Text>().text=="85 / 100","Current / maximum values");
            Check(growth.Find("DrinkBowl0").GetComponent<Button>().interactable&&growth.Find("DrinkBowl2").GetComponent<Button>().interactable,"Eligible individual growth enabled");
            Check(!growth.Find("DrinkBowl4").GetComponent<Button>().interactable&&growth.Find("DrinkBowl4Label").GetComponent<TMP_Text>().text=="완료","Consumed growth marked complete");
            Check(!growth.Find("DrinkBowl3").GetComponent<Button>().interactable,"Incomplete point counter cannot grow");
            Check(growth.Find("GrowAll").GetComponent<Button>().interactable,"Grow-all enabled for ready abilities");
            Check(growth.Find("CueRoundProgress").GetComponent<TMP_Text>().text=="진도 35 / 100","Round progress preserved");
            Check(Mathf.Abs(((RectTransform)growth.Find("CueRoundFill")).rect.width-650*.35f)<1,"Round progress fill uses updated layout");
            Check(items[1].CueBowls.Filled[0]==20&&items[1].CueBowls.Filled[2]==30,"Opening details does not consume growth points");
            Capture("02-cue-details");
            Call("ClosePlayerDialog");Call("OpenPlayerCue",items[0]);Check(Find("EquipCueLabel").GetComponent<TMP_Text>().text=="장착해제","Equipped cue retains unequip action");
            Call("ClosePlayerDialog");items[1].CueBowls.Auto=true;Call("OpenPlayerCue",items[1]);
            Check(Find("AutoPolicy")&&!Find("GrowAll").GetComponent<Button>().interactable,"Automatic growth policy retained");
            Check(CueRows().All(b=>!b.interactable),"Manual actions disabled in automatic mode");Capture("03-automatic-growth");
            IEnumerable<Button> CueRows()=>new[]{0,4,2,3}.Select(i=>Find("DrinkBowl"+i).GetComponent<Button>());
            Call("ClosePlayerDialog");items[1].CueBowls.Auto=false;items[1].CueSteps=100;Call("OpenPlayerCue",items[1]);
            Check(Find("CueRoundProgress").GetComponent<TMP_Text>().text.Contains("MAX")&&!Find("GrowAll").GetComponent<Button>().interactable,"Max-level completion preserved");
            Check(CueRows().All(b=>!b.interactable),"No growth beyond maximum");Capture("04-max-level");
            Call("ClosePlayerDialog");items[1].CueSteps=0;Set("playerSaving",true);Call("OpenPlayerCue",items[1]);
            Check(!Find("EquipCue").GetComponent<Button>().interactable&&!Find("GrowAll").GetComponent<Button>().interactable&&CueRows().All(b=>!b.interactable),"In-flight request disables repeated mutations");
            Call("ClosePlayerDialog");Set("playerSaving",false);Call("DrawPlayerLocker");Tap(Find("LockerMessages"));Check(Find("EmptyMessages"),"Messages tab preserved");Tap(Find("LockerCue"));Check(Find("PlayerCue700"),"Return to owned cues preserved");
            // During play-mode redraw, old same-name children survive until end of frame.
            var oldScroll=Find("CueViewport").GetComponent<ScrollRect>();
            var oldThumb=(RectTransform)Find("CueScrollThumb");
            oldScroll.gameObject.SetActive(false);oldThumb.gameObject.SetActive(false);
            Call("DrawPlayerCues");
            var newScroll=Find("CueViewport").GetComponent<ScrollRect>();
            var newThumb=(RectTransform)Find("CueScrollThumb");
            newScroll.onValueChanged.Invoke(new Vector2(1,0));
            Check(newThumb!=oldThumb&&newThumb.anchoredPosition.x>460,"Redraw scroll updates its own thumb despite stale same-name child");
            UnityEngine.Object.DestroyImmediate(oldThumb.gameObject);
            newScroll.onValueChanged.Invoke(Vector2.zero);
            Check(Mathf.Approximately(newThumb.anchoredPosition.x,460),"Destroyed previous thumb cannot break new scroll callback");
            newScroll.gameObject.SetActive(false);newScroll.onValueChanged.Invoke(Vector2.one);
            Check(Mathf.Approximately(newThumb.anchoredPosition.x,460),"Inactive scroll callback is ignored after leaving screen");
            var chatRoot=new GameObject("ChatLayoutValidation",typeof(RectTransform));
            chatRoot.transform.SetParent(view.DesignRoot,false);
            var chatRect=(RectTransform)chatRoot.transform;chatRect.sizeDelta=new Vector2(1672,941);
            var chat=chatRoot.AddComponent<Assets.Scripts.Sight.Surface.Pavilion.MatchEquipmentChat>();
            var chatType=chat.GetType();
            void ChatSet(string name,object value)=>chatType.GetField(name,flags).SetValue(chat,value);
            ChatSet("font",view.GetComponentsInChildren<TMP_Text>().First().font);
            var rounded=(Sprite)chatType.GetMethod("CreateRoundedSprite",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);ChatSet("rounded",rounded);
            var avatar=new GameObject("Avatar",typeof(RectTransform));avatar.transform.SetParent(chatRoot.transform,false);
            var avatarRect=(RectTransform)avatar.transform;avatarRect.sizeDelta=new Vector2(110,100);avatarRect.anchoredPosition=new Vector2(-650,380);ChatSet("ownAvatar",avatarRect);
            var messages=Enumerable.Range(0,30).Select(i=>"메시지 "+(i+1)).ToArray();
            var packs=Enumerable.Range(0,5).Select(i=>new MatchMessagePack{Name="묶음 "+(i+1),Indices=Enumerable.Range(i*6,6).ToArray()}).ToArray();
            chatType.GetMethod("DrawPacks",flags).Invoke(chat,new object[]{new MatchEquipmentProfile{Messages=messages,MessagePacks=packs}});
            var popup=(RectTransform)chatRoot.transform.Find("EquippedChatMenu");
            Check(popup&&popup.rect.width<=chatRect.rect.width,"Five-pack popup fits the gameplay panel");
            Check(popup.GetComponentsInChildren<TMP_Text>().Count(t=>t.name=="Name")==5,"Five message packs visible together");
            Check(popup.GetComponentsInChildren<Button>().Length==30&&!popup.Find("이전")&&!popup.Find("다음"),"Thirty messages available without pack pagination");
            foreach(var rows in popup.GetComponentsInChildren<RectTransform>().Where(r=>r.name=="Rows"))Check(rows.rect.height>=270,"Six rows fit without vertical scrolling");
            ChatSet("rounded",null);UnityEngine.Object.DestroyImmediate(chatRoot);UnityEngine.Object.DestroyImmediate(rounded.texture);UnityEngine.Object.DestroyImmediate(rounded);
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Owned cards, detail actions, automatic/completed/busy states and scroll remain functional.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
