using System;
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
using UnityEngine.UI;

[InitializeOnLoad]
public static class CueAccessShopValidation
{
    const string Folder="Logs/CueAccessShop/";
    static CueAccessShopValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Cue Access Shop")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        typeof(DailyCueArt).GetMethod("Reset",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");RenderTexture target=null;
        try
        {
            foreach(var key in new[]{"WalnutHeritage","EbonySilver","RosewoodRoyal","MapleVintage","IvoryClassic"}){
                string gameplay=DailyCueArt.ClassicPrefix+key;
                Check(DailyCueArt.Contains(gameplay),"Classic gameplay artwork retained: "+key);
                Check(CueShopPresentation.DisplayKey(gameplay)=="Gameplay/CueShop/Display/"+key,"Classic uses redesigned shop artwork: "+key);
                Check(Resources.Load<Texture2D>(gameplay)&&Resources.Load<Texture2D>(CueShopPresentation.DisplayKey(gameplay)),"Both classic artwork variants exist: "+key);
            }
            var roots=scene.GetRootGameObjects();
            var view=BottomMenuView.Install(roots.SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single());
            for(var p=view.transform;p;p=p.parent)p.gameObject.SetActive(true);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            void Set(string name,object value)=>typeof(BottomMenuView).GetField(name,flags).SetValue(view,value);
            void Call(string name)=>typeof(BottomMenuView).GetMethod(name,flags).Invoke(view,null);
            Set("shopFilter",2);view.SelectPage(4);
            string[] keys={"AbyssalSoul","OlympianThunder","OceanSovereign","InfernalDemon","DarkKnight","SilverCyborg","CrimsonFlame","Nebula","ThunderGod","Pulsar","BlossomEntwine","SapphirePrism","AmberNoir","Huntsman"};
            string[] names={"어비스 소울","올림피안 썬더","오션 소버린","인페르노 데몬","다크 나이트","실버 사이보그","홍염","성운","뇌신","펄서","꽃덩굴","사파이어 프리즘","앰버 느와르","헌츠맨"};
            var items=keys.Select((key,i)=>new ShopProductData{Id=900+i,Kind="Cue",Name=names[i],Visual="Gameplay/"+(i==6||i==7||i==8?"PremiumCues/":i==9||i==13?"ShopCues/":"DailyCues20261126/")+key,PriceGem=350,Purchasable=true,Revision=1,CueAbility=new CueAbilitySettings{Initial=new[]{50,20,55,50,60}}}).ToArray();
            foreach(var item in items) {
                var grade=CueShopPresentation.Grade(item);item.CueAbility.Grade=grade;
                item.CueAbility.Initial=Enumerable.Repeat(CueAbilitySettings.GradeMinimum(grade),5).ToArray();
                item.CueAbility.Maximum=Enumerable.Repeat(CueAbilitySettings.GradeMaximum(grade),5).ToArray();
            }
            Set("shopProducts",items);Call("DrawShopCards");
            Transform Find(string name)=>view.DesignRoot.GetComponentsInChildren<RectTransform>().FirstOrDefault(r=>r.name==name&&r.gameObject.activeInHierarchy);
            var canvas=view.GetComponentInParent<Canvas>();var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();
            camera.enabled=false;camera.scene=scene;camera.rect=new Rect(0,0,1,1);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            target=new RenderTexture(1672,941,24);camera.targetTexture=target;
            view.Resize();Canvas.ForceUpdateCanvases();Set("shopCuePosition",0f);Call("DrawShopCards");
            void Capture(string name)
            {
                view.Resize();Canvas.ForceUpdateCanvases();
                foreach(var backdrop in view.GetComponentsInChildren<ModalBackdrop>())typeof(ModalBackdrop).GetMethod("Fit",flags).Invoke(backdrop,null);
                foreach(var text in view.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                foreach(var g in view.GetComponentsInChildren<Graphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);g.Rebuild(CanvasUpdate.LatePreRender);}
                Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
                var png=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);png.ReadPixels(new Rect(0,0,target.width,target.height),0,0);png.Apply();File.WriteAllBytes(Folder+name+".png",png.EncodeToPNG());UnityEngine.Object.DestroyImmediate(png);RenderTexture.active=previous;
            }
            Check(items.Count(CueShopPresentation.IsPeriod)==10,"Ten S cues classified");
            Check(Find("S급 전체 사용")&&!Find("BuyCue"),"Period has shared action, no individual purchase");
            Check(Find("ShopCue900")&&!Find("ShopCue910"),"S-only period list");
            Capture("01-period");
            var scroll=Find("ShopCueViewport").GetComponent<ScrollRect>();scroll.horizontalNormalizedPosition=1;scroll.onValueChanged.Invoke(new Vector2(1,0));
            Check(Find("ShopCue909"),"Last S card reachable by scrolling");
            Find("무제한").GetComponent<Button>().onClick.Invoke();
            Check(Find("ShopCue910")&&!Find("ShopCue900"),"Permanent excludes S");
            Check(Find("BuyCue")&&!Find("S급 전체 사용"),"Permanent individual purchase only");
            var card=Find("ShopCue910");
            Check(card.GetComponentsInChildren<TMP_Text>().Count(t=>t.name.StartsWith("CueStatName"))==4,"Four stats, no follow row");
            Check(!card.Find("CueStatHeader"),"No initial/maximum caption on shop card");
            Check(card.Find("CueStatValue0").GetComponent<TMP_Text>().text=="85 / 100","Current/max values");
            Check(card.Find("ProductImage").localEulerAngles.z==0 && !card.Find("ProductImage/AnimatedCueEffects"),"Separate diagonal illustration without rotated gameplay effects");
            Check(card.Find("ProductImage").GetComponent<RawImage>().texture.name.Contains("BlossomEntwine"),"Dedicated display art loaded");
            Check(card.Find("BuyCue").GetComponent<Image>().sprite,"Purchase uses PNG artwork");
            Check(Find("기간").GetComponent<Image>().sprite&&Find("무제한").GetComponent<Image>().sprite,"Both access tabs use PNG artwork");
            Capture("02-permanent");
            void OpenDetail(ShopProductData product)=>typeof(BottomMenuView).GetMethod("ShowPremiumCueProduct",flags).Invoke(view,new object[]{product});
            OpenDetail(items[10]);
            var detail=Find("ShopCueDetailFace").parent;
            Check(Find("ShopCueDetailFace").GetComponent<Image>().sprite.texture.name=="CuePanel","Detail uses textured emerald gradient artwork");
            Check(Find("Title").GetComponent<TMP_Text>().font.name.Contains("Gothic")&&Find("Title").GetComponent<TMP_Text>().fontStyle==FontStyles.Bold,"Detail title uses bold Gothic font");
            Check(Find("GradeWreath")&&!detail.Find("Grade")&&!detail.Find("CloseCueDetails"),"Laurel-only grade and outside-click dismissal");
            Check(!detail.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("무제한")),"No unlimited badges or headings in detail");
            Check(Find("PurchaseExplanation").GetComponent<TMP_Text>().text=="한 번 구매하면 영구 보유","Permanent ownership explanation retained");
            Check(Find("ShopAbilityValue0").GetComponent<TMP_Text>().text=="85 / 100"&&detail.GetComponentsInChildren<TMP_Text>().Count(t=>t.name.StartsWith("ShopAbilityName"))==4,"Four detail abilities retain current/maximum values");
            Check(Find("DetailPriceGem").GetComponent<RawImage>().texture.name=="level-up-Jem"&&Find("BuyCueDetail").GetComponent<Button>().interactable,"Transparent gemstone and available purchase action");
            Capture("03-shop-cue-detail");
            var originalAbility=items[10].CueAbility;
            items[10].CueAbility=new CueAbilitySettings{Grade="C",Initial=new[]{81,65,81,63,25},Maximum=new[]{100,80,99,71,55}};
            items[10].CueSteps=10;
            OpenDetail(items[10]);
            Check(Find("ShopAbilityValue0").GetComponent<TMP_Text>().text=="81 / 100"&&Find("ShopAbilityValue4").GetComponent<TMP_Text>().text=="25 / 55"&&Find("ShopAbilityValue2").GetComponent<TMP_Text>().text=="81 / 99"&&Find("ShopAbilityValue3").GetComponent<TMP_Text>().text=="63 / 71","C-grade shop detail shows raw initial/maximum without grade multiplier or member growth");
            Call("CloseModal");Call("DrawShopCards");
            Check(Find("ShopCue910").Find("CueStatValue0").GetComponent<TMP_Text>().text=="81 / 100","C-grade shop list also shows raw initial/maximum levels");
            Check(items[10].CueAbility.Percent(81)==65,"Gameplay effective C-grade calculation remains unchanged");
            items[10].CueSteps=0;
            items[10].CueAbility=new CueAbilitySettings{Initial=new[]{65,65,65,65},Maximum=new[]{80,80,80,80}};
            OpenDetail(items[10]);
            Check(Find("ShopAbilityValue4").GetComponent<TMP_Text>().text=="100 / 100","Legacy four-entry ability uses full guide without indexing missing fifth maximum");
            Check(Find("ShopAbilityValue0").GetComponent<TMP_Text>().text=="65 / 80","Legacy four-entry ability preserves actual current and maximum");
            items[10].CueAbility=null;OpenDetail(items[10]);
            Check(Find("ShopAbilityValue0").GetComponent<TMP_Text>().text=="— / —","Product without ability data still opens safely");
            items[10].CueAbility=originalAbility;
            items[10].Owned=true;OpenDetail(items[10]);Check(!Find("BuyCueDetail").GetComponent<Button>().interactable,"Owned cue cannot be purchased twice");items[10].Owned=false;
            OpenDetail(items[0]);
            Check(!Find("DetailPriceGem")&&Find("BuyCueDetailLabel").GetComponent<TMP_Text>().text=="S급 전체 사용"&&Find("PurchaseExplanation").GetComponent<TMP_Text>().text!="한 번 구매하면 영구 보유","Period cue uses membership action without permanent ownership claim");
            Capture("04-shop-period-detail");Call("CloseModal");
            var equipment=new MatchEquipmentProfile{Ability=new CueAbilitySettings(),Power=50,FollowThrough=10};
            Check(equipment.FollowScale==equipment.PowerScale&&equipment.EffectiveFollow(1)==.5f,"Actual follow performance uses power");
            var bowls=new CueBowlState();bowls.SetCompleted(equipment.Ability,0);Check(bowls.Completed[1],"Retired follow bowl cannot block growth");
            Check(new CueAbilitySettings{Grade="S"}.Valid(),"S grade valid in shared contract");
            var manifest=Directory.GetFiles("Assets/Resources/Gameplay/CueShop/Display","*.png");
            Check(manifest.Length==51,"All fifty-one dedicated display illustrations present");
            foreach(var path in manifest)Check(DailyCueArt.Load("Gameplay/CueShop/Display/"+Path.GetFileNameWithoutExtension(path)),"Display loads: "+path);
            var gallery=new GameObject("DisplayArtGallery",typeof(RectTransform),typeof(Image));gallery.transform.SetParent(view.DesignRoot,false);
            var galleryRect=(RectTransform)gallery.transform;galleryRect.anchorMin=Vector2.zero;galleryRect.anchorMax=Vector2.one;galleryRect.offsetMin=galleryRect.offsetMax=Vector2.zero;gallery.GetComponent<Image>().color=new Color(.025f,.025f,.03f);
            var font=view.GetComponentsInChildren<TMP_Text>().First().font;
            for(int page=0;page<5;page++) {
                for(int i=gallery.transform.childCount-1;i>=0;i--)UnityEngine.Object.DestroyImmediate(gallery.transform.GetChild(i).gameObject);
                foreach(var path in manifest.OrderBy(p=>p).Skip(page*10).Take(10).Select((path,index)=>(path,index))) {
                    string key=Path.GetFileNameWithoutExtension(path.path);int col=path.index%2,row=path.index/2;
                    var art=new GameObject(key,typeof(RectTransform),typeof(RawImage));art.transform.SetParent(gallery.transform,false);
                    var rect=(RectTransform)art.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(20+col*830,-(30+row*180));
                    var texture=DailyCueArt.Load("Gameplay/CueShop/Display/"+key);float scale=Mathf.Min(790f/texture.width,135f/texture.height);rect.sizeDelta=new Vector2(texture.width,texture.height)*scale;art.GetComponent<RawImage>().texture=texture;
                    var label=new GameObject("Name",typeof(RectTransform),typeof(TextMeshProUGUI));label.transform.SetParent(gallery.transform,false);var labelRect=(RectTransform)label.transform;labelRect.anchorMin=labelRect.anchorMax=labelRect.pivot=new Vector2(0,1);labelRect.anchoredPosition=new Vector2(20+col*830,-(165+row*180));labelRect.sizeDelta=new Vector2(790,30);var text=label.GetComponent<TextMeshProUGUI>();text.font=font;text.text=key;text.fontSize=22;text.color=Color.white;
                }
                Capture("gallery-"+(page+1));
            }
            UnityEngine.Object.DestroyImmediate(gallery);
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
