using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MessageShopValidation
{
    const string Folder = "Logs/MessageShop/";
    static MessageShopValidation()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Folder + "run.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Folder + "run.request"); Run();
        };
    }

    [MenuItem("Tools/Magic Online/Validate Message Shop")]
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
            Transform Find(string name) => menu.DesignRoot.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == name);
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
            menu.SelectPage(4); Set("shopFilter", 4); Call("Shop");
            var names = new[] { "기본형", "카리스마", "영화광", "비아냥", "핑계쟁이", "부처", "현실도피" };
            var ids = new long[] { 14, 15, 16, 77, 78, 79, 80 };
            var messages = new[] { "어 공 열렸다, 고맙다", "치기 힘들텐데, 풀어보시오", "이건 내 인생 샷이다", "이걸 풀어내시네, 인정합니다", "오, 공 진짜 잘 보셨네요", "회전이 끝까지 살아있었네요." };
            var products = names.Select((n, i) => new ShopProductData { Id = ids[i], Kind = "MessagePack", Name = n, Personality = n,
                Messages = messages, Thumbnail = i % 2 == 0 ? null : "/shop-images/uploads/missing-on-another-device.png",
                PriceGem = i == 0 ? 0 : 10, Owned = i == 0 || i == 2, Purchasable = true, Revision = 1 }).ToArray();
            Check(MessagePackFaceArt.ResourceKey("카리스마", "다른 상품명") == "Gameplay/MessagePackFaces/Charisma", "Personality-based mapping");
            Check(MessagePackFaceArt.ResourceKey("", "카리스마") == "Gameplay/MessagePackFaces/Charisma", "Product-name fallback");
            Check(MessagePackFaceArt.Load("알 수 없는 유형", "알 수 없는 상품") == null, "Unknown type does not show unrelated icon");
            Set("shopProducts", products); Call("DrawShopCards"); VerifyFaces(); Prepare();
            Check(Find("MessageDetails").childCount == 0, "Details must start empty");
            var scroll = Find("MessageViewport").GetComponent<ScrollRect>();
            Check(scroll.horizontal && !scroll.vertical && scroll.content.childCount == 7, "Seven horizontal cards");
            Check(Mathf.Abs(scroll.viewport.rect.width - (4 * 354 + 3 * 18)) < .01f, "Exactly four cards fit");
            Check(scroll.horizontalScrollbar.handleRect.rect.width < 552 && scroll.horizontalScrollbar.handleRect.rect.width > 200, "Scroll thumb matches viewport fraction");
            Check(!Find("BuyMessage14").GetComponent<Button>().interactable && Find("BuyMessage15").GetComponent<Button>().interactable, "Owned purchase guard");
            Check(!Find("MessageCard14").GetComponentsInChildren<TMP_Text>().Any(t => t.text == "보유 중" && t.rectTransform.anchoredPosition.y > -260), "No top owned badge");
            Check(!menu.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("좌우로 드래그") || t.text.Contains("카드를 누르면")), "No helper text");
            Capture("01-unselected");
            Tap("SelectMessage15");
            Check(Enumerable.Range(0, 6).All(i => Find("MessageText" + i)), "Six messages visible");
            Check(!Find("Modal"), "Card selection does not open purchase popup");
            Capture("02-selected");
            Tap("NextMessage"); Check(scroll.horizontalNormalizedPosition > 0, "Next arrow scrolls");
            var dataDrag = new PointerEventData(events) { position = new Vector2(1000, 400), pressPosition = new Vector2(1000, 400), button = PointerEventData.InputButton.Left };
            scroll.OnInitializePotentialDrag(dataDrag); scroll.OnBeginDrag(dataDrag);
            dataDrag.position = new Vector2(500, 400); scroll.OnDrag(dataDrag); scroll.OnEndDrag(dataDrag);
            Check(scroll.content.anchoredPosition.x < 0 && !Find("Modal"), "Dragging moves content without buying");
            scroll.horizontalNormalizedPosition = 1; Prepare(); Tap("SelectMessage80");
            Check(Find("DetailTitle").GetComponent<TMP_Text>().text.Contains("현실도피"), "Last pack reachable");
            scroll.horizontalNormalizedPosition = 0; scroll.StopMovement(); Tap("SelectMessage15");
            Call("ConfirmMessageShopPurchase", products[1]);
            Check(Find("ConfirmMessagePurchase") && Find("CancelMessagePurchase"), "Confirmation actions");
            Check(!Find("Modal").GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("보유 보석") || t.text.Contains("구매 후 잔액")), "Simplified confirmation");
            Check(Find("PurchasePrice").GetComponent<TMP_Text>().text.Contains("10"), "Actual price shown");
            Capture("03-confirm"); Tap("CancelMessagePurchase"); Check(!Find("Modal"), "Cancel dismisses");
            Call("ShowMessageShopResult", products[1], null, "보석이 부족합니다.");
            Check(Find("PurchaseNotice").GetComponent<TMP_Text>().text == "보석이 부족합니다.", "Insufficient gems notice");
            Capture("04-insufficient"); Tap("MessageResultOk");
            products[1].Owned = true; Call("DrawShopCards"); VerifyFaces();
            Check(!Find("BuyMessage15").GetComponent<Button>().interactable, "Purchased pack becomes owned");
            Check(Find("DetailTitle").GetComponent<TMP_Text>().text.Contains("카리스마"), "Selection persists on purchase redraw");
            Call("ShowMessageShopResult", products[1], new ShopPurchaseResult { ProductId = 15, PaidGem = 10, BalanceGem = 3230 }, "");
            Capture("05-complete"); Tap("MessageResultOk"); Capture("06-owned");
            menu.SelectPage(4); Check(Find("MessageDetails") == null, "Reentry waits for catalog");
            Set("shopProducts", products); Call("DrawShopCards");
            Check(Find("MessageDetails").childCount == 0, "Reentry clears selection");
            var custom = new GameObject("Custom icon verification", typeof(RectTransform));
            custom.transform.SetParent(menu.DesignRoot, false);
            Call("DrawMessageFace", new ShopProductData { Name = "기본형", Personality = "기본형", Thumbnail = "Gameplay/MessagePackFaces/Serene" }, custom.transform, 0f, 0f, 100f);
            Check(custom.transform.Find("MessageFace").GetComponent<RawImage>().texture == Resources.Load<Texture2D>("Gameplay/MessagePackFaces/Basic"), "Approved built-in artwork is not replaced by stale catalog thumbnails");
            UnityEngine.Object.DestroyImmediate(custom);
            custom = new GameObject("Additional personality verification", typeof(RectTransform));
            custom.transform.SetParent(menu.DesignRoot, false);
            Call("DrawMessageFace", new ShopProductData { Name = "추가 유형", Personality = "추가 유형", Thumbnail = "Gameplay/MessagePackFaces/Serene" }, custom.transform, 0f, 0f, 100f);
            Check(custom.transform.Find("MessageFace").GetComponent<RawImage>().texture == Resources.Load<Texture2D>("Gameplay/MessagePackFaces/Serene"), "Additional personalities retain configured thumbnails");
            UnityEngine.Object.DestroyImmediate(custom);
            File.WriteAllText(Folder + "result.txt", "PASS: " + checks + " checks; approved built-in artwork priority, additional personality thumbnails, UI raycasts, four-card viewport, horizontal drag, seven packs, six messages, ownership, confirmation, cancellation, success and insufficient-balance notice. No network purchases sent.");
        }
        catch (Exception e) { File.WriteAllText(Folder + "result.txt", e.ToString()); Debug.LogException(e); }
        finally
        {
            if (target) UnityEngine.Object.DestroyImmediate(target);
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
