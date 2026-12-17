using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

// Supply the Android client configuration outside Assets. Service-account keys never belong here.
public sealed class MobilePushBuild : IPostGenerateGradleAndroidProject
{
    const string Config="UserSettings/Push/google-services.json";
    const string Source="Tools/AndroidPush/MagicPush.java";
    const string Class="com.starloft.magic.MagicPush";
    const string Block="\n// MagicCushion FCM\ndependencies {\n    implementation platform('com.google.firebase:firebase-bom:35.3.0')\n    implementation 'com.google.firebase:firebase-messaging'\n}\n";
    static readonly XNamespace Android="http://schemas.android.com/apk/res/android";
    public int callbackOrder=>125;
#pragma warning disable 0649
    [Serializable] sealed class FileData {public Project project_info;public Client[] client;}
    [Serializable] sealed class Project {public string project_number,project_id;}
    [Serializable] sealed class Client {public Info client_info; public ApiKey[] api_key;}
    [Serializable] sealed class Info {public string mobilesdk_app_id; public AndroidClient android_client_info;}
    [Serializable] sealed class AndroidClient {public string package_name;}
    [Serializable] sealed class ApiKey {public string current_key;}
#pragma warning restore 0649

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        Apply(path,File.Exists(Config)?File.ReadAllText(Config):null,
            PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
    }

    internal static void Apply(string path,string json,string package)
    {
        string main=Path.Combine(path,"src","main");
        string gradle=Path.Combine(path,"build.gradle");
        string java=Path.Combine(main,"java/com/starloft/magic/MagicPush.java");
        string xml=Path.Combine(main,"res/values/magic_firebase.xml");
        string manifest=Path.Combine(main,"AndroidManifest.xml");
        string script=File.ReadAllText(gradle).Replace("\r\n","\n");
        bool prior=File.Exists(xml)||File.Exists(java)||script.Contains("// MagicCushion FCM");
        if(json==null&&!prior)return;
        var document=XDocument.Load(manifest);
        var app=document.Root.Element("application");
        XAttribute Name(string name)=>new XAttribute(Android+"name",name);
        var names=new[]{Class,Class+"$Open","firebase_messaging_auto_init_enabled","firebase_analytics_collection_enabled"};
        if(prior){
            app.Elements().Where(x=>names.Contains((string)x.Attribute(Android+"name"))).Remove();
            script=script.Replace(Block,"");
        }
        if(json==null){
            if(File.Exists(xml))File.Delete(xml);
            if(File.Exists(java))File.Delete(java);
            File.WriteAllText(gradle,script);
            document.Save(manifest);
            return;
        }
        var file=JsonUtility.FromJson<FileData>(json);
        var client=file?.client?.FirstOrDefault(c=>c.client_info?.android_client_info?.package_name==package);
        if(client==null)throw new BuildFailedException("Firebase Android 패키지 이름을 확인하세요. "+package);
        XElement Resource(string key,string value){
            if(string.IsNullOrWhiteSpace(value))throw new BuildFailedException("Firebase Android 설정에 "+key+" 항목이 없습니다.");
            return new XElement("string",new XAttribute("name",key),new XAttribute("translatable","false"),value);
        }
        var resources=new XDocument(new XElement("resources",
            Resource("google_app_id",client.client_info.mobilesdk_app_id),
            Resource("gcm_defaultSenderId",file.project_info?.project_number),
            Resource("project_id",file.project_info?.project_id),
            Resource("google_api_key",client.api_key?.FirstOrDefault()?.current_key)));
        foreach(string name in names.Skip(2))
            app.Add(new XElement("meta-data",Name(name),new XAttribute(Android+"value","false")));
        app.Add(new XElement("service",Name(Class),new XAttribute(Android+"exported","false"),
            new XElement("intent-filter",new XElement("action",Name("com.google.firebase.MESSAGING_EVENT")))));
        app.Add(new XElement("activity",Name(Class+"$Open"),new XAttribute(Android+"exported","false"),
            new XAttribute(Android+"theme","@android:style/Theme.NoDisplay")));
        Directory.CreateDirectory(Path.GetDirectoryName(xml));
        Directory.CreateDirectory(Path.GetDirectoryName(java));
        resources.Save(xml);
        File.Copy(Source,java,true);
        File.WriteAllText(gradle,script+Block);
        document.Save(manifest);
    }
}
