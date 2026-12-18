using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys.ChartData;
using UnityEditor;
using Assets.Scripts.Prack.BackSys.GameData;
public static class CueGuideLengthValidation
{
    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.update+=()=>{
            const string request="Logs/cue-guide-length.request";
            if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            File.Delete(request);
            Run();
        };
    }
    static int checks;
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);checks++;}
    public static void Run()
    {
        checks=0;
        var originalHalls=BackendChart.skillMatchData;
        int originalHall=NetworkManager.hallIdx;
        var profile=(MatchEquipmentProfile)typeof(MatchEquipmentRuntime).GetField("basic",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        int saved=profile.Guide;var ability=profile.Ability;
        var root=new GameObject("Inactive guide fixture");root.SetActive(false);
        var material=new Material(Shader.Find("UI/Default"));
        try
        {
            profile.Ability=null;
            var hall=new SkillMatchData{HallIdx=345};
            BackendChart.skillMatchData=new List<SkillMatchData>{hall};
            NetworkManager.hallIdx=0;
            foreach(int tier in new[]{0,1,2,3,4})
            {
                hall.ArenaTier=tier;
                foreach(int guide in new[]{5,50,100})
                {
                    profile.Guide=guide;
                    float scale=MatchEquipmentRuntime.ArenaGuideScale(profile,hall.HallIdx);
                    Check(Mathf.Approximately(scale,tier>=3?.1f:guide/100f),"Arena guide tier "+tier);
                    Check(profile.Guide==guide && Mathf.Approximately(MatchEquipmentRuntime.ArenaGuideScale(profile,0),guide/100f),"Preserve owned cue and solo guide");
                    if(tier>=3)Check(Mathf.Approximately(Assets.Scripts.Often.CueGuideLength.CueLimit(3,scale),3.2f),"Restricted cue guide after contact");
                }
            }
            Check(Mathf.Approximately(Assets.Scripts.Often.CueGuideLength.CueLimit(3,1),5),"100 percent preserves approach and adds two units");
            Check(Mathf.Approximately(Assets.Scripts.Often.CueGuideLength.CueLimit(3,.5f),4),"50 percent preserves approach and adds one unit");
            Check(Mathf.Approximately(Assets.Scripts.Often.CueGuideLength.CueLimit(3,0),3),"Zero percent still reaches first contact");
            var bentPath=new List<Vector3>{Vector3.zero,new Vector3(3,0,0),new Vector3(3,0,4)};
            Check(!Assets.Scripts.Often.CueGuideLength.ReachesContact(bentPath,4.6f,.5f,1),"Target hidden before contact");
            Check(Assets.Scripts.Often.CueGuideLength.ReachesContact(bentPath,6,.5f,1),"Target visible exactly at contact");
            Check(Assets.Scripts.Often.CueGuideLength.ReachesContact(bentPath,4.6f,1,1),"Target visible past contact");
            Check(!Assets.Scripts.Often.CueGuideLength.ReachesContact(bentPath,6,1,2),"Use bent path distance, not straight distance");
            Check(!Assets.Scripts.Often.CueGuideLength.ReachesContact(bentPath,10,1,-1),"No predicted collision means no target guide");
            Check(!Assets.Scripts.Often.CueGuideLength.ReachesContact(bentPath,10,0,1),"Zero guide hides target");
            Check(ReferenceEquals(MatchEquipmentRuntime.Shooter,profile),"Fixture must use baseline equipment");
            foreach(var type in new[]{typeof(Assets.Scripts.Sight.Vital.Pavilion.ShotCtrl),typeof(Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.ShotCtrl)})
            {
                var child=new GameObject(type.FullName);child.transform.SetParent(root.transform);
                var shot=child.AddComponent(type);var line=child.AddComponent<LineRenderer>();
                var path=new List<Vector3>{Vector3.zero,new Vector3(3,0,0),new Vector3(3,0,4)};
                var method=type.GetMethod("RenderPredictedPath",BindingFlags.Instance|BindingFlags.NonPublic);
                void Draw(float cap)=>method.Invoke(shot,new object[]{new[]{line},new[]{material},path,cap});
                profile.Guide=100;Draw(4.6f);Check(Vector3.Distance(line.GetPosition(line.positionCount-1),new Vector3(3,0,1.6f))<.001f,"100% original cue path");
                profile.Guide=50;Draw(4.6f);Check(Vector3.Distance(line.GetPosition(line.positionCount-1),new Vector3(2.3f,0,0))<.001f,"50% cue path");
                Draw(float.PositiveInfinity);Check(Vector3.Distance(line.GetPosition(line.positionCount-1),new Vector3(3,0,.5f))<.001f,"50% target path across corner");
                profile.Guide=0;Draw(float.PositiveInfinity);Check(line.positionCount==0,"0% must hide guide");
                profile.Guide=100;Draw(float.PositiveInfinity);Check(line.GetPosition(line.positionCount-1)==new Vector3(3,0,4),"100% target path");
                Draw(3+Assets.Scripts.Often.CueGuideLength.AfterContact);Check(Vector3.Distance(line.GetPosition(line.positionCount-1),new Vector3(3,0,2))<.001f,"First contact at three units leaves two units of cue guide");
                Draw(Assets.Scripts.Often.CueGuideLength.Target);Check(Vector3.Distance(line.GetPosition(line.positionCount-1),Vector3.right)<.001f,"Target guide capped at one unit");
                profile.Guide=50;Draw(Assets.Scripts.Often.CueGuideLength.Target);Check(Vector3.Distance(line.GetPosition(line.positionCount-1),Vector3.right*.5f)<.001f,"50 percent target guide capped at half a unit");
                NetworkManager.hallIdx=hall.HallIdx;
                Draw(Assets.Scripts.Often.CueGuideLength.Target);
                float expected=type==typeof(Assets.Scripts.Sight.Vital.Pavilion.ShotCtrl)?.1f:.5f;
                Check(Mathf.Abs(line.GetPosition(line.positionCount-1).x-expected)<.001f,"Only multiplayer uses the active arena");
                NetworkManager.hallIdx=0;
                Check(path.Count==3&&path[2]==new Vector3(3,0,4),"Prediction geometry was modified");
            }
            File.WriteAllText("Logs/cue-guide-length-result.txt","PASS "+checks+" checks");
        }
        catch(Exception e){File.WriteAllText("Logs/cue-guide-length-result.txt",e.ToString());Debug.LogException(e);}
        finally{NetworkManager.hallIdx=originalHall;BackendChart.skillMatchData=originalHalls;profile.Guide=saved;profile.Ability=ability;UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(material);}
    }
}
