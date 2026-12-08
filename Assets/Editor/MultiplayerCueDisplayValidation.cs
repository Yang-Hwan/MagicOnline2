using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Assets.Scripts.Often;
using Assets.Scripts.Exert.Match;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Prack.BackSys.GameData;
using Photon.Pun;
using Photon.Realtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
public static class MultiplayerCueDisplayValidation
{
    const string Folder="Logs/MultiplayerCueDisplay/";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static MultiplayerCueDisplayValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();};}
    static void Set(object o,string name,object value){o.GetType().GetField(name,Flags).SetValue(o,value);}
    [MenuItem("Tools/Magic Online/Validate Multiplayer Cue Display")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        void Check(bool value,string label){if(!value)throw new Exception(label);checks++;}
        var networkField=typeof(NetworkManager).GetField("_network",Flags);
        var priorNetwork=networkField.GetValue(null);var priorClient=PhotonNetwork.NetworkingClient;
        var priorPlayers=PoolPlayer.players;int priorTurn=PoolPlayer.turnId;
        bool priorTest=EditorPrefs.GetBool("MagicOnline2.PracticeMatchTest",false);
        var scene=EditorSceneManager.NewPreviewScene();Mesh mesh=null;
        try{
            Check(!PhotonNetwork.OfflineMode,"Offline mode must be off; no live connection will be changed");
            Check(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="TableSet07","Validate legacy multiplayer route in idle editor");
            // A disconnected in-memory Photon client; no Connect, RPC send, or HTTP calls.
            var client=new LoadBalancingClient();client.State=ClientState.Joined;PhotonNetwork.NetworkingClient=client;
            EditorPrefs.SetBool("MagicOnline2.PracticeMatchTest",false);
            GameObject Node(string name){var n=new GameObject(name);n.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(n,scene);return n;}
            var pun=Node("Simulated peer").AddComponent<PunNetwork>();networkField.SetValue(null,pun);
            var offerType=typeof(PunNetwork).GetNestedType("HistoryStartOffer",BindingFlags.NonPublic);
            var offer=Activator.CreateInstance(offerType);Set(offer,"match",new MatchHistoryData{MatchId="cue-display-validation"});Set(offer,"actor0",11);Set(offer,"actor1",22);
            Set(pun,"historyOffer",offer);Set(pun,"historyStarted",true);
            var snapshotProperty=typeof(PunNetwork).GetProperty("MatchEquipment");
            PoolPlayer.players=new[]{(PoolPlayer)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(PoolPlayer)),(PoolPlayer)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(PoolPlayer))};
            for(int i=0;i<2;i++)typeof(PoolPlayer).GetProperty("playerId").SetValue(PoolPlayer.players[i],i);
            var slider=Node("CueSlider");var cue3D=new GameObject("Cue3D");cue3D.transform.SetParent(slider.transform,false);
            var standard=new GameObject("Standard3DCue",typeof(MeshFilter),typeof(MeshRenderer));standard.transform.SetParent(cue3D.transform,false);
            mesh=new Mesh();mesh.vertices=new[]{new Vector3(-.01f,-.01f,0),new Vector3(.01f,.01f,1)};mesh.RecalculateBounds();standard.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=standard.GetComponent<MeshRenderer>();
            var keys=Directory.GetFiles("Assets/Resources/Gameplay/DailyCues20261126","*.png").Concat(Directory.GetFiles("Assets/Resources/Gameplay/ShopCues","*.png"))
                .Concat(Directory.GetFiles("Assets/Resources/Gameplay/ClassicCues20261206","*.png"))
                .Select(k=>k.Replace("\\","/").Replace("Assets/Resources/","").Replace(".png",""))
                .Concat(new[]{"Gameplay/PremiumCues/ThunderGod","Gameplay/PremiumCues/Nebula","Gameplay/PremiumCues/CrimsonFlame"}).ToArray();
            foreach(var controllerType in new[]{typeof(Assets.Scripts.Sight.Vital.Pavilion.ShotCtrl),typeof(Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.ShotCtrl)}){
                var controller=Node(controllerType.FullName).AddComponent(controllerType);
                Set(controller,"cueSlider",slider.transform);Set(controller,"standardCue",renderer);
                void Refresh(string expected){
                    controllerType.GetMethod("RefreshCueAppearance",Flags).Invoke(controller,null);
                    var visual=(PremiumCueWorld)controllerType.GetField("premiumCue",Flags).GetValue(controller);
                    if(expected=="")Check(!visual&&renderer.enabled,"Basic cue restored after illustrated cue");
                    else Check(visual&&visual.ReplayArtwork.name==(DailyCueArt.NeedsFraming(expected)?expected:expected.Substring(expected.LastIndexOf('/')+1))&&!renderer.enabled,"Correct shooter's complete cue: "+expected);
                }
                for(int local=0;local<2;local++){
                    Set(pun,"historyPlayer",new UserMatchHistoryData{SeatNo=local});
                    foreach(var key in keys){
                        var initial=new MatchEquipmentSnapshot{MatchId="cue-display-validation",Players=new[]{new MatchEquipmentProfile{CueId=1,CueVisual=key},new MatchEquipmentProfile{CueId=2,CueVisual="Gameplay/ShopCues/Huntsman"}}};
                        snapshotProperty.SetValue(pun,JsonUtility.FromJson<MatchEquipmentSnapshot>(JsonUtility.ToJson(initial)));
                        PoolPlayer.turnId=0;Check(MatchEquipmentRuntime.Shooter.CueId==initial.Players[local].CueId,"Own turn uses local server seat");Refresh(initial.Players[local].CueVisual);
                        PoolPlayer.turnId=1;Check(MatchEquipmentRuntime.Shooter.CueId==initial.Players[1-local].CueId,"Opponent turn uses remote server seat");Refresh(initial.Players[1-local].CueVisual);
                        int remote=1-local;
                        initial.CueSelections=new[]{new MatchCueSelection{Seat=remote,FirstShot=4,Profile=new MatchEquipmentProfile{CueId=3,CueVisual="Gameplay/ShopCues/Seraphim"}}};
                        Check(MatchEquipmentRuntime.Shooter.CueVisual==initial.Players[remote].CueVisual,"Peer keeps previous cue until authoritative snapshot arrives");
                        var received=JsonUtility.FromJson<MatchEquipmentSnapshot>(JsonUtility.ToJson(initial));snapshotProperty.SetValue(pun,received);
                        Check(received.ForShot(remote,3).CueId==initial.Players[remote].CueId&&received.ForShot(remote,4).CueId==3,"Old/new shot boundary preserved");
                        Refresh("Gameplay/ShopCues/Seraphim");Refresh("Gameplay/ShopCues/Seraphim");
                        Check(standard.GetComponentsInChildren<PremiumCueWorld>(true).Length==1,"No duplicate cue after repeated refresh");
                        initial.CueSelections=new[]{new MatchCueSelection{Seat=remote,FirstShot=4,Profile=new MatchEquipmentProfile()}};
                        snapshotProperty.SetValue(pun,JsonUtility.FromJson<MatchEquipmentSnapshot>(JsonUtility.ToJson(initial)));Refresh("");
                    }
                }
                UnityEngine.Object.DestroyImmediate(controller.gameObject);
            }
            Set(pun,"historyPlayer",new UserMatchHistoryData{SeatNo=0});
            Set(pun,"cueGateMatch","cue-display-validation");Set(pun,"cueRequest","request-a");Set(pun,"cueGateUntil",Time.realtimeSinceStartupAsDouble+45);
            Check(pun.CueSelectionBusy,"Preparation blocks next shot");Set(pun,"cueCommitted",true);Set(pun,"cueGateUntil",Time.realtimeSinceStartupAsDouble-1);
            Check(pun.CueSelectionBusy,"Committed update remains blocked while awaiting peer acknowledgement");
            var reply=new TaskCompletionSource<int>();Set(pun,"cueApplied",reply);
            Player Peer(int actor)=>(Player)Activator.CreateInstance(typeof(Player),Flags,null,new object[]{"validation",actor,false},null);
            var ack=typeof(PunNetwork).GetMethod("CueAppliedRPC",Flags);
            ack.Invoke(pun,new object[]{"cue-display-validation","request-a",4,new PhotonMessageInfo(Peer(99),0,null)});Check(!reply.Task.IsCompleted,"Wrong sender acknowledgement ignored");
            ack.Invoke(pun,new object[]{"cue-display-validation","old-request",4,new PhotonMessageInfo(Peer(22),0,null)});Check(!reply.Task.IsCompleted,"Stale request acknowledgement ignored");
            ack.Invoke(pun,new object[]{"cue-display-validation","request-a",4,new PhotonMessageInfo(Peer(22),0,null)});Check(reply.Task.IsCompleted&&reply.Task.Result==4,"Matching peer acknowledgement accepted");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. 46 cues x both local seats x both production controllers; remote JSON snapshot replacement, old/next shot boundary, repeated refresh, basic restoration, input gate and acknowledgement sender/request checks. In-process simulation; no live two-device Photon transport exercised.");
        }catch(Exception e){File.WriteAllText(Folder+"result.txt","FAIL: "+e);Debug.LogException(e);}
        finally{
            EditorSceneManager.ClosePreviewScene(scene);if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
            networkField.SetValue(null,priorNetwork);PhotonNetwork.NetworkingClient=priorClient;PoolPlayer.players=priorPlayers;PoolPlayer.turnId=priorTurn;EditorPrefs.SetBool("MagicOnline2.PracticeMatchTest",priorTest);
        }
    }
}
