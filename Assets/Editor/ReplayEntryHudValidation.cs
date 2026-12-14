using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Pavilion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Opt-in smoke test for the two replay entry screens; never writes replay slots.
[InitializeOnLoad]
public static class ReplayEntryHudValidation
{
    const string Key="ReplayEntryHudValidation",Folder="Logs/ReplayEntryHud/";
    [Serializable] sealed class Setup {public SceneSetup[] scenes;}
    static double next;
    static ReplayEntryHudValidation(){
        EditorApplication.update+=Tick;
        EditorApplication.playModeStateChanged+=s=>{
            next=EditorApplication.timeSinceStartup+2;
            if(s==PlayModeStateChange.EnteredEditMode&&SessionState.GetInt(Key,0)>0){
                SessionState.SetInt(Key,0);
                EditorSceneManager.RestoreSceneManagerSetup(JsonUtility.FromJson<Setup>(SessionState.GetString(Key+"setup","")).scenes);
            }
        };
    }
    static void Tick(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
        if(File.Exists(Folder+"run.request")&&!EditorApplication.isPlayingOrWillChangePlaymode){
            if(Enumerable.Range(0,UnityEngine.SceneManagement.SceneManager.sceneCount).Any(i=>UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty))return;
            File.Delete(Folder+"run.request");SessionState.SetString(Key+"setup",JsonUtility.ToJson(new Setup{scenes=EditorSceneManager.GetSceneManagerSetup()}));
            SessionState.SetInt(Key,1);EditorSceneManager.OpenScene("Assets/Scenes/Consist.unity");EditorApplication.isPlaying=true;return;
        }
        int step=SessionState.GetInt(Key,0);if(step==0||!EditorApplication.isPlaying)return;
        try {
            if(step==3){
                var panel=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.PnlMatch>();
                panel.transform.Find("BtnMatchEnd").GetComponent<Button>().onClick.Invoke();
                SessionState.SetInt(Key,6);next=EditorApplication.timeSinceStartup+3;return;
            }
            if(step==6){
                if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Consist")throw new Exception("Original exit image did not return to menu");
                PracticeSceneFlow.Enter(PracticeSceneFlow.Mode.MatchReplay);SessionState.SetInt(Key,4);next=EditorApplication.timeSinceStartup+5;return;
            }
            if(step==1){PracticeSceneFlow.Enter(PracticeSceneFlow.Mode.Replay);SessionState.SetInt(Key,2);next=EditorApplication.timeSinceStartup+5;return;}
            if(step==2||step==4){
                var panel=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.PnlMatch>();
                if(!panel)throw new Exception("Replay scene did not open");
                var hud=panel.GetComponent<MatchHudView>();
                if(!hud||!hud.DesignRoot||!hud.DesignRoot.gameObject.activeInHierarchy)throw new Exception("Practice HUD missing from replay entry");
                var shell=hud.DesignRoot.Find("PaintedBlackGoldShell").GetComponent<RawImage>();
                if(!shell.enabled||!shell.texture)throw new Exception("Current HUD shell is not visible");
                if(panel.transform.Find("PlayerBoxs").GetComponent<Image>().enabled)throw new Exception("Legacy white panel still visible");
                var timer=GameObject.Find("Table/UI_TOP");if(timer&&timer.activeInHierarchy)throw new Exception("Legacy timer still visible");
                if(hud.ShowLevels)throw new Exception("Entry HUD should use anonymous practice presentation");
                if(hud.ActiveSide!=-1||hud.TimerRunning||hud.RemainingRatio!=0)throw new Exception("Replay entry must leave both sides inactive");
                {
                    var controls=GameObject.Find("Practice Replay Controls");
                    var operations=controls.transform.Find("Match Replay Operations Toggle").GetComponent<Button>();
                    var list=controls.transform.Find("Match Replay List Toggle").GetComponent<Button>();
                    foreach(var button in new[]{operations,list}){
                        if(!button.GetComponent<Image>().sprite)throw new Exception("Replay action image missing");
                        if(button.GetComponentInChildren<TMPro.TMP_Text>(true).enabled)throw new Exception("Duplicate button label");
                        var rect=(RectTransform)button.transform;if(Mathf.Abs(rect.rect.width-rect.rect.height)>1)throw new Exception("Replay action must be square");
                    }
                    if(controls.transform.Find("Replay Exit").gameObject.activeSelf)throw new Exception("Legacy text exit visible");
                    operations.onClick.Invoke();if(controls.transform.Find("Match Replay Operations").gameObject.activeSelf)throw new Exception("Operations toggle off");
                    operations.onClick.Invoke();list.onClick.Invoke();
                    if(!controls.transform.Find("Match Replay List").gameObject.activeSelf)throw new Exception("List toggle on");
                    var listRect=(RectTransform)controls.transform.Find("Match Replay List");
                    if(listRect.anchorMin!=new Vector2(.5f,1)||listRect.pivot!=new Vector2(.5f,1)||Mathf.Abs(listRect.anchoredPosition.x)>1)throw new Exception("Individual list must open at top centre");
                    if(!panel.transform.Find("BtnMatchEnd").gameObject.activeInHierarchy)throw new Exception("Original exit hidden");
                    if(listRect.rect.width!=1070||!listRect.Find("Replay Folder Rename"))throw new Exception("Expanded list / rename missing");
                    var slots=listRect.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("Replay Slot "));
                    if(slots!=30)throw new Exception("Expected 30 visible slots, got "+slots);
                    if(step==4){
                        var jump=controls.transform.Find("Match Replay Jump Toggle").GetComponent<Button>();
                        if(!jump.gameObject.activeInHierarchy||!jump.GetComponent<Image>().sprite)throw new Exception("Jump artwork missing");
                    }
                }
                ScreenCapture.CaptureScreenshot(Folder+(step==2?"individual":"match")+".png");
                SessionState.SetInt(Key,step==2?3:5);next=EditorApplication.timeSinceStartup+1;return;
            }
            if(step==5){
                var physics=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.PhysicsMng>();
                physics.SelectReplaySlot(0);
                SessionState.SetInt(Key,8);next=EditorApplication.timeSinceStartup+5;return;
            }
            if(step==8){
                var controls=GameObject.Find("Practice Replay Controls");
                var jump=controls.transform.Find("Match Replay Jump Toggle").GetComponent<Button>();
                if(!jump.interactable)throw new Exception("Loaded match has no jump navigation");
                jump.onClick.Invoke();
                if(controls.transform.Find("Match Replay List").gameObject.activeSelf)throw new Exception("Jump must not overlap list");
                var panel=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.PnlMatch>();
                if(!panel.transform.Find("BtnMatchEnd").GetComponent<Button>().targetGraphic.enabled)throw new Exception("Recorded presentation hides live exit image");
                ScreenCapture.CaptureScreenshot(Folder+"match-loaded.png");
                SessionState.SetInt(Key,9);next=EditorApplication.timeSinceStartup+1;return;
            }
            if(step==9){
                var panel=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.PnlMatch>();
                panel.transform.Find("BtnMatchEnd").GetComponent<Button>().onClick.Invoke();SessionState.SetInt(Key,7);next=EditorApplication.timeSinceStartup+3;return;
            }
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Consist")throw new Exception("Match replay exit did not return to menu");
            File.WriteAllText(Folder+"result.txt","PASS: both replay entries, 30 slots, expanded top-centre list, rename control, icon toggles and original image exit navigation");
            EditorApplication.isPlaying=false;
        } catch(Exception ex){File.WriteAllText(Folder+"result.txt",ex.ToString());EditorApplication.isPlaying=false;}
    }
}
