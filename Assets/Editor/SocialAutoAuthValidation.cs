using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Assets.Scripts.Exert.BackSys;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class SocialAutoAuthValidation
{
    static SocialAutoAuthValidation(){EditorApplication.update+=()=>{
        if(!File.Exists("Logs/social-auto-auth.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete("Logs/social-auto-auth.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Automatic Social Authentication")]
    public static void Run()
    {
        var scene=EditorSceneManager.NewPreviewScene();bool offline=GameApiClient.OfflineForDevelopmentTest;
        string fixture="Logs/social-auto-manifest.xml";int checks=0;
        void Check(bool value,string name){if(!value)throw new Exception(name);checks++;}
        try{
            Directory.CreateDirectory("Logs");
            File.WriteAllText(fixture,"<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application><activity android:name=\"com.unity3d.player.UnityPlayerGameActivity\"><intent-filter><action android:name=\"android.intent.action.MAIN\"/><category android:name=\"android.intent.category.LAUNCHER\"/></intent-filter></activity></application></manifest>");
            SocialAuthAndroidManifest.Apply(fixture);SocialAuthAndroidManifest.Apply(fixture);
            var manifest=XDocument.Load(fixture);XNamespace android="http://schemas.android.com/apk/res/android";
            Check(manifest.Descendants("data").Count(d=>(string)d.Attribute(android+"scheme")==SocialAuthProtocol.Scheme)==1,"Android callback intent is idempotent");
            Check(manifest.Descendants("activity").Single().Attribute(android+"name").Value=="com.unity3d.player.UnityPlayerGameActivity","Unity GameActivity is preserved");
            Check(manifest.Descendants("action").Any(a=>(string)a.Attribute(android+"name")=="android.intent.action.MAIN"),"Launcher intent is preserved");
            Check((string)manifest.Descendants("activity").Single().Attribute(android+"launchMode")=="singleTask","App return reuses the running Unity activity");
            string state=SocialAuthProtocol.Secret(),code=SocialAuthProtocol.Secret();
            Check(SocialAuthProtocol.TryReadReturn(SocialAuthProtocol.AppReturn+"?state="+state+"&code="+code,SocialAuthProtocol.AppReturn,state,out var received,out _)&&received==code,"Unity URI parser accepts the app return scheme");
            var root=new GameObject("Social verification preview",typeof(RectTransform),typeof(Canvas));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            var rect=(RectTransform)root.transform;rect.sizeDelta=new Vector2(1672,941);
            var font=Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            var open=typeof(GameApiClient).Assembly.GetType("Assets.Scripts.Often.SocialPanel").GetMethod("Open",BindingFlags.Static|BindingFlags.NonPublic);
            GameApiClient.OfflineForDevelopmentTest=true;
            foreach(bool login in new[]{false,true}){
                open.Invoke(null,new object[]{rect,font,"google","구글",login,new Action(()=>throw new Exception("Failed authentication must not complete"))});
                var panel=rect.Find("SocialVerification");
                Check(panel!=null,"Automatic verification popup exists");
                Check(panel.GetComponentsInChildren<TMP_InputField>(true).Length==0,"No authentication code input remains");
                Check(!panel.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text.Contains("인증번호")),"No authentication code instructions remain");
                Check(panel.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text=="다시 인증하기"),"Network failure offers retry");
                Check(panel.GetComponentsInChildren<Button>().Any(b=>b.interactable),"Network failure does not trap player");
                UnityEngine.Object.DestroyImmediate(panel.gameObject);
            }
            File.WriteAllText("Logs/social-auto-auth-result.txt",$"PASS: {checks} automatic social popup and Android manifest checks.");
        }catch(Exception ex){File.WriteAllText("Logs/social-auto-auth-result.txt",ex.ToString());Debug.LogException(ex);}
        finally{GameApiClient.OfflineForDevelopmentTest=offline;EditorSceneManager.ClosePreviewScene(scene);if(File.Exists(fixture))File.Delete(fixture);}
    }
}
