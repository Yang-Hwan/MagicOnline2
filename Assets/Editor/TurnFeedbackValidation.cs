using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class TurnFeedbackValidation
{
    static TurnFeedbackValidation(){EditorApplication.update+=()=>{
        if(!File.Exists("Logs/turn-feedback.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete("Logs/turn-feedback.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Turn Feedback")]
    public static void Run()
    {
        int checks=0;string path="Logs/turn-feedback-manifest.xml";
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try{
            foreach(int first in new[]{0,1}){
                var gate=new TurnChangeGate();gate.Reset(first);
                Check(!gate.Observe(first,true),"Opening HUD does not duplicate match-start sounds");
                Check(!gate.Observe(first,true),"Repeated HUD/score refresh does not alert");
                Check(gate.Observe(1-first,true),"New opponent turn alerts");
                Check(!gate.Observe(1-first,true),"Repeated network result is silent");
                Check(gate.Observe(first,true),"Return to own turn alerts");
                Check(!gate.Observe(1-first,false),"Replay seek/end-of-game update is silent");
                Check(!gate.Observe(1-first,true),"Resuming a suppressed update does not repeat it");
                gate.Reset(first);
                Check(!gate.Observe(first,true),"Undo/reconnect baseline is silent");
                Check(gate.Observe(1-first,true),"Real change after restore still alerts");
                Check(!gate.Observe(-1,true)&&!gate.Observe(first,true),"Uninitialized state cannot alert");
            }
            var own=Resources.Load<AudioClip>("Audio/TurnLocal");var other=Resources.Load<AudioClip>("Audio/TurnOther");
            Check(own&&other&&own!=other,"Both distinct turn cues exist");
            foreach(var clip in new[]{own,other}){
                Check(clip.length>=.25f&&clip.length<=.35f,"Turn cue is short");
                clip.LoadAudioData();var samples=new float[clip.samples*clip.channels];
                Check(clip.GetData(samples,0),"Turn audio decodes");
                Check(samples.Max(v=>Math.Abs(v))>.05f&&samples.Max(v=>Math.Abs(v))<.95f,"Turn audio is audible and not clipped");
            }
            var gameChannel=typeof(GameAudio).GetMethod("IsGame",BindingFlags.Static|BindingFlags.NonPublic);
            Check((bool)gameChannel.Invoke(null,new object[]{SoundCue.TurnLocal})&&(bool)gameChannel.Invoke(null,new object[]{SoundCue.TurnOther}),"Both cues follow game effect volume");
            Check(TurnFeedback.VibrationMilliseconds==250 && TurnFeedback.VibrationGapMilliseconds==120,
                "Turn and settings preview use two 250 ms pulses separated by 120 ms");
            var plugin=AssetImporter.GetAtPath("Assets/Plugins/Android/TurnHaptics.java") as PluginImporter;
            Check(plugin && plugin.GetCompatibleWithPlatform(BuildTarget.Android),"Turn haptics are included in Android builds");
            Directory.CreateDirectory("Logs");
            File.WriteAllText(path,"<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application><activity android:name=\"com.unity3d.player.UnityPlayerGameActivity\"/></application></manifest>");
            TurnFeedbackAndroidManifest.Apply(path);TurnFeedbackAndroidManifest.Apply(path);
            var document=XDocument.Load(path);XNamespace android="http://schemas.android.com/apk/res/android";
            Check(document.Root.Elements("uses-permission").Count(p=>(string)p.Attribute(android+"name")=="android.permission.VIBRATE")==1,"Vibration permission is present exactly once");
            Check(document.Descendants("activity").Single().Attribute(android+"name").Value=="com.unity3d.player.UnityPlayerGameActivity","Vibration permission preserves Unity activity");
            File.WriteAllText("Logs/turn-feedback-result.txt",$"PASS: {checks} turn transition, cue, volume channel and Android manifest checks.");
        }catch(Exception ex){File.WriteAllText("Logs/turn-feedback-result.txt",ex.ToString());Debug.LogException(ex);}
        finally{if(File.Exists(path))File.Delete(path);}
    }
}
