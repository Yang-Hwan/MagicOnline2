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
public static class SteamCueAnimationValidation
{
    const string Folder = "Logs/SteamCueAnimation/";
    static SteamCueAnimationValidation()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Folder + "run.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { File.Delete(Folder + "run.request"); } catch (IOException) { return; }
            Run();
        };
    }

    [MenuItem("Tools/Magic Online/Validate Steam Cue Animation")]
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
            var product = new ShopProductData { Id = 99001, Kind = "Cue", Name = "스팀 레전드 큐", Visual = DailyCueArt.Prefix + "SteamLegend", PriceGem = 100, Purchasable = true, CueAbility = new CueAbilitySettings() };
            Set("shopProducts", new[] { product }); Call("DrawShopCards"); Prepare();
            var image = Find("ProductImage").GetComponent<RawImage>();
            var animation = image.GetComponent<SteamCueLayout>();
            Check(animation && image.material.shader.name == "MagicCushion/SteamCueUI", "Steam animation material attached");
            Check(!ShaderUtil.ShaderHasError(image.material.shader), "Shader compiled without errors");
            Color32[] ReadFrame()
            {
                Prepare(); var old = RenderTexture.active; RenderTexture.active = target;
                var pixels = new Texture2D(1672,941,TextureFormat.RGBA32,false); pixels.ReadPixels(new Rect(0,0,1672,941),0,0); pixels.Apply();
                var data = pixels.GetPixels32(); UnityEngine.Object.DestroyImmediate(pixels); RenderTexture.active=old; return data;
            }
            animation.PreviewTime = 0; animation.UpdateAnimation(); var before=ReadFrame(); Capture("01-steam-start");
            animation.PreviewTime = .8f; animation.UpdateAnimation(); var after=ReadFrame(); Capture("02-steam-moving");
            int changes=0; for(int i=0;i<before.Length;i++) if(Mathf.Abs(before[i].r-after[i].r)+Mathf.Abs(before[i].g-after[i].g)+Mathf.Abs(before[i].b-after[i].b)>12) changes++;
            Check(changes>100, "Visible smoke/wheel animation changes pixels");
            animation.enabled=false; Check(image.material.shader.name != "MagicCushion/SteamCueUI", "Disable restores material");
            animation.enabled=true; Check(image.material.shader.name == "MagicCushion/SteamCueUI", "Reenable restores animation");
            Call("ConfirmEquipmentShopPurchase", product); Prepare();
            Check(Find("PurchaseCue").GetComponent<SteamCueLayout>(), "Purchase preview animated"); Capture("03-purchase"); Call("CloseModal");
            var host = new GameObject("LockerAnimationProbe",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
            host.transform.SetParent(menu.DesignRoot,false); host.name="CueSkin";
            var rect=(RectTransform)host.transform; rect.sizeDelta=new Vector2(820,61);
            host.AddComponent<PlayerPageArt>().Load(product.Visual);
            Check(host.GetComponent<SteamCueLayout>(), "Locker art loader attaches animation"); UnityEngine.Object.DestroyImmediate(host);
            File.WriteAllText(Folder+"result.txt", "PASS: "+checks+" checks; shader compilation, temporal pixel change ("+changes+"), disable/enable lifecycle, shop/purchase/locker attachment. No purchase requests.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally {if(target)UnityEngine.Object.DestroyImmediate(target);if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);}
    }
}
