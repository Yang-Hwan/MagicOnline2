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
public static class ReplayFolderRenameValidation
{
 const string Folder="Logs/ReplayFolderRename/";
 static ReplayFolderRenameValidation(){EditorApplication.update+=()=>{
  if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
  File.Delete(Folder+"run.request");Run();
 };}
 [MenuItem("Tools/Magic Online/Validate Replay Folder Renaming")]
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
    var host=new GameObject("Inactive folder rename test");host.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host,scene);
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
    Check(physics.ActiveReplaySlotCount==(selectedMode==PracticeSceneFlow.Mode.Replay ? 30 : 20),"Individual 30 / match 20 slots");
    string id=physics.SelectedReplayFolder;
    string oldName="RenameTest-"+id;
    string newName="기술 연습 수정-"+id.Substring(0,8);
    File.WriteAllText(Path.Combine(testDirectory,"name.txt"),oldName);
    byte[] recording={1,2,3,4};
    File.WriteAllBytes(Path.Combine(testDirectory,"slot01.bin"),recording);
    File.WriteAllText(Path.Combine(testDirectory,"slot01.title.txt"),"쓰리뱅크");
    Set("selectedReplaySlot",0);
    Check(physics.RenameReplayFolder(id,newName),"Rename succeeds: "+selectedMode);
    Check(physics.SelectedReplayFolder==id && physics.ReplaySlotDirectory==testDirectory && Get<int>("selectedReplaySlot")==0,"Stable folder identity and selected slot");
    Check(File.ReadAllBytes(Path.Combine(testDirectory,"slot01.bin")).Length==4 && File.ReadAllText(Path.Combine(testDirectory,"slot01.title.txt"))=="쓰리뱅크","Recording and slot title retained");
    Check(physics.GetReplayFolders().Exists(f=>f.Id==id&&f.Name==newName),"Name survives re-reading folders");
    Check(physics.RenameReplayFolder(id,newName),"Unchanged name accepted");
    Check(!physics.RenameReplayFolder(id,"  ")&&!physics.RenameReplayFolder(id,"기본"),"Empty and duplicate names rejected");
    Check(File.ReadAllText(Path.Combine(testDirectory,"name.txt"))==newName,"Rejected name preserves metadata");
    Check(!physics.RenameReplayFolder("","changed")&&!physics.RenameReplayFolder("../escape","changed"),"Built-in and invalid folder IDs rejected");
    Check(physics.RenameReplayFolder(id,new string('가',45)),"Long name normalized");
    Check(File.ReadAllText(Path.Combine(testDirectory,"name.txt")).Length==40,"40-character limit");
    Check(!File.Exists(Path.Combine(testDirectory,"name.txt.rename.tmp")),"Temporary metadata cleaned up");
    if(selectedMode==PracticeSceneFlow.Mode.Replay) {
        Check(physics.SetReplaySlotTitle(29,"30번 저장 제목"),"Slot 30 accepts metadata");
        Check(physics.GetReplaySlotTitle(29)=="30번 저장 제목","Slot 30 metadata survives read");
        Check(!physics.SetReplaySlotTitle(30,"범위 밖"),"Slot 31 rejected in regular folder");
    }
    if(selectedMode==PracticeSceneFlow.Mode.Replay) {
        Call("UpdateReplayFolders");
        Check(Get<Button>("replayFolderRename").interactable,"Rename action available for user folder");
        Set("selectedReplayFolder","");Call("UpdateReplayFolders");
        Check(!Get<Button>("replayFolderRename").interactable,"Default folder rename disabled");
    }
    Directory.Delete(testDirectory,true);testDirectory=null;UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(canvas);
   }
   ReplaySplitControlsValidation.RunIndividual();
   File.WriteAllText(Folder+"result.txt",$"PASS: {checks} folder rename and recording preservation checks");
  }catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
  finally{if(testDirectory!=null&&Directory.Exists(testDirectory))Directory.Delete(testDirectory,true);EditorSceneManager.ClosePreviewScene(scene);mode.SetValue(null,oldMode);coach.SetValue(null,oldCoach);}
 }
}
