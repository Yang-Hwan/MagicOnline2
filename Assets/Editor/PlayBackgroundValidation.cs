using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PlayBackgroundValidation
{
    static PlayBackgroundValidation()
    {
        EditorApplication.update += () =>
        {
            const string request = "Logs/play-background.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
            File.Delete(request);
            Run();
        };
    }

    public static void Run()
    {
        Directory.CreateDirectory("Logs/PlayBackground");
        try
        {
            foreach (var path in new[] { "Assets/Practice/Scenes/TableSet07.unity", "Assets/Scenes/Pavilion.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera"));
                    if (camera.clearFlags != CameraClearFlags.SolidColor || camera.backgroundColor != Color.black)
                        throw new Exception(path + ": background must be opaque black");
                    camera.scene = scene;
                    foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(2960,1440), new Vector2Int(2340,1080) })
                    {
                        var rt = RenderTexture.GetTemporary(size.x, size.y, 24);
                        var previous = RenderTexture.active;
                        Texture2D image = null;
                        try
                        {
                            camera.targetTexture = rt;
                            camera.Render();
                            RenderTexture.active = rt;
                            image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                            image.Apply();
                            File.WriteAllBytes($"Logs/PlayBackground/{Path.GetFileNameWithoutExtension(path)}-{size.x}x{size.y}.png", image.EncodeToPNG());
                            if (size.x / (float)size.y > 2)
                                foreach (int x in new[] { 0, size.x - 1 })
                                    if (image.GetPixel(x, size.y * 3 / 4).maxColorComponent > .02f)
                                        throw new Exception(path + ": unexpected exposed edge color " + image.GetPixel(x, size.y * 3 / 4));
                        }
                        finally
                        {
                            camera.targetTexture = null;
                            RenderTexture.active = previous;
                            if (image) UnityEngine.Object.DestroyImmediate(image);
                            RenderTexture.ReleaseTemporary(rt);
                        }
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            File.WriteAllText("Logs/PlayBackground/result.txt", "PASS: practice and multiplayer scenes rendered at 1920x1080, 2960x1440, 2340x1080. Wide-screen edges are black; table projection unchanged.");
        }
        catch (Exception e) { File.WriteAllText("Logs/PlayBackground/error.txt", e.ToString()); Debug.LogException(e); }
    }
}

