using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

// Apply through the editor APIs: editing YAML alone can leave the open editor stale.
[InitializeOnLoad]
public class AndroidPhoneSettings : IPreprocessBuildWithReport
{
    const string Request = "Logs/android-phone-settings.request";
    const string Pipeline = "Assets/Settings/Mobile_RPAsset.asset";
    public int callbackOrder => -1000;

    static AndroidPhoneSettings()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            try { Apply(); }
            catch (Exception e) { File.WriteAllText("Logs/android-phone-settings-error.txt", e.ToString()); Debug.LogException(e); }
        };
    }

    [MenuItem("Tools/Magic Online/Apply Android Phone Settings")]
    public static void Apply()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

        var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(Pipeline);
        if (!pipeline) throw new Exception("Missing Android render pipeline: " + Pipeline);
        var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        var levels = quality.FindProperty("m_QualitySettings");
        int mobile = -1;
        for (int i = 0; i < levels.arraySize; i++)
            if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Android") mobile = i;
        if (mobile < 0)
        {
            levels.InsertArrayElementAtIndex(levels.arraySize);
            mobile = levels.arraySize - 1;
        }
        var level = levels.GetArrayElementAtIndex(mobile);
        level.FindPropertyRelative("name").stringValue = "Android";
        level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
        var excluded = level.FindPropertyRelative("excludedTargetPlatforms");
        string[] exclusions = { "Standalone", "iPhone", "WebGL" };
        excluded.arraySize = exclusions.Length;
        for (int i = 0; i < exclusions.Length; i++) excluded.GetArrayElementAtIndex(i).stringValue = exclusions[i];
        var defaults = quality.FindProperty("m_PerPlatformDefaultQuality");
        bool found = false;
        for (int i = 0; i < defaults.arraySize; i++)
        {
            var pair = defaults.GetArrayElementAtIndex(i);
            if (pair.FindPropertyRelative("first").stringValue != "Android") continue;
            pair.FindPropertyRelative("second").intValue = mobile;
            found = true;
        }
        if (!found)
        {
            defaults.InsertArrayElementAtIndex(defaults.arraySize);
            var pair = defaults.GetArrayElementAtIndex(defaults.arraySize - 1);
            pair.FindPropertyRelative("first").stringValue = "Android";
            pair.FindPropertyRelative("second").intValue = mobile;
        }
        quality.ApplyModifiedPropertiesWithoutUndo();
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            QualitySettings.SetQualityLevel(mobile, true);
        AssetDatabase.SaveAssets();

        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        if (PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown ||
            !PlayerSettings.allowedAutorotateToLandscapeLeft || !PlayerSettings.allowedAutorotateToLandscapeRight ||
            PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) ||
            apis.Length != 1 || apis[0] != GraphicsDeviceType.OpenGLES3)
            throw new Exception("Android player settings validation failed");
        quality.Update();
        if (quality.FindProperty("m_QualitySettings").GetArrayElementAtIndex(mobile)
            .FindPropertyRelative("customRenderPipeline").objectReferenceValue != pipeline)
            throw new Exception("Android quality pipeline validation failed");
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/android-phone-settings-result.txt",
            $"PASS {DateTime.Now:O}\nOrientation: {PlayerSettings.defaultInterfaceOrientation}; portrait disabled; both landscapes enabled\n" +
            $"Android graphics APIs: {string.Join(", ", apis.Select(a => a.ToString()))}\nAndroid default quality index: {mobile}\n" +
            $"Active editor quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}\nActive quality pipeline: {QualitySettings.renderPipeline}\n");
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform == BuildTarget.Android) Apply();
    }
}
