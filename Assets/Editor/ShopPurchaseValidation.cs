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
public static class ShopPurchaseValidation
{
    const string Folder = "Logs/ShopPurchase/";
    static ShopPurchaseValidation()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Folder + "run.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { File.Delete(Folder + "run.request"); } catch (IOException) { return; }
            Run();
        };
    }

    [MenuItem("Tools/Magic Online/Validate Shop Purchase Dialogs")]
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
            Set("shopFilter",2);menu.SelectPage(4);
            var products=new[]{
                new ShopProductData{Id=1,Kind="Cue",Name="스팀 레전드 큐",PriceGem=100,Purchasable=true,Visual=DailyCueArt.Prefix+"SteamLegend",CueAbility=new CueAbilitySettings()},
                new ShopProductData{Id=2,Kind="Character",Name="베테랑",PriceGem=100,Purchasable=true,Emotions=new[]{new ShopEmotionData{Code="기본",Asset="Gameplay/ShopCharacters/Wanderer/Neutral"}}},
                new ShopProductData{Id=3,Kind="MessagePack",Name="카리스마 메시지묶음",Personality="카리스마",PriceGem=100,Purchasable=true,Messages=new[]{"좋아요!","잘했어요!"}},
                new ShopProductData{Id=4,Kind="CoinPack",Name="코인 주머니",PriceGem=100,Purchasable=true,CoinAmount=10000,CoinBonus=1000}};
            foreach(var product in products)
            {
                Call("ConfirmUnifiedShopPurchase",product);Prepare();
                Check(Find("ProductShowcase") && Find("PurchaseBalance"),"Confirmation artwork/balance missing");
                Check(Find("ConfirmEquipmentPurchase").GetComponent<Button>().interactable,"Confirmation disabled");
                Check(Find("PurchasePrice").GetComponent<TMP_Text>().text=="100","Wrong price");
                Capture(product.Kind+"-confirm");Tap("CancelEquipmentPurchase");
                Check(!Find("Modal"),"Cancel did not dismiss");
                var receipt=new ShopPurchaseResult{ProductId=product.Id,PaidGem=100,BalanceGem=245,GrantedCoin=product.Kind=="CoinPack"?11000:0,BalanceCoin=21000};
                Call("ShowUnifiedShopResult",product,receipt,"");Prepare();
                Check(Find("PurchaseBalance").GetComponent<TMP_Text>().text=="245","Receipt balance not authoritative");
                Check(Find("SuccessBadge"),"Success indicator missing");
                if(product.Kind=="CoinPack")Check(Find("PurchaseContents").GetComponent<TMP_Text>().text.Contains("11,000"),"Granted coins missing");
                Capture(product.Kind+"-complete");Tap("PurchaseResultOk");
                receipt.AlreadyProcessed=true;Call("ShowUnifiedShopResult",product,receipt,"");
                Check(Find("PurchaseAdded").GetComponent<TMP_Text>().text.Contains("추가 결제되지"),"Recovered receipt misrepresented");Call("CloseModal");
            }
            Call("ShowUnifiedShopResult",products[0],null,"보석이 부족합니다.");Capture("insufficient");Tap("PurchaseResultOk");
            Call("ShowUnifiedShopResult",products[0],null,"구매 결과를 확인하지 못했습니다. 상점에서 구매 결과 확인을 눌러 주세요.");Capture("pending");Tap("PurchaseResultOk");
            Call("ShowShopPurchaseNotice","구매 확인 중","구매 결과를 확인하고 있습니다…",false);Capture("processing");
            Check(!Find("ConfirmEquipmentPurchase") && !Find("PurchaseResultOk"),"Processing offers duplicate submission");Call("CloseModal");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks; four product confirmation/success, receipt balances, cancel/OK raycasts, recovered receipt, error/pending/processing. No purchase requests.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally {if(target)UnityEngine.Object.DestroyImmediate(target);if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);}
    }
}
