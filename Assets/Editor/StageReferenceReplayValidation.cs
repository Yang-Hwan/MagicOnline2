using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Exert.Network;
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
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);int slot=0;string temporaryDirectory=null;
        var mode=typeof(PracticeSceneFlow).GetField("<SelectedMode>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic);var previousMode=mode.GetValue(null);
        var coachField=typeof(Assets.TutorialInfo.Scripts.TableSet06.Excert.Match.PoolCoach).GetField("_instance",BindingFlags.Static|BindingFlags.NonPublic);var previousCoach=coachField.GetValue(null);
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
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var legacy=Resources.Load<TextAsset>("StageReplaySeeds/slot01").bytes;
            var oldFrames=(IList)Activator.CreateInstance(read.GetParameters()[1].ParameterType);
            using(var reader=new BinaryReader(new MemoryStream(legacy)))read.Invoke(table,new object[]{reader,oldFrames,0,0f,null});
            Check(typeof(PhysicsMng).GetField("parsedReplayCueEquipment",flags).GetValue(table)==null,"Existing records do not invent cue identity or abilities");
            int header;using(var reader=new BinaryReader(new MemoryStream(legacy))){reader.BaseStream.Position=24;bool stroke=reader.ReadBoolean();if(stroke)reader.BaseStream.Position+=32;header=(int)reader.BaseStream.Position;}
            var recorded=new MatchEquipmentProfile{CueId=17,CueVisual="Gameplay/ShopCues/Seraphim",Power=72,FollowThrough=65,Tip=54,Guide=33,ShotSeconds=61,Ability=new CueAbilitySettings{Grade="C"}};
            byte[] bytes;
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
                var prefix=new byte[header];Array.Copy(legacy,prefix,header);Array.Copy(BitConverter.GetBytes(6),0,prefix,4,4);writer.Write(prefix);
                ReplayCueSnapshot.Write(writer,recorded);writer.Write(legacy,header,legacy.Length-header);bytes=stream.ToArray();
            }
            var newFrames=(IList)Activator.CreateInstance(read.GetParameters()[1].ParameterType);object[] args;
            using(var reader=new BinaryReader(new MemoryStream(bytes))){args=new object[]{reader,newFrames,0,0f,null};read.Invoke(table,args);}
            var parsed=(MatchEquipmentProfile)typeof(PhysicsMng).GetField("parsedReplayCueEquipment",flags).GetValue(table);
            Check(parsed.CueId==17&&parsed.CueVisual==recorded.CueVisual&&newFrames.Count==oldFrames.Count,"Version 6 reader preserves cue identity and all old motion frames");
            var mission=new StageMissions.Mission();Check(mission.ResolveCueEquipment(parsed).PowerScale==recorded.PowerScale,"Mission defaults use recorded effective power");
            Check(mission.ResolveCueEquipment(null).PowerScale==1,"Existing mission without metadata keeps neutral power");
            MatchEquipmentRuntime.SetStageCue(mission.ResolveCueEquipment(parsed));
            var stage=(MatchEquipmentProfile)typeof(MatchEquipmentRuntime).GetField("stageProfile",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            Check(stage.TipScale==recorded.TipScale&&stage.GuideScale==recorded.GuideScale&&stage.TurnSeconds(30)==recorded.TurnSeconds(30),"Stage applies tip, guide and time from recording");
            // Exercise the production save path without touching a user slot.
            mode.SetValue(null,PracticeSceneFlow.Mode.FourBall);
            coachField.SetValue(null,new Assets.TutorialInfo.Scripts.TableSet06.Excert.Match.PoolCoach());
            var shot=root.AddComponent<ShotCtrl>();table.shotController=shot;
            var liveFrames=(IList)typeof(PhysicsMng).GetField("replayFrames",flags).GetValue(table);foreach(var frame in newFrames)liveFrames.Add(frame);
            typeof(PhysicsMng).GetField("replayCueEquipment",flags).SetValue(table,ReplayCueSnapshot.Copy(parsed));
            typeof(PhysicsMng).GetField("replayStroke",flags).SetValue(table,args[4]);typeof(PhysicsMng).GetField("replayCueId",flags).SetValue(table,args[2]);typeof(PhysicsMng).GetField("replayStep",flags).SetValue(table,args[3]);
            typeof(PhysicsMng).GetField("selectedReplayFolder",flags).SetValue(table,Guid.NewGuid().ToString("N"));temporaryDirectory=table.ReplaySlotDirectory;
            Check(table.SaveReplaySlot(0),"Production save path writes cue-bearing recording");
            using(var reader=new BinaryReader(File.OpenRead(Path.Combine(temporaryDirectory,"slot01.bin")))){
                Check(reader.ReadInt32()==0x4D525031&&reader.ReadInt32()==6,"New recordings use version 6");reader.BaseStream.Position=0;
                var frames=(IList)Activator.CreateInstance(read.GetParameters()[1].ParameterType);read.Invoke(table,new object[]{reader,frames,0,0f,null});
            }
            parsed=(MatchEquipmentProfile)typeof(PhysicsMng).GetField("parsedReplayCueEquipment",flags).GetValue(table);
            Check(parsed.CueId==recorded.CueId&&parsed.Power==recorded.Power&&parsed.Ability.Grade=="C","Production save/read retains captured cue levels");
            using(var reader=new BinaryReader(new MemoryStream(legacy)))read.Invoke(table,new object[]{reader,Activator.CreateInstance(read.GetParameters()[1].ParameterType),0,0f,null});
            Check(typeof(PhysicsMng).GetField("parsedReplayCueEquipment",flags).GetValue(table)==null,"Loading old record clears metadata from preceding new record");
            Resources.UnloadAsset(catalogAsset);File.WriteAllText(Folder+"result.txt",$"PASS: {checks} Unity resource, replay cue and mission checks");
        }catch(Exception e){File.WriteAllText(Folder+"result.txt","Slot "+slot+": "+e);Debug.LogException(e);}
        finally{if(temporaryDirectory!=null&&Directory.Exists(temporaryDirectory))Directory.Delete(temporaryDirectory,true);MatchEquipmentRuntime.SetStageCue(null);mode.SetValue(null,previousMode);coachField.SetValue(null,previousCoach);UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
