using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

[InitializeOnLoad]
public static class AndroidAppIconSetup
{
    const string IconPath="Assets/Art/AppIcon/MagicCushion-A.png";
    static AndroidAppIconSetup(){EditorApplication.update+=()=>{
        if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Logs/android-icon.request"))return;
        File.Delete("Logs/android-icon.request");Apply();
    };}
    [MenuItem("Tools/Magic Online/Apply Android App Icon A")]
    public static void Apply()
    {
        try {
            AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(IconPath);
            importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.maxTextureSize=2048;importer.sRGBTexture=true;importer.alphaSource=TextureImporterAlphaSource.None;
            importer.SaveAndReimport();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if(!texture || texture.width!=texture.height)throw new Exception("Expected a square icon texture");
            var target=NamedBuildTarget.Android;
            var kinds=PlayerSettings.GetSupportedIconKinds(target);
            if(kinds.Length==0)throw new Exception("Android Build Support is required");
            int count=0;
            foreach(var kind in kinds) {
                var slots=PlayerSettings.GetPlatformIcons(target,kind);
                foreach(var slot in slots) {
                    // Identical opaque artwork on required layers preserves the approved flat composition.
                    slot.SetTextures(Enumerable.Repeat(texture,slot.minLayerCount).ToArray());count++;
                }
                PlayerSettings.SetPlatformIcons(target,kind,slots);
            }
            AssetDatabase.SaveAssets();
            foreach(var kind in kinds)
                foreach(var slot in PlayerSettings.GetPlatformIcons(target,kind))
                    if(slot.GetTexture()!=texture)throw new Exception("An Android icon slot was not saved");
            File.WriteAllText("Logs/android-icon-result.txt",$"PASS: {count} Android icon slots assigned; {texture.width} x {texture.height}; {IconPath}");
        }catch(Exception e){File.WriteAllText("Logs/android-icon-error.txt",e.ToString());Debug.LogException(e);}
    }
}
