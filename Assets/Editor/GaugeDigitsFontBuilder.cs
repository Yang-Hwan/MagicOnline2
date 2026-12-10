using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

[InitializeOnLoad]
public static class GaugeDigitsFontBuilder
{
    const string Path = "Assets/Resources/Gameplay/GaugeDigits/Font.asset";
    static GaugeDigitsFontBuilder()
    {
        EditorApplication.delayCall += Ensure;
        EditorApplication.update += () => {
            const string request = "Logs/gauge-replay-validation.request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(request);
            try {
                Ensure();
                MatchReplayAssetBuilder.Generate();
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Path);
                var catalog = Assets.Scripts.Often.MatchReplayAssets.Current;
                foreach (var asset in new UnityEngine.Object[] { font, font.material, font.atlasTexture })
                    if (catalog.Resolve(catalog.Id(asset)) != asset) throw new Exception("Gauge font replay round-trip failed: " + asset.name);
                if (!font.HasCharacters("0123456789")) throw new Exception("Missing gauge digits");
                File.WriteAllText("Logs/gauge-replay-validation.txt", "PASS: static digits, font/material/atlas replay ID round-trip");
            } catch (Exception error) {
                File.WriteAllText("Logs/gauge-replay-validation.txt", error.ToString());
                Debug.LogException(error);
            }
        };
    }
    public static void Ensure()
    {
        if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Path)) return;
        var source = Resources.Load<Font>("Gameplay/GaugeDigits/Coiny-Regular");
        if (!source) throw new FileNotFoundException("Gauge digit source font missing");
        var font = TMP_FontAsset.CreateFontAsset(source,90,14,GlyphRenderMode.SDFAA,512,512,AtlasPopulationMode.Dynamic);
        font.name = "Gauge Coiny digits";
        if (!font.TryAddCharacters("0123456789", out string missing)) throw new Exception("Missing digits: " + missing);
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(font,Path);
        font.material.name = "Gauge Coiny digits material";
        AssetDatabase.AddObjectToAsset(font.material,font);
        foreach (var texture in font.atlasTextures) if (texture) {
            texture.name = "Gauge Coiny digits atlas";
            AssetDatabase.AddObjectToAsset(texture,font);
        }
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(Path);
    }
}
