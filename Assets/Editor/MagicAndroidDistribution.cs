using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Android = UnityEditor.PlayerSettings.Android;

public sealed class MagicAndroidDistribution : IPostGenerateGradleAndroidProject, IPreprocessBuildWithReport
{
    public const string PlayId = "com.starloft.magiccushion";
    public const string LegacyId = "com.UnityTechnologies.com.unity.template.urpblank";
    const string KeyAlias = "magiccushion-upload";
    const string Menu = "Tools/Magic Online/Android/";
    static string KeyBase => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".android", "StarLoft", "MagicCushion-upload");
    public int callbackOrder => 200;
    static string Package => PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);

    [MenuItem(Menu+"Google Play AAB")]
    public static void Play() => Configure(true);

    [MenuItem(Menu+"Fixed Link APK")]
    public static void FixedLink() => Configure(false);

    static void Configure(bool play)
    {
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
            throw new BuildFailedException("Switch to Android first.");
        string password=null;
        if(play){
            if(!File.Exists(KeyBase+".keystore"))
                throw new BuildFailedException("Missing upload key: "+KeyBase+".keystore");
            password=ReadPassword();
        }
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,play?PlayId:LegacyId);
        if(PlayerSettings.bundleVersion=="0.1.01.20.02")PlayerSettings.bundleVersion="0.1.0";
        Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel36;
        Android.buildApkPerCpuArchitecture=false;
        Android.splitApplicationBinary=play;
        EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
        EditorUserBuildSettings.buildAppBundle=play;
        EditorUserBuildSettings.development=!play;
        EditorUserBuildSettings.connectProfiler=false;
        EditorUserBuildSettings.allowDebugging=false;
        Android.useCustomKeystore=play;
        Android.keystoreName=play?KeyBase+".keystore":"";
        Android.keyaliasName=play?KeyAlias:"";
        Android.keystorePass=Android.keyaliasPass=password??"";
        AssetDatabase.SaveAssets();
        Debug.Log("Android "+(play?"Google Play AAB":"fixed link APK")+" / "+Package+" / "+
            PlayerSettings.bundleVersion+" ("+Android.bundleVersionCode+")");
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if(report.summary.platform!=BuildTarget.Android)return;
        bool bundle=EditorUserBuildSettings.buildAppBundle;
        if(Package==PlayId){
            if(!bundle||!Android.splitApplicationBinary||!Android.useCustomKeystore||
               Android.keyaliasName!=KeyAlias||(report.summary.options&BuildOptions.Development)!=0)
                throw new BuildFailedException("Choose "+Menu+"Google Play AAB before building.");
        }else if(Package==LegacyId&&(bundle||Android.useCustomKeystore||Android.splitApplicationBinary))
            throw new BuildFailedException("Choose "+Menu+"Fixed Link APK before building.");
    }

    // Keep the shared Unity product name so desktop PlayerPrefs and local replay paths stay intact.
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if(Package!=PlayId&&Package!=LegacyId)return;
        string file=Path.Combine(Path.GetDirectoryName(path),"launcher","src","main","res","values","strings.xml");
        var doc=XDocument.Load(file);
        var label=doc.Root.Elements("string").Single(x=>(string)x.Attribute("name")=="app_name");
        label.Value=Package==PlayId?"매직쿠션":"MagicCushion";
        doc.Save(file);
    }

    static string ReadPassword()
    {
        string supplied=Environment.GetEnvironmentVariable("MAGICCUSHION_UPLOAD_PASSWORD");
        if(!string.IsNullOrEmpty(supplied))return supplied;
#if UNITY_EDITOR_WIN
        if(File.Exists(KeyBase+".dpapi")){
            byte[] encrypted=File.ReadAllBytes(KeyBase+".dpapi");
            var pin=GCHandle.Alloc(encrypted,GCHandleType.Pinned);
            var input=new Blob{length=encrypted.Length,data=pin.AddrOfPinnedObject()};
            var output=new Blob();
            try{
                if(!CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output))
                    throw new BuildFailedException("Cannot unlock the upload key with the current Windows user.");
                byte[] bytes=new byte[output.length];
                try{
                    Marshal.Copy(output.data,bytes,0,bytes.Length);
                    return Encoding.UTF8.GetString(bytes);
                }finally{Array.Clear(bytes,0,bytes.Length);Marshal.Copy(bytes,0,output.data,bytes.Length);}
            }finally{
                if(output.data!=IntPtr.Zero)LocalFree(output.data);
                pin.Free();
            }
        }
#endif
        throw new BuildFailedException("Supply MAGICCUSHION_UPLOAD_PASSWORD or set up the local Windows key.");
    }

#if UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential)]
    struct Blob { public int length; public IntPtr data; }
    [DllImport("crypt32.dll",ExactSpelling=true)]
    static extern bool CryptUnprotectData(ref Blob data,IntPtr description,IntPtr entropy,
        IntPtr reserved,IntPtr prompt,int flags,out Blob result);
    [DllImport("kernel32.dll",ExactSpelling=true)]
    static extern IntPtr LocalFree(IntPtr value);
#endif
}
