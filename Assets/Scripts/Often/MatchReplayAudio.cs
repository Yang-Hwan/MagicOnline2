using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Assets.Scripts.Often
{
    [Serializable] public sealed class ReplaySound
    {
        public string clip;public float gain=1,pitch=1;public bool ui;
    }
    // References packaged clips, never embeds audio bytes or runs gameplay callbacks.
    public sealed class MatchReplayAudio : IDisposable
    {
        public readonly struct Entry {public readonly float time;public readonly ReplaySound sound;public Entry(float time,ReplaySound sound){this.time=time;this.sound=sound;}}
        readonly List<Entry> events;
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        readonly GameObject root;
        readonly AudioSource[] voices=new AudioSource[16];
        readonly ReplaySound[] playing=new ReplaySound[16];
        int cursor,next;float last=-1;bool wasPlaying;
        public MatchReplayAudio(Transform owner,MatchReplayPresentation data)
        {
            events=Build(data);root=new GameObject("Replay audio");root.transform.SetParent(owner,false);
            foreach(var clip in Resources.LoadAll<AudioClip>("Audio"))clips[clip.name]=clip;
            // New recordings reference phrase codes outside the original effects folder.
            if(events.Any(e=>!clips.ContainsKey(e.sound.clip)))SentimentVoices.LoadInto(clips);
            for(int i=0;i<voices.Length;i++){voices[i]=root.AddComponent<AudioSource>();voices[i].playOnAwake=false;voices[i].spatialBlend=0;}
        }
        public static List<Entry> Build(MatchReplayPresentation data)
        {
            var result=new List<Entry>();
            bool complete=data.events.Any(e=>e.kind=="audio-version"&&e.value=="2");
            foreach(var e in data.events.Where(e=>e.kind=="audio")) {
                var sound=JsonUtility.FromJson<ReplaySound>(e.value);
                if(sound!=null&&!string.IsNullOrEmpty(sound.clip))result.Add(new Entry(e.time,sound));
            }
            if(complete)return result.OrderBy(e=>e.time).ToList();
            // Version 1 only recorded audible playback and can contain silent gaps.
            // Fill evidenced cues without duplicating an existing recording.
            void Add(float time,string clip,float gain=1) {
                bool Same(string existing)=>existing==clip || (clip=="Score"&&existing=="Combo");
                if(!result.Any(e=>Same(e.sound.clip)&&Mathf.Abs(e.time-time)<.6f))result.Add(new Entry(time,new ReplaySound{clip=clip,gain=gain}));
            }
            var actors=new Dictionary<int,string>();var active=new Dictionary<int,bool>();int previousTotal=-1;
            foreach(var e in data.events.OrderBy(e=>e.time)) {
                // Old files contain no sound events. Restore only cues supported by recorded evidence.
                if(e.kind=="shot")Add(e.time,"Strike",.7f);
                else if(e.kind=="inning-score") {
                    var score=JsonUtility.FromJson<ReplayInningEvent>(e.value)?.scores;if(score==null)continue;
                    int total=score.baseline0+score.baseline1+(score.row0?.Sum()??0)+(score.row1?.Sum()??0);
                    if(previousTotal>=0&&total>previousTotal)Add(e.time,"Score");
                    else if(previousTotal>=0&&total<previousTotal)Add(e.time,"Foul");
                    previousTotal=total;
                }
                else if(e.kind=="visual-node") {
                    var n=JsonUtility.FromJson<ReplayVisualNode>(e.value);
                    if(SentimentAudioPlayer.Supports(n.name))actors[n.id]=n.name;
                }
                else if(e.kind=="visual-state") {
                    var s=JsonUtility.FromJson<ReplayVisualState>(e.value);
                    if(!actors.TryGetValue(s.id,out var code))continue;
                    bool before=active.TryGetValue(s.id,out var on)&&on;active[s.id]=s.active;
                    if(s.active&&!before){Add(e.time,code,.55f);if(code=="s5_4")Add(e.time+2,code,.55f);}
                }
            }
            return result.OrderBy(e=>e.time).ToList();
        }
        public void Seek(float time)
        {
            Stop();last=time;SeekCursor(time);
        }
        public void Tick(float time,bool play,float speed)
        {
            if(last<0||time<last-.001f||time-last>Mathf.Max(.5f,Time.unscaledDeltaTime*speed*3))Seek(time);
            if(!play){if(wasPlaying)Stop();SeekCursor(time);wasPlaying=false;last=time;return;}
            while(cursor<events.Count&&events[cursor].time<=time) {
                var e=events[cursor++];if(e.time>=last-.001f&&!GameAudio.Muted&&Application.isFocused)Play(e.sound,speed);
            }
            for(int i=0;i<voices.Length;i++)if(playing[i]!=null){voices[i].volume=GameAudio.Muted?0:Mathf.Clamp01(playing[i].gain)*(playing[i].ui?GameAudio.UiVolume:GameAudio.GameVolume);voices[i].pitch=Mathf.Clamp(playing[i].pitch*speed,.1f,3);}
            last=time;wasPlaying=true;
        }
        void SeekCursor(float time){int lo=0,hi=events.Count;while(lo<hi){int mid=(lo+hi)/2;if(events[mid].time<=time)lo=mid+1;else hi=mid;}cursor=lo;}
        void Play(ReplaySound sound,float speed)
        {
            if(!clips.TryGetValue(sound.clip,out var clip))return;
            if (MatchResultSound.IsMusic(sound.clip))
                GameAudio.LowerMusicForResult((MatchResultSound.Duration - .1f) / Mathf.Max(.1f, speed));
            int index=next;for(int i=0;i<voices.Length;i++){int candidate=(next+i)%voices.Length;if(!voices[candidate].isPlaying){index=candidate;break;}}
            var voice=voices[index];voice.Stop();voice.clip=clip;playing[index]=sound;voice.volume=Mathf.Clamp01(sound.gain)*(sound.ui?GameAudio.UiVolume:GameAudio.GameVolume);voice.pitch=Mathf.Clamp(sound.pitch*speed,.1f,3);voice.Play();next=(index+1)%voices.Length;
        }
        void Stop(){for(int i=0;i<voices.Length;i++){voices[i].Stop();playing[i]=null;}}
        public void Dispose(){Stop();MatchReplayDisplay.Release(root);}
    }
}
