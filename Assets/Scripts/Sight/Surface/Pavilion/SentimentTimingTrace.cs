using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Bounded, allocation-free frame sampling. No logging or disk I/O during a shot.
    public sealed class SentimentTimingTrace
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        struct Entry {
            public string code;
            public int frame, gcStart, gc, samples, slowFrames;
            public float until, precedingMs, firstMs, worstMs;
            public double totalMs, visualMs, audioMs;
            public bool prepared, displayed, focused;
        }
        readonly Entry[] entries = new Entry[64];
        int count;
        public Scope Begin(PracticeSentimentActor actor) {
            if (!actor) return default;
            return Begin(actor.name,actor.ResourcesPrepared);
        }
        public Scope Begin(string code,bool prepared) {
            int index=count++%entries.Length;
            entries[index]=new Entry { code=code, frame=Time.frameCount,
                until=Time.unscaledTime+3, precedingMs=Time.unscaledDeltaTime*1000,
                gcStart=GC.CollectionCount(0), prepared=prepared, focused=Application.isFocused };
            return new Scope(this,index);
        }
        public void Tick() {
            for(int i=0;i<Math.Min(count,entries.Length);i++) {
                ref var e=ref entries[i];
                if(Time.frameCount<=e.frame || Time.unscaledTime>e.until)continue;
                float ms=Time.unscaledDeltaTime*1000;
                if(e.samples++==0)e.firstMs=ms;
                e.worstMs=Mathf.Max(e.worstMs,ms);
                if(ms>=33.34f)e.slowFrames++;
                e.gc=GC.CollectionCount(0)-e.gcStart;
            }
        }
        public void Save(string mode) {
            if(count==0)return;
            var csv=new StringBuilder("code,frame,prepared,displayed,focused,preceding_frame_ms,present_cpu_ms,visual_cpu_ms,audio_cpu_ms,first_observed_frame_ms,worst_frame_next_3s_ms,frames_over_33ms,gc0_collections,sampled_frames\n");
            for(int n=Math.Max(0,count-entries.Length);n<count;n++) {
                var e=entries[n%entries.Length];
                csv.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},{5:F3},{6:F3},{7:F3},{8:F3},{9:F3},{10:F3},{11},{12},{13}\n",
                    e.code,e.frame,e.prepared,e.displayed,e.focused,e.precedingMs,e.totalMs,e.visualMs,e.audioMs,e.firstMs,e.worstMs,e.slowFrames,e.gc,e.samples);
            }
            try {
#if UNITY_EDITOR
                string directory=Path.Combine(Application.dataPath,"../Logs/SentimentTiming");
#else
                string directory=Path.Combine(Application.persistentDataPath,"SentimentTiming");
#endif
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory,mode+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".csv"),csv.ToString());
                count=0;
            } catch(Exception e) { UnityEngine.Debug.LogWarning("감정 성능 기록 저장 실패: "+e.Message); }
        }
        public readonly struct Scope : IDisposable {
            readonly SentimentTimingTrace owner;
            readonly int index;
            readonly long start;
            public Scope(SentimentTimingTrace owner,int index) { this.owner=owner;this.index=index;start=Stopwatch.GetTimestamp(); }
            double Milliseconds => (Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
            public void VisualReady() { if(owner!=null) { owner.entries[index].visualMs=Milliseconds;owner.entries[index].displayed=true; } }
            public void AudioReady() { if(owner!=null)owner.entries[index].audioMs=Milliseconds-owner.entries[index].visualMs; }
            public void Dispose() { if(owner!=null)owner.entries[index].totalMs=Milliseconds; }
        }
#else
        public Scope Begin(PracticeSentimentActor actor) => default;
        public Scope Begin(string code,bool prepared) => default;
        public void Tick() { }
        public void Save(string mode) { }
        public readonly struct Scope : IDisposable {
            public void VisualReady() { }
            public void AudioReady() { }
            public void Dispose() { }
        }
#endif
    }
}
