using System;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Often
{
    // Phrase clips use the same actor codes in practice, multiplayer and recorded matches.
    internal sealed class SentimentVoices
    {
        readonly Dictionary<string, AudioClip> clips = new(StringComparer.Ordinal);

        public SentimentVoices() => LoadInto(clips);

        public static void LoadInto(Dictionary<string, AudioClip> destination)
        {
            foreach (var clip in Resources.LoadAll<AudioClip>("PracticeVoices"))
            {
                destination[clip.name] = clip;
                RequestData(clip);
            }
        }

        // Resources.LoadAll can return an AudioClip without its sample data.
        static void RequestData(AudioClip clip)
        {
            if (Application.isPlaying && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
        }

        public AudioClip Get(string code)
        {
            if (!clips.TryGetValue(code, out var clip) || !clip) return null;
            RequestData(clip);
            return clip;
        }

        public static void Play(GameObject display, AudioClip clip, int category, GameObject actor)
        {
            // The display stays alive after the artwork fades, so long lines can finish.
            if (clip && clip.loadState == AudioDataLoadState.Loaded)
            {
                if (Application.isPlaying) SentimentAudioPlayer.Play(display, clip);
                return;
            }
            GameAudio.Emotion(category, actor.name, actor);
        }
    }
}
