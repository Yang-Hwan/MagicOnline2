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
public static class CharacterShopValidation
{
    const string Folder = "Logs/CharacterShop/";
    static CharacterShopValidation()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Folder + "run.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Folder + "run.request"); Run();
        };
    }

    [MenuItem("Tools/Magic Online/Validate Character Shop")]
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
            menu.SelectPage(4); Set("shopFilter", 3); Call("Shop");
            var keys = new[] { "Wanderer", "MartialArtist", "Gangster", "Gentleman", "Mint", "Plum", "Brick", "Builder", "Hitman", "JobSeeker", "Student",
                "Soldier", "Officer", "Architect", "Writer", "Trendsetter", "Wushu", "Director", "Astronaut", "Alien", "Outlaw" };
            var names = new[] { "베테랑", "무림인", "강철", "신사", "민트", "매화", "브릭", "빌더", "히트맨", "취준생", "학생",
                "군인", "경찰", "건축가", "작가", "멋쟁이", "무술가", "영화감독", "우주인", "외계인", "범죄자" };
            var emotionKeys = new[] { "Neutral", "Smile", "Joy", "Angry", "Annoyed", "Sad", "Frustrated", "Thanks", "Sorry" };
            var labels = new[] { "기본", "미소", "환희", "분노", "짜증", "우울", "좌절", "감사", "미안" };
            var products = keys.Select((key, i) => new ShopProductData { Id = 100 + i, Kind = "Character", Name = names[i], Owned = i == 0,
                PriceGem = 100, Purchasable = true, Emotions = emotionKeys.Select((e, j) => new ShopEmotionData { Code = labels[j], Asset = "Gameplay/ShopCharacters/" + key + "/" + e }).ToArray() }).ToArray();
            Set("shopProducts", products); Call("DrawShopCards"); Prepare();
            var characters = Find("CharacterViewport").GetComponent<ScrollRect>();
            Check(characters.horizontal && !characters.vertical && characters.content.childCount == products.Length, "All characters in horizontal list");
            foreach (var product in products)
                foreach (var pose in product.Emotions)
                    Check(Resources.Load<Texture2D>(pose.Asset) != null, "Missing portrait " + pose.Asset);
            Check(Mathf.Abs(characters.viewport.rect.width - (354 * 4 + 18 * 3)) < .01f, "Exactly four full cards fit");
            Tap("SelectCharacter101");
            Check(!Find("Modal"), "Selecting character must not open purchase");
            Check(Find("EmotionTitle").GetComponent<TMP_Text>().text == "무림인 · 감정 9종", "Selected character title");
            var emotions = Find("EmotionViewport").GetComponent<ScrollRect>();
            Check(emotions.content.childCount == 9 && emotions.horizontal && !emotions.vertical, "All nine emotions in independent horizontal list");
            foreach (var portrait in emotions.GetComponentsInChildren<RawImage>()) Check(portrait.texture, "Emotion artwork loads: " + portrait.name);
            Capture("01-selected");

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
            float topBefore = characters.content.anchoredPosition.x;
            DragAt(emotions, (RectTransform)Find("EmotionTile2"), -250);
            Check(emotions.content.anchoredPosition.x < -100, "Emotion left drag advances list");
            Check(Mathf.Abs(characters.content.anchoredPosition.x - topBefore) < .01f, "Emotion drag does not move characters");
            float emotionLeft = emotions.content.anchoredPosition.x;
            DragAt(emotions, emotions.viewport, 180);
            Check(emotions.content.anchoredPosition.x > emotionLeft + 50, "Emotion right drag returns list");
            float emotionBefore = emotions.content.anchoredPosition.x;
            DragAt(characters, (RectTransform)Find("BuyCharacter102"), -300);
            Check(characters.content.anchoredPosition.x < -100, "Left drag starting over purchase button scrolls characters");
            Check(!Find("Modal"), "Drag did not trigger purchase dialog");
            Check(Mathf.Abs(emotions.content.anchoredPosition.x - emotionBefore) < .01f, "Character drag does not move emotions");
            float characterLeft = characters.content.anchoredPosition.x;
            DragAt(characters, characters.viewport, 220);
            Check(characters.content.anchoredPosition.x > characterLeft + 50, "Character right drag returns list");
            characters.horizontalNormalizedPosition = 1; emotions.horizontalNormalizedPosition = 1; Prepare();
            Check(characters.content.anchoredPosition.x < -2000 && emotions.content.anchoredPosition.x < -500, "Both lists can reach final items");
            Capture("02-scrolled");
            characters.horizontalNormalizedPosition = 0; Prepare(); Tap("SelectCharacter102");
            Check(Find("EmotionTitle").GetComponent<TMP_Text>().text.StartsWith("강철"), "Switch character replaces emotion list");
            Check(Mathf.Abs(Find("EmotionViewport").GetComponent<ScrollRect>().content.anchoredPosition.x) < .1f, "New character emotions start at beginning");
            Tap("BuyCharacter102"); Check(Find("Modal"), "Purchase button opens dialog separately from selection"); Call("CloseModal");
            Set("shopProducts", products.Take(2).Select(p => { p.Emotions = p.Emotions.Take(3).ToArray(); return p; }).ToArray());
            Call("DrawShopCards"); Prepare();
            Check(!Find("NextCharacter") && !Find("NextEmotion"), "Short lists do not show unnecessary arrows");
            Set("shopProducts", Array.Empty<ShopProductData>()); Call("DrawShopCards");
            Check(!Find("CharacterViewport"), "Empty catalog handled");
            File.WriteAllText(Folder + "result.txt", "PASS: " + checks + " checks; real UI raycast drag routing, both lists left/right, independent movement, last-item reach, four cards, nine emotions, selection, purchase separation, short and empty catalogs. No purchases sent.");
        }
        catch (Exception e) { File.WriteAllText(Folder + "result.txt", e.ToString()); Debug.LogException(e); }
        finally
        {
            if (target) UnityEngine.Object.DestroyImmediate(target);
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
