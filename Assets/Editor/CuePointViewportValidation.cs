using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class CuePointViewportValidation
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static CuePointViewportValidation()
    {
        EditorApplication.update += () => {
            const string request = "Logs/CuePointViewport/request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(request);
            Run();
        };
    }
    static void Call(Component target, string method, params object[] args) => target.GetType().GetMethod(method, Flags).Invoke(target, args);
    static void Capture(Camera camera, RenderTexture target, string name)
    {
        Canvas.ForceUpdateCanvases();
        var previous = RenderTexture.active;
        Texture2D image = null;
        try {
            camera.Render(); RenderTexture.active = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            File.WriteAllBytes("Logs/CuePointViewport/" + name + ".png", image.EncodeToPNG());
        } finally { RenderTexture.active = previous; if (image) UnityEngine.Object.DestroyImmediate(image); }
    }
    [MenuItem("Tools/Gameplay/Validate Cue Point Viewport")]
    public static void Run()
    {
        Directory.CreateDirectory("Logs/CuePointViewport");
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
        try
        {
            foreach (var path in new[] { "Assets/Practice/Scenes/TableSet07.unity", "Assets/Scenes/Pavilion.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    var camera = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera"));
                    camera.scene = scene; camera.enabled = false;
                    var small = roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).First(c => c.GetType().Name == "BallPointSmall");
                    var panel = small.transform.parent;
                    var big = panel.Find("PointBig").GetComponents<MonoBehaviour>().First(c => c.GetType().Name == "BallPointBig");
                    foreach (var mb in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
                        if (!(mb is Graphic) && !(mb is CanvasScaler) && !(mb is Mask)) mb.enabled = false;
                    for (var t = panel; t; t = t.parent) t.gameObject.SetActive(true);
                    Call(small, "Awake");
                    if (big is Assets.Scripts.Sight.Surface.Pavilion.BallPointBig)
                    {
                        // FindObjectOfType in the legacy multiplayer Awake excludes preview scenes.
                        // Bind the same scene dependencies explicitly without starting networking.
                        var type = big.GetType();
                        var previewFrame = (RectTransform)big.transform.Find("BallFrm");
                        var previewPoint = (RectTransform)previewFrame.Find("Point");
                        var shot = roots.SelectMany(r => r.GetComponentsInChildren<Assets.Scripts.Sight.Vital.Pavilion.ShotCtrl>(true)).First();
                        var displacement = new GameObject("Validation cue displacement").transform;
                        displacement.SetParent(shot.transform, false);
                        shot.GetType().GetField("cueDisplacement", Flags).SetValue(shot, displacement);
                        type.GetField("shotController", Flags).SetValue(big, shot);
                        type.GetField("bigBallFrm", Flags).SetValue(big, previewFrame);
                        type.GetField("point", Flags).SetValue(big, previewPoint);
                        type.GetField("point_v", Flags).SetValue(big, big.transform.Find("Point_V"));
                        type.GetField("blindBack", Flags).SetValue(big, panel.Find("BlindBack").gameObject);
                        type.GetField("radius", Flags).SetValue(big, .5f * (previewFrame.sizeDelta.x - previewPoint.sizeDelta.x));
                        Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.CuePointGuide.Install(previewFrame);
                        big.gameObject.AddComponent<CueAimPopup>().Configure(previewFrame,
                            p => Call(big, "ApplySelectedPoint", p), () => 0f, a => {}, () => Call(big, "ClosePopup"));
                    }
                    else Call(big, "Awake");
                    var host = new GameObject("Cue point viewport validation");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
                    var viewport = host.AddComponent<GameplayViewport>(); viewport.Initialize(camera);
                    var frame = (RectTransform)big.transform.Find("BallFrm");
                    var point = (RectTransform)frame.Find("Point");
                    var raycaster = small.GetComponentInParent<GraphicRaycaster>();
                    var events = host.AddComponent<EventSystem>();
                    foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(2340,1080), new Vector2Int(2560,1080), new Vector2Int(2048,1536) })
                    {
                        var rt = new RenderTexture(size.x, size.y, 24); camera.targetTexture = rt;
                        try
                        {
                            viewport.ApplySize(size.x, size.y); Canvas.ForceUpdateCanvases();
                            foreach (float angle in new[] { 0f, 45f, 90f, 180f, 270f })
                            {
                                Call(small, "ShotController_OnCueRotateState", Quaternion.Euler(0, angle, 0));
                                Check(Vector3.Dot(small.transform.forward, camera.transform.forward) > .999f, "Small selector is edge-on: " + path);
                                Check(Mathf.Abs(Mathf.DeltaAngle(small.transform.localEulerAngles.z, -angle)) < .01f, "Small heading changed");
                                small.GetComponent<Button>().onClick.Invoke();
                                Canvas.ForceUpdateCanvases();
                                Check(big.gameObject.activeSelf && frame.gameObject.activeSelf, "Button did not open selector");
                                Check(Vector3.Dot(big.transform.forward, camera.transform.forward) > .999f && Vector3.Dot(frame.forward, camera.transform.forward) > .999f, "Popup is edge-on");
                                Check(Quaternion.Angle(frame.localRotation, small.transform.localRotation) < .01f, "Popup heading differs");
                                var local = new Vector2(100, 80);
                                var screen = RectTransformUtility.WorldToScreenPoint(camera, frame.TransformPoint(local));
                                var pointer = new PointerEventData(events) { position = screen, pointerPressRaycast = new RaycastResult { module = raycaster } };
                                var gesture = frame.GetComponent<CueAimGesture>();
                                Check(gesture.Valid(pointer), "Visible ball rejected pointer");
                                gesture.Move(pointer);
                                Check(Vector2.Distance(point.anchoredPosition, local) < .1f, "Pointer selected wrong spin");
                                var popup = big.GetComponent<CueAimPopup>();
                                popup.ShowMode(true);
                                Check(big.transform.Find("Angle content").gameObject.activeSelf, "Angle mode hidden");
                                popup.ShowMode(false);
                                if (size.x == 2340 && angle == 90) Capture(camera, rt, scene.name + "-popup");
                                Call(big, "ClosePopup");
                                if (size.x == 2340 && angle == 90) Capture(camera, rt, scene.name + "-small");
                                Check(!big.gameObject.activeSelf, "Popup did not close");
                            }
                        }
                        finally { camera.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); }
                    }
                    UnityEngine.Object.DestroyImmediate(host);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            File.WriteAllText("Logs/CuePointViewport/result.txt", "PASS: " + checks + " checks; both scenes, four resolutions, five aim directions; camera-facing small/popup UI, open/close, angle mode, pointer-to-spin.");
        }
        catch (Exception e) { File.WriteAllText("Logs/CuePointViewport/result.txt", e.ToString()); Debug.LogException(e); }
    }
}
