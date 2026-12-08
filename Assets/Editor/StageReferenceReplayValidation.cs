using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class StageReferenceReplayValidation
{
    const string Folder="Logs/StageReferenceReplay/";
    static StageReferenceReplayValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Shared Stage Replays")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);var scene=EditorSceneManager.NewPreviewScene();
        var root=new GameObject("SharedStageReplayValidation");root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);int slot=0;
        try{
            int checks=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
            var table=root.AddComponent<PhysicsMng>();table.ballcs=new BallC[4];
            var read=typeof(PhysicsMng).GetMethod("ReadReplay",BindingFlags.Instance|BindingFlags.NonPublic);
            var catalogAsset=Resources.Load<TextAsset>("StageReplaySeeds/catalog");Check(catalogAsset,"Catalog resource available");
            var catalog=JsonUtility.FromJson<BundledStageReplays.Catalog>(catalogAsset.text);Check(catalog.entries.Length==61,"61 records in Unity catalog");
            foreach(var entry in catalog.entries){
                slot=entry.slot;var asset=Resources.Load<TextAsset>($"StageReplaySeeds/slot{slot:00}");Check(asset,"Replay resource available: "+slot);
                using(var reader=new BinaryReader(new MemoryStream(asset.bytes))){
                    var frames=(IList)Activator.CreateInstance(read.GetParameters()[1].ParameterType);
                    read.Invoke(table,new object[]{reader,frames,0,0f,null});
                    Check(frames.Count>1&&reader.BaseStream.Position==reader.BaseStream.Length,"Production replay reader accepts slot "+slot);
                }
                Resources.UnloadAsset(asset);
            }
            Resources.UnloadAsset(catalogAsset);File.WriteAllText(Folder+"result.txt",$"PASS: {checks} Unity resource and replay reader checks");
        }catch(Exception e){File.WriteAllText(Folder+"result.txt","Slot "+slot+": "+e);Debug.LogException(e);}
        finally{UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
