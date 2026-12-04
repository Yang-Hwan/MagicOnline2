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
public static class CueShopPresentationValidation
{
    const string Folder = "Logs/CueShopPresentation/";
    static CueShopPresentationValidation()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Folder + "run.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { File.Delete(Folder + "run.request"); } catch (IOException) { return; }
            Run();
        };
    }

    [MenuItem("Tools/Magic Online/Validate Cue Shop Presentation")]
    public static void Run()
    {
        var scene = default(UnityEngine.SceneManagement.Scene);
        RenderTexture target = null;
        int checks = 0;
        Directory.CreateDirectory(Folder);
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
        try
        {
            scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
            var roots = scene.GetRootGameObjects();
            var menu = BottomMenuView.Install(roots.SelectMany(r => r.GetComponentsInChildren<MainSwipe>(true)).Single());
            menu.transform.parent.gameObject.SetActive(true);
            var canvas = menu.GetComponentInParent<Canvas>();
            var camera = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First();
            camera.scene = scene; camera.enabled = false; camera.rect = new Rect(0, 0, 1, 1);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            target = new RenderTexture(1672, 941, 24); camera.targetTexture = target;
            var events = roots.SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).First();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(string name, object value) => typeof(BottomMenuView).GetField(name, flags).SetValue(menu, value);
            object Call(string name, params object[] args) => typeof(BottomMenuView).GetMethod(name, flags).Invoke(menu, args);
            Transform Find(string name) { var parts = name.Split('/'); var root = menu.DesignRoot.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == parts[0]); return parts.Length > 1 && root ? root.Find(string.Join("/", parts.Skip(1))) : root; }
            void Prepare()
            {
                Canvas.ForceUpdateCanvases(); menu.Resize(); Canvas.ForceUpdateCanvases();
                foreach (var g in menu.GetComponentsInChildren<Graphic>()) { g.SetAllDirty(); g.Rebuild(CanvasUpdate.PreRender); g.Rebuild(CanvasUpdate.LatePreRender); }
                Canvas.ForceUpdateCanvases(); camera.Render();
            }
            void Tap(string name)
            {
                Prepare(); var rect = (RectTransform)Find(name); Check(rect, "Missing " + name);
                var data = new PointerEventData(events) { position = camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)), button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>(); raycaster.Raycast(data, hits);
                Check(hits.Count > 0, "No raycast for " + name);
                var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                Check(handler == rect.gameObject, "Wrong hit target " + name + ": " + handler);
                ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
            }
            void VerifyFaces()
            {
                foreach (var id in new[] { 14, 15, 16, 77, 78, 79, 80 })
                {
                    var card = Find("MessageCard" + id); if (!card) continue;
                    var image = card.Find("MessageFace").GetComponent<RawImage>();
                    Check(image.texture && image.color.a > .99f, "Bundled icon missing: " + id);
                    Check(!card.Find("FacePlaceholder").gameObject.activeSelf, "Placeholder still visible: " + id);
                }
            }
            void Capture(string name)
            {
                var dialog = Find("Modal");
                if (dialog)
                {
                    var face = dialog.GetComponentsInChildren<RawImage>().FirstOrDefault(i => i.name == "MessageFace");
                    if (face)
                    {
                        Check(face.texture && face.color.a > .99f, "Popup must load its own bundled icon");
                        Check(!face.transform.parent.Find("FacePlaceholder").gameObject.activeSelf, "Popup icon placeholder");
                    }
                }
                Prepare(); var previous = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(1672, 941, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1672, 941), 0, 0); image.Apply();
                File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image); RenderTexture.active = previous;
            }
            Set("shopFilter", 2); menu.SelectPage(4);
            var products = Enumerable.Range(0, 46).Select(i => new ShopProductData {
                Id = 20000 + i, Kind = "Cue", Name = i == 0 ? "뇌신 큐" : "큐대 " + (i + 1),
                Visual = "Gameplay/PremiumCues/ThunderGod", PriceGem = 100 + i, Revision = 1,
                Purchasable = i != 2, Owned = i == 1, CueTimeMin = 20, CueTimeMax = 40,
                CueAbility = new CueAbilitySettings { Grade = "B", Initial = new[] {60,50,40,50,60}, Maximum = new[] {80,90,70,80,90} }
            }).ToArray();
            Set("shopProducts", products); Call("DrawShopCards"); Prepare();
            var scroll = Find("ShopCueViewport").GetComponent<ScrollRect>();
            Check(scroll.horizontal && !scroll.vertical, "Horizontal cue list");
            Check(scroll.viewport.rect.width < 2 * 1000 && scroll.viewport.rect.width > 1000, "One full long card and partial neighbor");
            Check(scroll.content.childCount == 3, "Initial virtualization window");
            Check(!Find("CueDetails") && !Find("CueArtworkDetails") && !Find("CueStatLegend") && !Find("CueCatalogPosition"), "No details, count or legend");
            Check(Find("ShopStatus").GetComponent<TMP_Text>().text == "", "No helper footer");
            Check(Find("ShopCue20001").Find("BuyCue").GetComponent<Button>().interactable == false, "Owned disabled");
            Check(Find("ShopCue20002").Find("BuyCue").GetComponent<Button>().interactable == false, "Unavailable disabled");
            for (int i = 0; i < 5; i++)
            {
                Check(Find("CueStatValue" + i) && Find("CueStatMaximum" + i), "Current and maximum present: " + i);
                Check(Find("CueStatMaximum" + i).GetComponent<TMP_Text>().text.StartsWith("최대 "), "Maximum is plain numeric label");
            }
            Capture("01-cue-list");
            void DragAt(ScrollRect expected, RectTransform origin, float delta)
            {
                Prepare();
                var start = (Vector2)camera.WorldToScreenPoint(origin.TransformPoint(origin.rect.center));
                var data = new PointerEventData(events) { position = start, pressPosition = start, button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>(); raycaster.Raycast(data, hits);
                Check(hits.Count > 0, "Drag has raycast hit");
                data.pointerPressRaycast = hits[0]; data.pointerCurrentRaycast = hits[0];
                var handler = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
                Check(handler == expected.gameObject, "Drag routes to correct independent ScrollRect");
                ExecuteEvents.Execute(handler, data, ExecuteEvents.initializePotentialDrag);
                ExecuteEvents.Execute(handler, data, ExecuteEvents.beginDragHandler);
                data.position = start + new Vector2(delta, 0); data.delta = new Vector2(delta, 0);
                ExecuteEvents.Execute(handler, data, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(handler, data, ExecuteEvents.endDragHandler);
                expected.StopMovement(); Prepare();
            }
            DragAt(scroll, (RectTransform)Find("BuyCue"), -300);
            Check(scroll.content.anchoredPosition.x < -100, "Left drag from purchase button moves list");
            Check(!Find("Modal"), "Drag does not open purchase");
            float left = scroll.content.anchoredPosition.x;
            DragAt(scroll, scroll.viewport, 200);
            Check(scroll.content.anchoredPosition.x > left + 50, "Right drag returns list");
            scroll.horizontalNormalizedPosition = 0; scroll.SendMessage("LateUpdate"); Prepare();
            Tap("NextCue"); Check(scroll.horizontalNormalizedPosition > 0, "Next arrow");
            Tap("PreviousCue"); Check(scroll.horizontalNormalizedPosition < .001f, "Previous arrow");
            for (int i = 0; i < products.Length; i++)
            {
                scroll.horizontalNormalizedPosition = i / 45f; scroll.SendMessage("LateUpdate");
                Check(Find("ShopCue" + products[i].Id), "Reachable cue " + i);
                Check(scroll.content.childCount <= 5, "Bounded live cards " + i);
            }
            Prepare(); Capture("02-cue-last");
            Check(scroll.horizontalScrollbar.size < 1, "Scrollbar reflects overflow");
            Call("DrawShopCards"); Prepare();
            scroll = Find("ShopCueViewport").GetComponent<ScrollRect>();
            Check(scroll.horizontalNormalizedPosition > .999f, "Position persists after redraw");
            scroll.SendMessage("LateUpdate");
            scroll.horizontalNormalizedPosition = 0; scroll.SendMessage("LateUpdate"); Prepare();
            Tap("ShopCue20000/BuyCue"); Check(Find("Modal"), "Purchase button opens dialog (login guard in editor)"); Call("CloseModal");
            void CheckPurchase(ShopProductData product, string artwork, string capture)
            {
                Call("ConfirmEquipmentShopPurchase", product); Prepare();
                var dialog = Find("Modal");
                Check(Find("PurchaseName").GetComponent<TMP_Text>().text == product.Name, "Purchase product name");
                Check(Find("PurchasePrice").GetComponent<TMP_Text>().text.Contains(product.PriceGem.ToString()), "Catalog purchase price");
                Check(Find(artwork).GetComponent<RawImage>().texture, "Purchase artwork loaded");
                Check(Find("PurchaseBalance") && !dialog.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("최대 ")), "Purchase balance without detailed stats");
                Check(Find("ConfirmEquipmentPurchase").GetComponent<Button>().interactable, "Confirm enabled");
                Capture(capture);
                Set("shopBuying", true); Tap("ConfirmEquipmentPurchase");
                Check(Find("Modal"), "Busy guard ignores repeated confirmation"); Set("shopBuying", false);
                Tap("CancelEquipmentPurchase"); Check(!Find("Modal"), "Cancel closes purchase");
            }
            CheckPurchase(products[0], "PurchaseCue", "03-cue-purchase");
            var emotionKeys = new[] { "Neutral", "Smile", "Joy", "Angry", "Annoyed", "Sad", "Frustrated", "Thanks", "Sorry" };
            var labels = new[] { "기본", "미소", "환희", "분노", "짜증", "슬픔", "좌절", "감사", "사과" };
            var character = new ShopProductData { Id = 100, Kind = "Character", Name = "무림인", PriceGem = 120, Purchasable = true,
                Emotions = emotionKeys.Select((e, j) => new ShopEmotionData { Code = labels[j], Asset = "Gameplay/ShopCharacters/MartialArtist/" + e }).ToArray() };
            Set("shopFilter", 3); menu.SelectPage(4); Set("shopProducts", new[] { character }); Call("DrawShopCards"); Prepare();
            Tap("BuyCharacter100"); Check(Find("Modal"), "Character purchase button opens guarded dialog"); Call("CloseModal");
            CheckPurchase(character, "PurchasePortrait", "04-character-purchase");
            foreach(string key in new[]{"Huntsman","Inferno","Pulsar","Seraphim"})
            {
                var legacy=new ShopProductData{Id=99000,Kind="Cue",Name=key,Visual="Gameplay/ShopCues/"+key,PriceGem=100,Purchasable=true};
                Set("shopFilter",2);menu.SelectPage(4);Set("shopProducts",new[]{legacy});Call("DrawShopCards");Prepare();
                var art=Find("ShopCue99000").Find("ProductImage").GetComponent<RawImage>();
                Check(art.uvRect==new Rect(1,0,-1,1),key+" list grip left");Capture("direction-"+key);
                Call("ConfirmEquipmentShopPurchase",legacy);Prepare();
                Check(Find("PurchaseCue").GetComponent<RawImage>().uvRect==new Rect(1,0,-1,1),key+" purchase grip left");Call("CloseModal");
            }
            Set("shopFilter", 2); menu.SelectPage(4); Set("shopProducts", new[] { products[0] }); Call("DrawShopCards"); Prepare();
            Check(Find("ProductImage").GetComponent<RawImage>().uvRect==new Rect(0,0,1,1),"Normal cue orientation preserved");
            Check(!Find("NextCue") && !Find("PreviousCue"), "Single cue has no arrows");
            Set("shopProducts", Array.Empty<ShopProductData>()); Call("DrawShopCards"); Prepare();
            Check(Find("ShopStatus").GetComponent<TMP_Text>().text.Contains("없습니다"), "Empty cue catalog");
            File.WriteAllText(Folder + "result.txt", "PASS: " + checks + " checks. Cue drag left/right through raycast, 46-item virtualization, arrows, redraw, five current/max stats, both purchase renders, prices, artwork, cancel and busy guard. No purchases sent; confirmation submission not exercised.");
        }
        catch (Exception e) { File.WriteAllText(Folder + "result.txt", e.ToString()); Debug.LogException(e); }
        finally
        {
            if (target) UnityEngine.Object.DestroyImmediate(target);
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
