using System;
using System.IO;
using System.Reflection;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class WordBalloonValidation
{
    const string Folder="Logs/WordBalloon/";
    static WordBalloonValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Word Balloon Lifecycle")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);var scene=EditorSceneManager.NewPreviewScene();
        var root=new GameObject("WordBalloonValidation");root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        try {
            int checks=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
            var table=root.AddComponent<PhysicsMng>();
            GameObject Child(string name,params Type[] types){var go=new GameObject(name,types);go.transform.SetParent(root.transform,false);return go;}
            var balloon=Child("Balloon",typeof(RectTransform)).AddComponent<WordBalloonCtrl>();
            var text=Child("Text",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            void Set(string name,object value)=>typeof(WordBalloonCtrl).GetField(name,flags).SetValue(balloon,value);
            Set("rect",(RectTransform)balloon.transform);Set("msgBox",text);Set("physicsManager",table);
            var ball=Child("Ball").AddComponent<BallC>();var other=Child("OtherBall").AddComponent<BallC>();
            int Subscribers(BallC value)=>((Delegate)typeof(BallC).GetField("OnCueBallMoveScreen",flags).GetValue(value))?.GetInvocationList().Length??0;
            balloon.MsgClose();balloon.MsgClose();Check(text.text=="","Closing before opening and repeated close are safe");
            balloon.MsgOpen(-1,"invalid");balloon.MsgOpen(9,"invalid");Check(text.text=="","Invalid IDs and missing ball array are safe");
            table.ballcs=new[]{ball,other};balloon.MsgOpen(0,"first");Check(Subscribers(ball)==1&&text.text=="first","Valid message subscribes to its ball");
            int version=(int)typeof(WordBalloonCtrl).GetField("messageVersion",flags).GetValue(balloon);
            balloon.MsgOpen(0,"second");Check(Subscribers(ball)==1&&text.text=="second","Reopening does not duplicate event subscriptions");
            Check((int)typeof(WordBalloonCtrl).GetField("messageVersion",flags).GetValue(balloon)!=version,"Old message timer version is invalidated");
            balloon.MsgOpen(1,"other");Check(Subscribers(ball)==0&&Subscribers(other)==1,"Switching balls detaches previous event");
            table.ballcs=Array.Empty<BallC>();balloon.MsgClose();Check(Subscribers(other)==0&&text.text=="","Closing after ball-array replacement detaches actual ball safely");
            table.ballcs=new[]{ball};balloon.MsgOpen(0,"disable");typeof(WordBalloonCtrl).GetMethod("OnDisable",flags).Invoke(balloon,null);
            Check(Subscribers(ball)==0&&text.text=="","Disabling clears message and event subscription");
            File.WriteAllText(Folder+"result.txt",$"PASS: {checks} word balloon lifecycle checks");
        }catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
