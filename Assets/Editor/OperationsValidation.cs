using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class OperationsValidation
{
    const string Folder = "Logs/Operations/";
    static OperationsValidation()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || !File.Exists(Folder + "run.request")) return;
            try { File.Delete(Folder + "run.request"); }
            catch (IOException) { return; } // The request writer may still hold the file until the next frame.
            try { Run(); }
            catch (Exception ex) { File.WriteAllText(Folder + "result.txt", ex.ToString()); Debug.LogException(ex); }
        };
    }

    [MenuItem("Tools/Magic Online/Validate Operations Layout")]
    public static void Run()
    {
        if(Application.isPlaying)throw new InvalidOperationException("Edit Mode only");
        var scene=EditorSceneManager.NewPreviewScene();
        var root=new GameObject("Operations validation",typeof(RectTransform),typeof(Canvas));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        try{
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
            var design=(RectTransform)root.transform;design.sizeDelta=new Vector2(1672,941);
            var font=Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            var ops=OperationsPanel.Install(design,font,false,()=>true);
            ops.BindMailbox(()=>{},()=>0,()=>{});
            int checks=0;
            void Check(bool ok,string reason){if(!ok)throw new Exception(reason);checks++;}
            void Call(string name,params object[] args)=>typeof(OperationsPanel).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ops,args);
            void Verify(string title)
            {
                Canvas.ForceUpdateCanvases();
                var labels=root.GetComponentsInChildren<TMP_Text>();
                Check(labels.Any(t=>t.text==title),title);
                foreach(var b in root.GetComponentsInChildren<Button>()){
                    var corners=new Vector3[4];((RectTransform)b.transform).GetWorldCorners(corners);
                    Check(corners.All(v=>Mathf.Abs(v.x)<=836.5f&&Mathf.Abs(v.y)<=471),b.name+" outside viewport");
                }
                Check(labels.All(t=>!t.richText),"plain text only");
            }
            Call("Compose");Verify("고객센터");
            var fields=root.GetComponentsInChildren<TMP_InputField>();
            Check(fields.Length==2&&fields.Any(f=>f.characterLimit==100)&&fields.Any(f=>f.characterLimit==2000),"field limits");
            Check(fields.All(f=>f.GetComponent<MobileKeyboardLayout>()!=null),"keyboard avoidance");
            Call("ChooseType");Verify("문의 유형");
            Call("InboxList",0);Verify("우편함");
            Call("PushSettings");Verify("푸시 알림");
            Call("LoginHelp");Verify("계정 문의");
            Call("ScheduleList",0);Verify("점검 일정");
            var window=new ServiceStatus.Window{Id=1,Scope="All",Message="서비스 안정화 작업을 진행합니다.",
                StartsAt="2027-01-05T17:00:00Z",EndsAt="2027-01-05T19:00:00Z",StopMatchesAt="2027-01-05T16:55:00Z"};
            Call("ShowWindow",window,null);Verify("전체 서비스 점검 안내");
            var n=new ServiceStatus.Notice{Id=1,Version=1,Title="점검 안내",Read=true,Priority=2,
                Body="<b>plain text</b> "+new string('가',2000),StartsAt="2027-01-05T17:00:00Z",
                EndsAt="2027-01-05T19:00:00Z",UpdatedAt="2027-01-05T10:00:00Z"};
            typeof(OperationsPanel).GetField("rows",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(ops,new[]{n});
            Call("Details",n,false);Verify("공지사항");
            Check(ServiceStatus.Range(n.StartsAt,n.EndsAt)=="01.06 02:00 ~ 04:00","KST day rollover");
            var scroll=root.GetComponentInChildren<ScrollRect>();Check(scroll.content.rect.height>scroll.viewport.rect.height,"long text scroll");
#if UNITY_ANDROID
            VerifyPushBuild(Check);
#endif
            Directory.CreateDirectory(Folder);
            string result = "Operations layout checks passed: "+checks;
            File.WriteAllText(Folder + "result.txt", result);
            Debug.Log(result);
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
#if UNITY_ANDROID
    static void VerifyPushBuild(Action<bool,string> check)
    {
        const string package="com.magic.test";
        const string json="{\"project_info\":{\"project_id\":\"sample\",\"project_number\":\"1234\"},"+
            "\"client\":[{\"client_info\":{\"mobilesdk_app_id\":\"test\",\"android_client_info\":{\"package_name\":\"com.magic.test\"}},"+
            "\"api_key\":[{\"current_key\":\"dummy\"}]}]}";
        const string folder="Temp/OperationsChecks/push-fixture";
        const string manifest=folder+"/src/main/AndroidManifest.xml";
        const string gradle=folder+"/build.gradle";
        const string service=folder+"/src/main/java/com/starloft/magic/MagicPush.java";
        const string resource=folder+"/src/main/res/values/magic_firebase.xml";
        Directory.CreateDirectory(folder+"/src/main");
        File.WriteAllText(manifest,"<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application /></manifest>");
        File.WriteAllText(gradle,"dependencies {}\n");
        MobilePushBuild.Apply(folder,null,package);
        check(!File.Exists(service)&&!File.ReadAllText(gradle).Contains("firebase"),"push optional");
        bool rejected=false;
        try { MobilePushBuild.Apply(folder,json,"wrong.id"); }
        catch(UnityEditor.Build.BuildFailedException){rejected=true;}
        check(rejected,"reject mismatched Firebase package");
        MobilePushBuild.Apply(folder,json,package);
        MobilePushBuild.Apply(folder,json,package);
        var xml=File.ReadAllText(manifest);
        check(xml.Split(new[]{"MESSAGING_EVENT"},StringSplitOptions.None).Length==2 &&
              xml.Contains("firebase_messaging_auto_init_enabled"),"single service with explicit consent");
        check(File.Exists(service)&&File.ReadAllText(resource).Contains("google_app_id")&&
              File.ReadAllText(gradle).Split(new[]{"firebase-bom"},StringSplitOptions.None).Length==2,"inject push once");
        MobilePushBuild.Apply(folder,null,package);
        check(!File.Exists(service)&&!File.Exists(resource)&&!File.ReadAllText(manifest).Contains("MagicPush")&&
            !File.ReadAllText(gradle).Contains("firebase"),"remove stale push settings");
    }
#endif
}
