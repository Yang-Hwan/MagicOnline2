using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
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
            ops.BindMailbox(_=>{},()=>0,()=>{});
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
            Call("CloseReader");
            VerifyMailbox(ops,design,font,Check);
#if UNITY_ANDROID
            VerifyPushBuild(Check);
#endif
            Directory.CreateDirectory(Folder);
            string result = "Operations layout checks passed: "+checks;
            File.WriteAllText(Folder + "result.txt", result);
            Debug.Log(result);
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
    // Exercise both real renderers in the preview scene without a signed-in account or API writes.
    static void VerifyMailbox(OperationsPanel ops,RectTransform design,TMP_FontAsset font,Action<bool,string> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var menu=design.gameObject.AddComponent<BottomMenuView>();
        void Set(object target,string name,object value)=>target.GetType().GetField(name,flags).SetValue(target,value);
        void Invoke(object target,string name,params object[] args)=>target.GetType().GetMethod(name,flags).Invoke(target,args);
        Set(menu,"design",design);Set(menu,"font",font);Set(menu,"operations",ops);
        ops.BindMailbox(back=>Invoke(menu,"OpenRewardMailbox",back),()=>2,()=>Invoke(menu,"UpdateMailBadge"));
        var data=typeof(OperationsPanel).GetField("letters",flags);
        var type=data.FieldType.GetElementType();
        string[] subjects={"정기 점검 완료 및 보상 안내","재대결 문의에 답변이 도착했습니다","이번 주 순위 집계 시간 변경",
            "주말 출석 이벤트 안내","주간 순위 보상이 도착했습니다","닉네임 변경 문의에 대한 답변","경기장 이용 안내",
            "매직쿠션에 오신 것을 환영합니다","지난 메시지"};
        var letters=Array.CreateInstance(type,subjects.Length);
        for(int i=0;i<subjects.Length;i++)
        {
            var letter=Activator.CreateInstance(type);
            void Field(string name,object value)=>type.GetField(name).SetValue(letter,value);
            Field("Id",90L-i);Field("Subject",subjects[i]);Field("Read",i>=3);
            Field("Kind",i==1||i==5?"Reply":i==2?"Important":"Notice");
            Field("SentAt","2026-12-18T05:00:00Z");Field("ExpiresAt","2026-12-25T05:00:00Z");
            Field("Body","정기 점검이 끝났습니다. 지금부터 모든 경기장을 이용하실 수 있습니다.\n\n기다려 주셔서 감사합니다. 보상함에서 코인 1,000개를 받아 주세요.");
            if(i==0||i==4){Field("RewardAmount",i==0?1000L:5L);Field("RewardCurrency",i==0?"Coin":"Jem");}
            letters.SetValue(letter,i);
        }
        data.SetValue(ops,letters);
        var cameraObject=new GameObject("Mailbox preview camera",typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,design.gameObject.scene);
        var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.scene=design.gameObject.scene;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.03f,.05f,.10f);
        var raycaster=design.gameObject.AddComponent<GraphicRaycaster>();
        var target=new RenderTexture(1672,941,24);
        var canvas=design.GetComponent<Canvas>();
        camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
        Directory.CreateDirectory(Folder);
        Transform Find(string path)=>design.Find("Mailbox/MailPanel/"+path);
        Button ButtonAt(string path)=>Find(path).GetComponent<Button>();
        void Capture(string name)
        {
            // Apply the same font cleanup that runs on the modal in LateUpdate during play.
            Invoke(design.GetComponentInChildren<ModalSurface>(),"LateUpdate");
            Canvas.ForceUpdateCanvases();
            foreach(var g in design.GetComponentsInChildren<Graphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);}
            Canvas.ForceUpdateCanvases();camera.Render();
            var old=RenderTexture.active;var tex=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try{
                RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0);tex.Apply();
                File.WriteAllBytes(Folder+name+".png",tex.EncodeToPNG());
            }finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(tex);}
            foreach(var btn in design.GetComponentsInChildren<Button>())
            {
                var rect=(RectTransform)btn.transform;
                var clip=rect.GetComponentInParent<RectMask2D>();
                Vector2 point=camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
                if(clip&&!RectTransformUtility.RectangleContainsScreenPoint(clip.rectTransform,point,camera))continue;
                var hits=new System.Collections.Generic.List<RaycastResult>();
                raycaster.Raycast(new PointerEventData(EventSystem.current){position=point},hits);
                check(hits.Count>0 && hits[0].gameObject.GetComponentInParent<Button>()==btn,name+" blocked "+btn.name);
            }
        }
        try
        {
            Invoke(ops,"InboxList",0);
            const string rows="MailViewport/MailRows/";
            var scroll=Find("MailViewport").GetComponent<ScrollRect>();
            check(scroll.vertical&&scroll.content.childCount==9&&scroll.viewport.rect.height==512,"eight visible letters with scrolling");
            check(Find(rows+"Letter90/Unread")&&!Find(rows+"Letter87/Unread"),"unread marks");
            check(Find(rows+"Letter90/CurrencyIcon")&&Find(rows+"Letter89/Kind").GetComponent<TMP_Text>().text=="답변 알림","reward and reply");
            check(ButtonAt("ReadAll").interactable&&ops.MessageCount==3,"unread count");
            check(ButtonAt(rows+"Letter90/Open").targetGraphic.color!=ButtonAt(rows+"Letter87/Open").targetGraphic.color,"read and unread colors");
            Capture("mail-messages");
            Invoke(ops,"ShowLetter",letters.GetValue(0),64);
            check(Find("Letter/Attachment")&&ButtonAt("Claim").interactable&&ButtonAt("Question").interactable,"reward letter actions");
            Capture("mail-detail");
            ButtonAt("Question").onClick.Invoke();
            var input=Find("Letter/Body").GetComponent<TMP_InputField>();
            check(input.characterLimit==2000&&input.GetComponent<MobileKeyboardLayout>()!=null,"mail question input");
            Capture("mail-question");
            ButtonAt("BackButton").onClick.Invoke();
            check(Find("Letter/Attachment"),"return from question");
            ButtonAt("BackButton").onClick.Invoke();
            check(Find("MailViewport").GetComponent<ScrollRect>().content.anchoredPosition.y==64,"return to scroll offset");
            foreach(var letter in letters) type.GetField("Read").SetValue(letter,true);
            Invoke(ops,"InboxList",0);
            check(!ButtonAt("ReadAll").interactable&&ops.MessageCount==0,"read all disabled");
            var mail=typeof(BottomMenuView).GetField("mailItems",flags);
            var itemType=mail.FieldType.GetElementType();
            var items=Array.CreateInstance(itemType,2);
            for(int i=0;i<2;i++){
                var item=Activator.CreateInstance(itemType);
                itemType.GetField("PostId").SetValue(item,1L+i);
                itemType.GetField("Currency").SetValue(item,i==0?"Coin":"Jem");
                itemType.GetField("Amount").SetValue(item,i==0?1000L:5L);
                itemType.GetField("Message").SetValue(item,i==0?"정기 점검 보상":"주간 순위 보상");
                itemType.GetField("ExpiresAt").SetValue(item,604800L);
                items.SetValue(item,i);
            }
            mail.SetValue(menu,items);Set(menu,"mailLoaded",true);Set(menu,"mailOwner",GameApiClient.UserId);
            Set(menu,"mailClockStart",Time.realtimeSinceStartup);
            ButtonAt("RewardsTab").onClick.Invoke();
            check(Find("MessagesTab")&&ButtonAt("모두받기").interactable,"switch to rewards");
            check(ButtonAt(rows+"Mail1/받기").interactable,"claimable");
            var received=(System.Collections.Generic.HashSet<long>)typeof(BottomMenuView).GetField("mailReceived",flags).GetValue(menu);
            received.Add(1);
            var remaining=Array.CreateInstance(itemType,1);remaining.SetValue(items.GetValue(1),0);mail.SetValue(menu,remaining);
            Invoke(menu,"UpdateMailBadge");Invoke(menu,"DrawMailRows",true);
            check(!ButtonAt(rows+"Mail1/받기").interactable&&ButtonAt(rows+"Mail2/받기").interactable,"claimed versus claimable");
            Capture("mail-rewards");
            Set(menu,"mailBusy",true);Invoke(menu,"DrawMailRows",true);
            check(!ButtonAt(rows+"Mail2/받기").interactable&&!ButtonAt("모두받기").interactable,"claim lock");
            Set(menu,"mailBusy",false);Invoke(menu,"CloseModal");
        }
        finally {camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);}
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
