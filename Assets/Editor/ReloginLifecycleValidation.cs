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
            var oldNetwork=Make<PunNetwork>("Retired connection");networkField.SetValue(null,oldNetwork);
            first=Make<NetworkDuty>("First login listener");first.gameObject.SetActive(true);Invoke(first,"OnEnable");
            Check(ReferenceEquals(activeField.GetValue(null),first),"First login must own its listener");
            Invoke(first,"OnDisable");oldNetwork.Disable();
            var newNetwork=Make<PunNetwork>("Second connection");networkField.SetValue(null,newNetwork);
            second=Make<NetworkDuty>("Second login listener");second.gameObject.SetActive(true);Invoke(second,"OnEnable");
            Check(ReferenceEquals(activeField.GetValue(null),second),"Second login must replace the retired listener");
            Check(ReferenceEquals(typeof(NetworkDuty).GetMethod("ForLogin",Static).Invoke(null,null),second),"Login must resolve the current enabled listener");
            try{first.NetworkSetup();throw new Exception("Retired listener accepted a login");}
            catch(InvalidOperationException e){Check(e.Message=="LoginListenerUnavailable","Unexpected retired-listener error");}
            Check(ReferenceEquals(activeField.GetValue(null),second),"Retired login must not replace the active listener");
            int events=0;newNetwork.OnNetwork+=_=>events++;
            newNetwork.OnConnected();Check(events==0,"Transport connection must not finish login");
            newNetwork.OnJoinedLobby();Check(events==1,"Lobby readiness must notify login");
            Check(newNetwork.state==NetworkState.Connected,"Lobby readiness must set connected state");
            // Account teardown clears delegates. Rebinding must restore exactly one listener.
            newNetwork.Disable();Invoke(second,"BindNetwork");Invoke(second,"BindNetwork");
            var callbacks=(Delegate)typeof(NetworkEngine).GetField("OnNetwork",Instance).GetValue(newNetwork);
            Check(callbacks!=null&&callbacks.GetInvocationList().Length==1,"Rebinding must install exactly one login callback");
            Check(ReferenceEquals(callbacks.Target,second),"Connection must notify the second listener");
            var pending=new TaskCompletionSource<bool>();typeof(NetworkDuty).GetField("pendingLogin",Instance).SetValue(second,pending);
            typeof(NetworkEngine).GetMethod("CallNetworkState",Instance).Invoke(oldNetwork,new object[]{NetworkState.LostConnection});
            Check(!pending.Task.IsCompleted,"Retired connection must not fail a new login");
            typeof(NetworkEngine).GetMethod("CallNetworkState",Instance).Invoke(newNetwork,new object[]{NetworkState.LostConnection});
            Check(pending.Task.IsFaulted,"Current connection failures must reach the current login");
            Check(!PhotonNetwork.IsConnected,"Regression check must not start a real connection");
            File.WriteAllText("Logs/relogin-lifecycle-result.txt","PASS: 13 logout/relogin ownership, retired listener, subscription replacement, readiness and failure-routing checks. No external login or connection.");
        }catch(Exception ex){File.WriteAllText("Logs/relogin-lifecycle-result.txt",ex.ToString());Debug.LogException(ex);}
        finally{
            if(first)Invoke(first,"OnDisable");if(second)Invoke(second,"OnDisable");
            networkField.SetValue(null,previousNetwork);activeField.SetValue(null,previousActive);
            if(local!=null)local.NickName=nickname;EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
