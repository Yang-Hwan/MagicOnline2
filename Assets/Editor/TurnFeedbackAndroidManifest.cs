using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

public sealed class TurnFeedbackAndroidManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 110;
    public void OnPostGenerateGradleAndroidProject(string path) => Apply(Path.Combine(path,"src","main","AndroidManifest.xml"));
    public static void Apply(string path)
    {
        var document=XDocument.Load(path);XNamespace android="http://schemas.android.com/apk/res/android";
        if(!document.Root.Elements("uses-permission").Any(p=>(string)p.Attribute(android+"name")=="android.permission.VIBRATE"))
            document.Root.AddFirst(new XElement("uses-permission",new XAttribute(android+"name","android.permission.VIBRATE")));
        document.Save(path);
    }
}
