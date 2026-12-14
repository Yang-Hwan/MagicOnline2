using System.IO;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.Exert.BackSys;
using UnityEditor.Android;
using UnityEditor.Build;

// Amend the generated launcher activity rather than replacing Unity's GameActivity manifest.
public sealed class SocialAuthAndroidManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        Apply(Path.Combine(path,"src","main","AndroidManifest.xml"));
    }
    public static void Apply(string path)
    {
        var manifest=XDocument.Load(path);XNamespace android="http://schemas.android.com/apk/res/android";
        var activities=manifest.Descendants("activity").Where(a=>a.Elements("intent-filter").Any(f=>
            f.Elements("action").Any(e=>(string)e.Attribute(android+"name")=="android.intent.action.MAIN"))).ToArray();
        if(activities.Length!=1)throw new BuildFailedException("Cannot identify Unity launcher activity for social authentication.");
        var activity=activities[0];
        if(!activity.Elements("intent-filter").Any(f=>f.Elements("data").Any(d=>(string)d.Attribute(android+"scheme")==SocialAuthProtocol.Scheme)))
            activity.Add(new XElement("intent-filter",
                new XElement("action",new XAttribute(android+"name","android.intent.action.VIEW")),
                new XElement("category",new XAttribute(android+"name","android.intent.category.DEFAULT")),
                new XElement("category",new XAttribute(android+"name","android.intent.category.BROWSABLE")),
                new XElement("data",new XAttribute(android+"scheme",SocialAuthProtocol.Scheme))));
        activity.SetAttributeValue(android+"exported","true");
        activity.SetAttributeValue(android+"launchMode","singleTask");
        manifest.Save(path);
    }
}
