using System;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using Assets.TutorialInfo.Scripts.TableSet06.Excert.Match;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ReplaySlotDeleteValidation
{
 const string Folder="Logs/ReplaySlotDelete/";
 static ReplaySlotDeleteValidation(){EditorApplication.update+=()=>{
  if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
  File.Delete(Folder+"run.request");Run();
 };}
 [MenuItem("Tools/Magic Online/Validate Replay Slot Deletion")]
 public static void Run()
 {
  Directory.CreateDirectory(Folder);int checks=0;
  const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
  var mode=typeof(PracticeSceneFlow).GetField("<SelectedMode>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic);var oldMode=mode.GetValue(null);
  var coach=typeof(PoolCoach).GetField("_instance",BindingFlags.Static|BindingFlags.NonPublic);var oldCoach=coach.GetValue(null);coach.SetValue(null,new PoolCoach());
  typeof(PoolCoach).GetField("<Configuration>k__BackingField",flags).SetValue(PoolCoach.Instance,MatchConfiguration.Practice(4,true));
  var scene=EditorSceneManager.NewPreviewScene();string testDirectory=null;
  try{
   void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
   foreach(var selectedMode in new[]{PracticeSceneFlow.Mode.Replay,PracticeSceneFlow.Mode.MatchReplay}){
    mode.SetValue(null,selectedMode);
    var host=new GameObject("Inactive replay delete test");host.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host,scene);
    var physics=host.AddComponent<PhysicsMng>();var shot=host.AddComponent<ShotCtrl>();
    void Set(string name,object value)=>typeof(PhysicsMng).GetField(name,flags).SetValue(physics,value);
    T Get<T>(string name)=>(T)typeof(PhysicsMng).GetField(name,flags).GetValue(physics);
    void Call(string name)=>typeof(PhysicsMng).GetMethod(name,flags).Invoke(physics,null);
    var canvas=new GameObject("Delete UI",typeof(RectTransform),typeof(Canvas));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvas,scene);
    canvas.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
    var panel=new GameObject("Panel",typeof(RectTransform)).GetComponent<RectTransform>();panel.SetParent(canvas.transform,false);panel.sizeDelta=new Vector2(730,224);
    Set("replayPanel",panel);Set("matchReplayList",panel);Set("shotController",shot);Set("replayLoadMode",true);
    var undo=new GameObject("Undo",typeof(RectTransform),typeof(Image),typeof(Button));undo.transform.SetParent(panel,false);
    var label=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));label.transform.SetParent(undo.transform,false);label.GetComponent<TMP_Text>().font=Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");Set("undoButton",undo.GetComponent<Button>());
    var input=new GameObject("Title",typeof(RectTransform),typeof(TMP_InputField));input.transform.SetParent(panel,false);Set("replayTitle",input.GetComponent<TMP_InputField>());
    Set("selectedReplayFolder",Guid.NewGuid().ToString("N"));testDirectory=physics.ReplaySlotDirectory;Directory.CreateDirectory(testDirectory);
    File.WriteAllBytes(Path.Combine(testDirectory,"slot01.bin"),new byte[]{1,2});File.WriteAllText(Path.Combine(testDirectory,"slot01.title.txt"),"삭제 테스트");
    Set("selectedReplaySlot",-1);Call("UpdateReplayDeleteControl");var button=Get<Button>("replayDelete");
    Check(button.gameObject.activeSelf&&!button.interactable,"Delete visible but disabled without selected slot: "+selectedMode);
    Set("selectedReplaySlot",0);Call("UpdateReplayDeleteControl");Check(button.interactable,"Saved slot enables delete: "+selectedMode);
    button.onClick.Invoke();var dialog=Get<GameObject>("replayDeleteDialog");
    Check(dialog.activeSelf&&Get<TMP_Text>("replayDeletePrompt").text.Contains("01번"),"Confirmation identifies selected slot: "+selectedMode);
    Check(File.Exists(Path.Combine(testDirectory,"slot01.bin")),"Opening confirmation does not delete: "+selectedMode);
    Call("CloseReplayDeleteDialog");Check(!dialog.activeSelf&&File.Exists(Path.Combine(testDirectory,"slot01.bin")),"Cancel keeps recording: "+selectedMode);
    button.onClick.Invoke();Set("selectedReplaySlot",1);Call("ConfirmReplaySlotDeletion");
    Check(File.Exists(Path.Combine(testDirectory,"slot01.bin")),"Changed selection invalidates stale confirmation: "+selectedMode);
    Set("selectedReplaySlot",0);button.onClick.Invoke();Call("ConfirmReplaySlotDeletion");
    Check(!File.Exists(Path.Combine(testDirectory,"slot01.bin"))&&!File.Exists(Path.Combine(testDirectory,"slot01.title.txt")),"Confirm removes recording and title: "+selectedMode);
    Check(Get<int>("selectedReplaySlot")==-1&&Get<int>("replayTitleSlot")==-1&&input.GetComponent<TMP_InputField>().text=="","Selection and title editor cleared: "+selectedMode);
    Check(!button.interactable&&!dialog.activeSelf,"Delete disabled and dialog closed after deletion: "+selectedMode);
    Check(Directory.GetFiles(Path.Combine(testDirectory,".deleted-slots"),"*.bin",SearchOption.AllDirectories).Length==1,"Local backup retained: "+selectedMode);
    Call("CommitReplayTitle");Check(!File.Exists(Path.Combine(testDirectory,"slot01.title.txt")),"End-edit cannot recreate deleted title: "+selectedMode);
    Directory.Delete(testDirectory,true);testDirectory=null;UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(canvas);
   }
   File.WriteAllText(Folder+"result.txt",$"PASS: {checks} individual/match replay delete UI checks");
  }catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
  finally{if(testDirectory!=null&&Directory.Exists(testDirectory))Directory.Delete(testDirectory,true);EditorSceneManager.ClosePreviewScene(scene);mode.SetValue(null,oldMode);coach.SetValue(null,oldCoach);}
 }
}
