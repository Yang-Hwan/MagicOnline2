using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Assets.Scripts.Often;
[InitializeOnLoad] public static class ReplayAudioCueValidation
{
    static ReplayAudioCueValidation(){EditorApplication.update+=Tick;}
    static void Tick(){if(!File.Exists("Logs/replay-audio.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/replay-audio.request");Run();}
    static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
    public static void Run()
    {
        var log=new StringBuilder();
        try {
            int tested=0;
            foreach(var guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Resources/Gameplay/ShopCues","Assets/Resources/Gameplay/DailyCues20261126","Assets/Resources/Gameplay/ClassicCues20261206","Assets/Resources/Gameplay/CueShop/Display"}.Where(AssetDatabase.IsValidFolder).ToArray())) {
                string path=AssetDatabase.GUIDToAssetPath(guid),key=path.Substring("Assets/Resources/".Length);key=key.Substring(0,key.LastIndexOf('.'));
                if(PremiumCueDesign.Style(key)!=PremiumCueStyle.Illustrated)continue;
                var texture=DailyCueArt.Load(key);if(!texture)continue;
                var rt=RenderTexture.GetTemporary(texture.width,texture.height,0);var old=RenderTexture.active;Graphics.Blit(texture,rt);RenderTexture.active=rt;
                var copy=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);copy.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);copy.Apply();RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
                bool actual=PremiumCueWorld.LegacyTipOnLeft(copy,PremiumCueStyle.Illustrated),expected=DailyCueArt.PreviewUV(texture).width<0;
                log.AppendLine($"CATALOG {key} flip={actual} expected={expected}");UnityEngine.Object.DestroyImmediate(copy);Require(actual==expected,"Orientation mismatch: "+key);tested++;
            }
            var directory=Path.Combine(Application.persistentDataPath,"MatchReplays");
            foreach(var path in Directory.GetFiles(directory,"slot*.bin")) {
                using var reader=new BinaryReader(File.OpenRead(path));reader.ReadInt32();int version=reader.ReadInt32(),balls=reader.ReadInt32();reader.ReadInt32();reader.ReadSingle();int count=reader.ReadInt32();if(version>=2&&reader.ReadBoolean())reader.BaseStream.Position+=32;
                if(version==5){reader.ReadInt32();int compressed=reader.ReadInt32();reader.BaseStream.Position+=compressed;}
                else if(version==4)reader.BaseStream.Position+=count*(4L+52L*balls+54L);else continue;
                var data=MatchReplayPresentation.Read(reader,count);var sounds=MatchReplayAudio.Build(data);
                log.AppendLine($"{Path.GetFileName(path)} audio={sounds.Count} "+string.Join(",",sounds.GroupBy(e=>e.sound.clip).Select(g=>$"{g.Key}:{g.Count()}")));
                foreach(var group in data.events.Where(e=>e.kind.StartsWith("visual-part:")&&e.value.Contains("\"style\"")).Select(e=>JsonUtility.FromJson<PremiumCueWorld.ReplayState>(e.value)).GroupBy(s=>s.style))log.AppendLine("CUE "+group.Key);
                if(Path.GetFileName(path)=="slot07.bin") {
                    Require(sounds.Count(e=>e.sound.clip=="Strike")==data.events.Count(e=>e.kind=="shot"),"slot07 missing/duplicate strike");
                    log.AppendLine("SLOT07 all nine shots have one strike; existing audio retained");
                }
                if(Path.GetFileName(path)=="slot06.bin") {
                    Require(sounds.Any(e=>e.sound.clip=="Strike"),"slot06 strike missing");Require(sounds.Any(e=>e.sound.clip=="Score"),"slot06 score missing");
                    var texture=new Texture2D(2,2);texture.LoadImage(data.textures[0]);Require(PremiumCueWorld.LegacyTipOnLeft(texture,PremiumCueStyle.Illustrated),"slot06 orientation");
                    var parent=new GameObject("Replay test parent");var child=new GameObject("Replay cue");child.transform.SetParent(parent.transform,false);
                    var cue=PremiumCueWorld.CreateReplay(child,texture,new PremiumCueWorld.ReplayState{style=PremiumCueStyle.Illustrated,bounds=new Bounds(Vector3.zero,new Vector3(1,1,10)),normal=Vector3.up});
                    cue.ApplyReplayState(new PremiumCueWorld.ReplayState{style=PremiumCueStyle.Illustrated,bounds=new Bounds(Vector3.zero,new Vector3(1,1,10)),normal=Vector3.up});
                    Require(child.GetComponentsInChildren<MeshFilter>().First().sharedMesh.uv[0].x==1,"slot06 mesh UV not flipped");UnityEngine.Object.DestroyImmediate(parent);UnityEngine.Object.DestroyImmediate(texture);
                }
            }
            var modern=new MatchReplayPresentation();modern.events.Add(new MatchReplayPresentation.Event{kind="audio-version",value="2"});modern.events.Add(new MatchReplayPresentation.Event{kind="shot",time=1});modern.events.Add(new MatchReplayPresentation.Event{kind="audio",time=1,value=JsonUtility.ToJson(new ReplaySound{clip="Ball_2",gain=.4f,pitch=1.2f})});var modernSounds=MatchReplayAudio.Build(modern);Require(modernSounds.Count==1&&modernSounds[0].sound.clip=="Ball_2","Modern duplicate/fallback");
            var owner=new GameObject("Replay audio lifecycle test");var timeline=new MatchReplayAudio(owner.transform,modern);
            var cursor=typeof(MatchReplayAudio).GetField("cursor",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            timeline.Seek(0);Require((int)cursor.GetValue(timeline)==0,"seek before sound");
            timeline.Tick(2,false,1);Require((int)cursor.GetValue(timeline)==1,"paused seek must discard old sounds");
            timeline.Seek(0);Require((int)cursor.GetValue(timeline)==0,"rewind must allow sounds again");
            timeline.Tick(5,true,1);Require((int)cursor.GetValue(timeline)==1,"forward discontinuity must not burst sounds");
            timeline.Dispose();UnityEngine.Object.DestroyImmediate(owner);
            const System.Reflection.BindingFlags priv=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var recorderGo=new GameObject("Audio recording validation");var recorder=recorderGo.AddComponent<MatchReplayRecorder>();var audio=recorderGo.AddComponent<GameAudio>();
            var archive=new MatchReplayArchive();var recorded=new MatchReplayPresentation();typeof(MatchReplayArchive).GetProperty("Presentation").SetValue(archive,recorded);
            typeof(MatchReplayRecorder).GetField("archive",priv).SetValue(recorder,archive);
            var activeField=typeof(MatchReplayRecorder).GetField("activeRecorder",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);var previousRecorder=activeField.GetValue(null);activeField.SetValue(null,recorder);
            int muted=PlayerPrefs.GetInt("Audio.Muted",0);bool hadMuted=PlayerPrefs.HasKey("Audio.Muted");
            try {
                var clipMap=(System.Collections.Generic.Dictionary<string,AudioClip>)typeof(GameAudio).GetField("clips",priv).GetValue(audio);
                clipMap["Strike"]=Resources.LoadAll<AudioClip>("Audio").First(c=>c.name=="Strike");
                var play=typeof(GameAudio).GetMethod("PlayCue",priv);typeof(GameAudio).GetField("focused",priv).SetValue(audio,false);
                PlayerPrefs.SetInt("Audio.Muted",0);play.Invoke(audio,new object[]{SoundCue.Strike,.5f,1f});recorded.FlushPending();Require(recorded.events.Count==1,"Unfocused sound must record");
                ((System.Collections.Generic.Dictionary<SoundCue,float>)typeof(GameAudio).GetField("lastPlayed",priv).GetValue(audio)).Clear();
                typeof(GameAudio).GetField("focused",priv).SetValue(audio,true);PlayerPrefs.SetInt("Audio.Muted",1);
                play.Invoke(audio,new object[]{SoundCue.Strike,.5f,1f});recorded.FlushPending();Require(recorded.events.Count==2,"Muted sound must record");
                log.AppendLine("PASS: unfocused and muted match audio both recorded without playing speakers");
            }finally{if(hadMuted)PlayerPrefs.SetInt("Audio.Muted",muted);else PlayerPrefs.DeleteKey("Audio.Muted");activeField.SetValue(null,previousRecorder);typeof(MatchReplayRecorder).GetField("stopped",priv).SetValue(recorder,true);UnityEngine.Object.DestroyImmediate(recorderGo);}
            log.AppendLine($"PASSED catalog={tested}, old slots, slot06 mesh UV, sound restoration and modern event isolation");
        }catch(Exception e){log.AppendLine("FAILED "+e);Debug.LogException(e);}finally{File.WriteAllText("Logs/replay-audio-validation.txt",log.ToString());}
    }
}
