using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Assets.Scripts.Exert.Match;
using Assets.Scripts.Sight.Vital.Pavilion;
using Assets.Scripts.Sight.Surface.Pavilion;

[InitializeOnLoad]
public static class RematchGuideValidation
{
    const string Folder="Logs/RematchGuide/";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static RematchGuideValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Rematch Guide Hidden")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Pavilion.unity");
        var stateField=typeof(PoolLogic).GetField("_gameState",BindingFlags.NonPublic|BindingFlags.Static);var savedState=stateField.GetValue(null);
        try
        {
            var roots=scene.GetRootGameObjects();var shot=roots.SelectMany(r=>r.GetComponentsInChildren<ShotCtrl>(true)).Single();
            var panel=roots.SelectMany(r=>r.GetComponentsInChildren<PnlMatch>(true)).Single();
            var cue=roots.SelectMany(r=>r.GetComponentsInChildren<LineRenderer>(true)).Where(l=>l.name.StartsWith("CueLine",StringComparison.Ordinal)).ToArray();
            var target=roots.SelectMany(r=>r.GetComponentsInChildren<LineRenderer>(true)).Where(l=>l.name.StartsWith("BallLine",StringComparison.Ordinal)).ToArray();
            Check(cue.Length>0&&target.Length>0,"Actual multiplayer cue and target guides loaded");
            void Set(string name,object value){typeof(ShotCtrl).GetField(name,Flags).SetValue(shot,value);}
            Set("cueBallLines",cue);Set("targetBallLines",target);Set("pnlMatch",panel);
            var wheel=roots.Single(r=>r.name=="Table").transform.Find("DetailTurn");
            Check(wheel&&wheel.Find("DetailTurnPos"),"Actual multiplayer rotation control loaded");
            shot.turnHandle=wheel.Find("DetailTurnPos");
            typeof(PnlMatch).GetField("shotController",Flags).SetValue(panel,shot);
            var marker=new GameObject("Test contact marker",typeof(MeshRenderer));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(marker,scene);var renderer=marker.GetComponent<MeshRenderer>();Set("ballCheckerRenderer",renderer);
            var overlap=new GameObject("Test overlap",typeof(RectTransform));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(overlap,scene);Set("overlapPanel",overlap.GetComponent<RectTransform>());
            void Fill()
            {
                wheel.gameObject.SetActive(true);
                foreach(var line in cue.Concat(target)){line.positionCount=2;line.SetPosition(0,Vector3.zero);line.SetPosition(1,Vector3.forward);}
                renderer.forceRenderingOff=false;overlap.SetActive(true);Set("pendingPreview",true);Set("predictionDirty",false);
            }
            void CheckHidden(string stage)
            {
                Check(!wheel.gameObject.activeSelf,stage+": rotation control and its input hidden");
                Check(cue.Concat(target).All(l=>l.positionCount==0),stage+": all aiming paths cleared");
                Check(renderer.forceRenderingOff&&!overlap.activeSelf,stage+": contact marker and overlap hidden");
                Check(!(bool)typeof(ShotCtrl).GetField("pendingPreview",Flags).GetValue(shot)&&(bool)typeof(ShotCtrl).GetField("predictionDirty",Flags).GetValue(shot),stage+": pending preview discarded and next match marked fresh");
            }
            Fill();panel.HideAimPreview();CheckHidden("Immediate result entry");
            var state=new PoolState();stateField.SetValue(null,state);
            panel.gameObject.SetActive(false);
            var late=typeof(ShotCtrl).GetMethod("LateUpdate",Flags);
            for(int frame=0;frame<3;frame++){Fill();late.Invoke(shot,null);CheckHidden("Rematch lounge frame "+frame);}
            panel.gameObject.SetActive(true);state.gameIsComplete=true;
            Fill();late.Invoke(shot,null);CheckHidden("Completed match while old panel still active");
            state.gameIsComplete=false;panel.gameObject.SetActive(false);
            Fill();late.Invoke(shot,null);CheckHidden("Lobby after game state reset");
            panel.gameObject.SetActive(true);
            late.Invoke(shot,null);
            Check(wheel.gameObject.activeSelf,"Rotation control restored for the next active match");
            MultiplayerGuideValidation.Run();checks++;
            MultiplayerGuidePowerValidation.Run();checks++;
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Actual Pavilion guides cleared on result entry, no redraw in lounge or finished match, markers hidden, prediction invalidated. Existing remote-guide and power regressions pass. No two-client network session started.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{stateField.SetValue(null,savedState);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
