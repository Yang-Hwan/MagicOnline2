using System;
using System.IO;
using System.Reflection;
using Assets.Scripts.Exert.Network;
using Photon.Pun;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class LobbyCallbackValidation
{
    static LobbyCallbackValidation(){EditorApplication.update+=()=>{
        if(!File.Exists("Logs/lobby-callback.request")||Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||PhotonNetwork.IsConnected)return;
        File.Delete("Logs/lobby-callback.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Early Lobby Callback")]
    public static void Run()
    {
        if(Application.isPlaying||PhotonNetwork.IsConnected)return;
        var scene=EditorSceneManager.NewPreviewScene();
        var profile=typeof(NetworkManager).GetProperty("mainPlayer",BindingFlags.Static|BindingFlags.Public);
        var previous=profile.GetValue(null);
        var local=PhotonNetwork.LocalPlayer;string nickname=local?.NickName;
        try{
            var go=new GameObject("Early lobby callback fixture");go.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            var network=go.AddComponent<PunNetwork>();
            profile.SetValue(null,null);
            network.OnJoinedLobby();network.OnJoinedLobby();
            if(NetworkManager.mainPlayer!=null)throw new Exception("Lobby callback must not create a partially initialized profile");
            if(PhotonNetwork.IsConnected)throw new Exception("Regression check must not start a network connection");
            File.WriteAllText("Logs/lobby-callback-result.txt","PASS: missing profile, repeated lobby callbacks, no premature profile creation and no network connection.");
        }catch(Exception ex){File.WriteAllText("Logs/lobby-callback-result.txt",ex.ToString());Debug.LogException(ex);}
        finally{profile.SetValue(null,previous);if(local!=null)local.NickName=nickname;EditorSceneManager.ClosePreviewScene(scene);}
    }
}
