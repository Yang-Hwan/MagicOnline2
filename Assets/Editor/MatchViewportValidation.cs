using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Sight.Surface.Pavilion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MatchViewportValidation
{
    static MatchViewportValidation()
    {
        EditorApplication.update += () =>
        {
            const string request = "Logs/MatchViewport/validate.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
            File.Delete(request);
            try { Run(); }
            catch (Exception e) { File.WriteAllText("Logs/MatchViewport/error.txt", e.ToString()); Debug.LogException(e); }
        };
    }

    public static void Run()
    {
        int checks = 0;
        foreach (string path in new[] { "Assets/Practice/Scenes/TableSet07.unity", "Assets/Scenes/Pavilion.unity" })
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var panel = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RectTransform>(true)).First(r => r.name == "PnlMatch");
                var canvas = panel.GetComponentInParent<Canvas>();
                canvas.GetComponent<CanvasScaler>().enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                var parent = (RectTransform)panel.parent;
                var originalMin = panel.anchorMin;
                var originalMax = panel.anchorMax;
                var originalSize = panel.sizeDelta;
                MatchViewportLayout.Install(panel);
                var layout = panel.GetComponent<MatchViewportLayout>();
                // Preview scenes do not invoke Awake automatically.
                typeof(MatchViewportLayout).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(layout, null);
                foreach (var resolution in new[] { new Vector2(1920,1080), new Vector2(2340,1080), new Vector2(2960,1440), new Vector2(2400,1080), new Vector2(1440,1080), new Vector2(1920,1080) })
                {
                    float canvasScale = Mathf.Sqrt(resolution.x / 1920 * resolution.y / 1080);
                    ((RectTransform)canvas.transform).sizeDelta = resolution / canvasScale;
                    layout.ApplyLayout();
                    if (resolution.x / resolution.y > 16f/9f + .001f)
                    {
                        float width = panel.rect.width * panel.localScale.x;
                        float height = panel.rect.height * panel.localScale.y;
                        if (Mathf.Abs(width - parent.rect.height * 16f/9f) > .1f || Mathf.Abs(height - parent.rect.height) > .1f)
                            throw new Exception(path + ": composition does not match table at " + resolution);
                        if ((panel.anchoredPosition).sqrMagnitude > .01f || panel.rect.size != new Vector2(1920,1080))
                            throw new Exception(path + ": design coordinates changed");
                    }
                    else if (panel.anchorMin != originalMin || panel.anchorMax != originalMax || panel.sizeDelta != originalSize || panel.localScale != Vector3.one)
                        throw new Exception(path + ": original PC layout not restored");
                    checks++;
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        Directory.CreateDirectory("Logs/MatchViewport");
        File.WriteAllText("Logs/MatchViewport/result.txt", "PASS: " + checks + " scene/resolution checks, including wide-to-PC restoration.");
    }
}
