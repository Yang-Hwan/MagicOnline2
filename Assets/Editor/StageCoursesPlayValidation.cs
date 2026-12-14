using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Exert.Network;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Explicit scene smoke test; no shot, progress changes, login or server writes.
[InitializeOnLoad]
public static class StageCoursesPlayValidation
{
    const string Key="StageCoursesPlay",Root="Logs/StageCourses/";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    [Serializable] sealed class Setup {public SceneSetup[] scenes;}
    static double next;
    static StageCoursesPlayValidation(){
        EditorApplication.update+=Tick;
        EditorApplication.playModeStateChanged+=state=>{
            next=EditorApplication.timeSinceStartup+2;
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetInt(Key,0)>0){
                SessionState.SetInt(Key,0);
                var saved=SessionState.GetString(Key+"setup","");
                if(saved!="")EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<Setup>(saved).scenes);
            }
        };
    }
    static void Tick(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
        if(File.Exists(Root+"play.request")&&!EditorApplication.isPlayingOrWillChangePlaymode){
            if(Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))return;
            File.Delete(Root+"play.request");SessionState.SetString(Key+"setup",JsonUtility.ToJson(new Setup{scenes=EditorSceneManager.GetSceneManagerSetup()}));
            SessionState.SetInt(Key,1);SessionState.SetInt(Key+"course",0);EditorSceneManager.OpenScene("Assets/Scenes/Consist.unity");EditorApplication.isPlaying=true;return;
        }
        int step=SessionState.GetInt(Key,0);if(step==0||!EditorApplication.isPlaying)return;
        try{
            bool training=SessionState.GetInt(Key+"course",0)==0;
            if(step==1){StageMissions.Select(training?StageMissions.Course.Training:StageMissions.Course.Normal);StageMissions.Enter(1);SessionState.SetInt(Key,2);next=EditorApplication.timeSinceStartup+3;return;}
            var p=UnityEngine.Object.FindAnyObjectByType<PhysicsMng>();if(!p||!p.IsStage)return;
            string phase=typeof(PhysicsMng).GetField("stagePhase",Flags).GetValue(p).ToString();
            if(phase=="Error")throw new Exception("Stage loading error");
            string prefix=training?"training":"normal";
            var cue=MatchEquipmentRuntime.Shooter;
            if(cue.PowerScale!=1||cue.TipScale!=1||Mathf.Abs(cue.GuideScale-.2f)>.0001f||cue.CueVisual!="")throw new Exception("Live stage cue differs from required profile");
            void Click(string method)=>typeof(PhysicsMng).GetMethod(method,Flags).Invoke(p,null);
            if(step==2&&phase=="Intro"){
                ScreenCapture.CaptureScreenshot(Root+prefix+"-intro.png");Click("StartStageGuide");SessionState.SetInt(Key,21);next=EditorApplication.timeSinceStartup+.3;return;
            }
            if(step==21){
                var labels=(RectTransform[])typeof(PhysicsMng).GetField("stageObjectLabels",Flags).GetValue(p);
                if(labels.Any(l=>!l||!l.gameObject.activeInHierarchy))throw new Exception("Object identity introduction missing");
                if(labels.Any(l=>!l.GetComponent<CanvasRenderer>()||!l.GetComponent<StageObjectMarker>().mainTexture))throw new Exception("Object marker artwork missing");
                ScreenCapture.CaptureScreenshot(Root+prefix+"-objects.png");SessionState.SetInt(Key,3);return;
            }
            if(step==3&&phase=="Aim"){
                var point=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.BallPointSmall>();
                var pointButton=point.GetComponent<Button>();
                pointButton.onClick.Invoke();
                if(!point.pointBig.activeSelf)throw new Exception("Point selector must open while aiming");
                typeof(Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.BallPointSmall).GetMethod("LateUpdate",Flags).Invoke(point,null);
                if(!point.pointBig.activeSelf)throw new Exception("Point selector closed itself while editing");
                point.pointBig.SetActive(false);point.blindBack.SetActive(false);
                ShotCtrl.canControl=false;pointButton.onClick.Invoke();
                if(point.pointBig.activeSelf)throw new Exception("Point selector opened with cue locked");
                ShotCtrl.canControl=true;
                var labels=(RectTransform[])typeof(PhysicsMng).GetField("stageObjectLabels",Flags).GetValue(p);
                if(labels.Any(l=>l&&l.gameObject.activeSelf))throw new Exception("Object labels did not hide after introduction");
                var source=(RectTransform)typeof(PhysicsMng).GetField("stageReference",Flags).GetValue(p);
                if(training&&(!source||!source.gameObject.activeInHierarchy||!source.GetComponentInChildren<StageVideoIcon>()))throw new Exception("Training source/icon missing");
                if(training&&!source.GetComponentInChildren<StageVideoIcon>().GetComponent<CanvasRenderer>())throw new Exception("Training source icon renderer missing");
                if(!training&&source)throw new Exception("Normal course shows training attribution");
                SessionState.SetInt(Key,4);next=EditorApplication.timeSinceStartup+1;return;
            }
            if(step==4){ScreenCapture.CaptureScreenshot(Root+prefix+"-aim.png");SessionState.SetInt(Key,40);next=EditorApplication.timeSinceStartup+.5;return;}
            if(step==40){
                var phaseField=typeof(PhysicsMng).GetField("stagePhase",Flags);
                phaseField.SetValue(p,Enum.Parse(phaseField.FieldType,"Shooting"));Click("UpdateStageQuickRetry");
                SessionState.SetInt(Key,41);next=EditorApplication.timeSinceStartup+.5;return;
            }
            if(step==41){ScreenCapture.CaptureScreenshot(Root+prefix+"-retry.png");SessionState.SetInt(Key,42);next=EditorApplication.timeSinceStartup+.5;return;}
            if(step==42){Click("AimStage");Click("PlayStageDemo");if(!p.IsPracticeReplay)throw new Exception("Demo did not start");SessionState.SetInt(Key,5);next=EditorApplication.timeSinceStartup+2;return;}
            if(step==5){ScreenCapture.CaptureScreenshot(Root+prefix+"-demo.png");SessionState.SetInt(Key,6);return;}
            if(step==6&&!p.IsPracticeReplay&&phase=="Aim"){
                ValidateQuickRetry(p);
                if(training){SessionState.SetInt(Key+"course",1);SessionState.SetInt(Key,1);return;}
                File.WriteAllText(Root+"play-result.txt","PASS: both real stage scenes; introduction, demo, moving-ball retry without additional charge, duplicate click, exhaustion and saved success");
                EditorApplication.isPlaying=false;
            }
        }catch(Exception e){File.WriteAllText(Root+"play-result.txt",e.ToString());EditorApplication.isPlaying=false;}
    }
    static void ValidateQuickRetry(PhysicsMng p)
    {
        string key=(string)typeof(StageMissions).GetMethod("Key",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{1});
        bool existed=PlayerPrefs.HasKey(key);int saved=PlayerPrefs.GetInt(key);
        object Call(string name)=>typeof(PhysicsMng).GetMethod(name,Flags).Invoke(p,null);
        void Check(bool ok,string reason){if(!ok)throw new Exception("Quick retry: "+reason);}
        try {
            PlayerPrefs.SetInt(key,0);Call("AimStage");
            var start=p.ballcs.Select(b=>b.body.position).ToArray();
            Check((bool)Call("BeginStageShot"),"shot starts");
            typeof(PhysicsMng).GetField("<inMove>k__BackingField",Flags).SetValue(p,true);
            p.ballcs[0].body.position+=Vector3.right*.1f;p.ballcs[0].body.linearVelocity=Vector3.right;
            var retry=(Button)typeof(PhysicsMng).GetField("stageQuickRetry",Flags).GetValue(p);
            Check(retry.gameObject.activeInHierarchy,"button visible immediately after shot");
            var point=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.BallPointSmall>();
            point.GetComponent<Button>().onClick.Invoke();Check(!point.pointBig.activeSelf,"point selector blocked during moving shot");
            Check(retry.targetGraphic is Image&&((Image)retry.targetGraphic).sprite,"retry image present");
            retry.onClick.Invoke();
            Check(!p.inMove&&ShotCtrl.canControl,"moving shot immediately returns to aiming");
            Check(StageMissions.Spent(1)==1,"retry does not charge an extra attempt");
            Check(!retry.gameObject.activeSelf,"button hides during aiming");
            for(int i=0;i<start.Length;i++)if(p.ballcs[i].gameObject.activeSelf)
                Check((p.ballcs[i].body.position-start[i]).sqrMagnitude<.000001f&&p.ballcs[i].body.linearVelocity==Vector3.zero,"restored initial balls");
            retry.onClick.Invoke();Check(StageMissions.Spent(1)==1,"duplicate click harmless");
            PlayerPrefs.SetInt(key,5);Call("BeginStageShot");retry.onClick.Invoke();
            Check(StageMissions.Spent(1)==6&&typeof(PhysicsMng).GetField("stagePhase",Flags).GetValue(p).ToString()=="Exhausted","sixth attempt requires refill");
            PlayerPrefs.SetInt(key,0);Call("AimStage");Call("BeginStageShot");StageMissions.Win(6);retry.onClick.Invoke();
            Check(StageMissions.Best(1)==6&&StageMissions.Spent(1)==0,"saved success survives retry");
        } finally {
            if(existed)PlayerPrefs.SetInt(key,saved);else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
