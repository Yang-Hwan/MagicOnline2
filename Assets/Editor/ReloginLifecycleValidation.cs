using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Sight.Surface.Come;
using Photon.Pun;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ReloginLifecycleValidation
{
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    const BindingFlags Static=BindingFlags.Static|BindingFlags.NonPublic;
    static ReloginLifecycleValidation(){EditorApplication.update+=()=>{
        if(!File.Exists("Logs/relogin-lifecycle.request")||Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||PhotonNetwork.IsConnected)return;
        File.Delete("Logs/relogin-lifecycle.request");Run();
    };}
    static void Invoke(object target,string name)=>target.GetType().GetMethod(name,Instance).Invoke(target,null);
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    [MenuItem("Tools/Magic Online/Validate Relogin Lifecycle")]
    public static void Run()
    {
        if(Application.isPlaying||PhotonNetwork.IsConnected)return;
        var scene=EditorSceneManager.NewPreviewScene();
        var networkField=typeof(NetworkManager).GetField("_network",Static);
        var activeField=typeof(NetworkDuty).GetField("active",Static);
        var previousNetwork=networkField.GetValue(null);var previousActive=activeField.GetValue(null);
        var local=PhotonNetwork.LocalPlayer;var nickname=local?.NickName;
        NetworkDuty first=null,second=null;
        T Make<T>(string name) where T:Component{
            var go=new GameObject(name);go.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            return go.AddComponent<T>();
        }
        try{
            networkField.SetValue(null,null);
            first=Make<NetworkDuty>("First login listener");first.gameObject.SetActive(true);Invoke(first,"OnEnable");
            Check(ReferenceEquals(activeField.GetValue(null),first),"First login must own its listener");
            Check(!NetworkManager.TryGetExistingNetwork(out _),"Login must not create a Photon client");
            Invoke(first,"OnDisable");
            var oldNetwork=Make<PunNetwork>("Retired connection");
            var newNetwork=Make<PunNetwork>("Second connection");networkField.SetValue(null,newNetwork);
            second=Make<NetworkDuty>("Second login listener");second.gameObject.SetActive(true);Invoke(second,"OnEnable");
            Check(ReferenceEquals(activeField.GetValue(null),second),"Second login must replace the retired listener");
            Check(ReferenceEquals(typeof(NetworkDuty).GetMethod("ForLogin",Static).Invoke(null,null),second),"Login must resolve the current enabled listener");
            try{first.NetworkSetup();throw new Exception("Retired listener accepted a login");}
            catch(InvalidOperationException e){Check(e.Message=="LoginListenerUnavailable","Unexpected retired-listener error");}
            Check(ReferenceEquals(activeField.GetValue(null),second),"Retired login must not replace the active listener");
            var callbacks=typeof(NetworkEngine).GetField("OnNetwork",Instance);
            Check(callbacks.GetValue(newNetwork)==null,"Login must not subscribe to Photon callbacks");
            var pending=new TaskCompletionSource<bool>();typeof(NetworkDuty).GetField("pendingLogin",Instance).SetValue(second,pending);
            foreach(var net in new[]{oldNetwork,newNetwork})
            {
                typeof(NetworkEngine).GetMethod("CallNetworkState",Instance).Invoke(net,new object[]{NetworkState.LostConnection});
                Check(!pending.Task.IsCompleted,"A Photon disconnect must not fail profile setup");
                net.OnConnected();
                net.OnJoinedLobby();
                Check(!pending.Task.IsCompleted,"A late lobby event must not finish login");
                Check(!net.ConnectionRequested && net.state==NetworkState.Disconnected,"Late lobby must stay closed outside multiplayer");
            }
            Check(!NetworkManager.LobbyReady,"Disconnected client cannot enter a room");
            Invoke(second,"OnDisable");
            Check(pending.Task.IsCanceled,"Leaving the login screen cancels its own outstanding work");
            Check(!PhotonNetwork.IsConnected,"Regression check must not start a real connection");
            File.WriteAllText("Logs/relogin-lifecycle-result.txt","PASS: account ownership, Photon-free login, late callbacks, room gating and login cancellation.");
        }catch(Exception ex){File.WriteAllText("Logs/relogin-lifecycle-result.txt",ex.ToString());Debug.LogException(ex);}
        finally{
            if(first)Invoke(first,"OnDisable");if(second)Invoke(second,"OnDisable");
            networkField.SetValue(null,previousNetwork);activeField.SetValue(null,previousActive);
            if(local!=null)local.NickName=nickname;EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
