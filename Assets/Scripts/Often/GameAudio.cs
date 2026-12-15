using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    public enum SoundCue
    {
        Click, Open, Close, Error, Notify, Request, Accept, Cancel, Chat,
        Strike, Ball, Cushion, Pull, Aim, Turn, Start, Timeout, FinishReady,
        Score, Combo, Foul, Victory, Defeat, Draw, Count, CountDone, Coin,
        LevelUp, Reward, Attendance, Equip, Spark, Pulse, Flame,
        Anger, Encourage, Disappoint, Grumble, Despair, Joy, Thanks, Relief, ScoreCoin,
        MatchReady, MatchGo, MatchFinish, TurnLocal, TurnOther
    }

    // All sounds are local presentation. Never consume Unity's gameplay random state.
    [DefaultExecutionOrder(-10000)]
    public sealed class GameAudio : MonoBehaviour
    {
        static GameAudio instance;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<SoundCue, float> lastPlayed = new Dictionary<SoundCue, float>();
        readonly AudioSource[] voices = new AudioSource[12];
        AudioSource scoreVoice;
        // In order: 좋았어, 아싸, 나이스, 고마워, 땡큐, 휴~ 다행이다, 그럼 그렇지, 달달하네.
        public static readonly string[] ScoreVoiceCodes = {
            "s6_1", "s6_2", "s6_3", "s7_1", "s7_2", "s8_1", "s8_2", "s8_3"
        };
        readonly List<RaycastResult> hits = new List<RaycastResult>();
        readonly System.Random random = new System.Random();
        AudioSource music;
        string musicName;
        string requestedMusic = "Lobby";
        static readonly string[] musicOptions = { "BrightDay", "Lobby", "Lounge", "Match", "" };
        public static readonly string[] MusicTitles = { "산뜻한 하루", "기존 로비", "기존 대기실", "기존 경기", "화면별 자동" };
        public static int MusicSelection => Mathf.Clamp(PlayerPrefs.GetInt("Audio.Track", 0), 0, musicOptions.Length - 1);
        public static void SelectMusic(int index)
        {
            PlayerPrefs.SetInt("Audio.Track", Mathf.Clamp(index, 0, musicOptions.Length - 1));
            PlayerPrefs.Save();
            if (instance) Music(instance.requestedMusic);
        }
        float musicGain, duckUntil;
        bool focused = true;
        Button pressed;
        Vector2 pressPosition;
        int nextVoice;
        float saveAt = -1;

        public static float MusicVolume => PlayerPrefs.GetFloat("Audio.Music", .3f);
        public static float GameVolume => PlayerPrefs.GetFloat("Audio.Game", .8f);
        public static float UiVolume => PlayerPrefs.GetFloat("Audio.Ui", .65f);
        public static bool Muted => PlayerPrefs.GetInt("Audio.Muted", 0) != 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (!instance) new GameObject("Game Audio").AddComponent<GameAudio>();
        }

        void Awake()
        {
            if (instance && instance != this) { Destroy(gameObject); return; }
            instance = this;
            focused = Application.isFocused;
            DontDestroyOnLoad(gameObject);
            music = Source(true);
            scoreVoice = Source(false);
            for (int i = 0; i < voices.Length; i++) voices[i] = Source(false);
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio")) clips[clip.name] = clip;
            SceneManager.activeSceneChanged += SceneChanged;
            SetSceneMusic(SceneManager.GetActiveScene().name);
        }

        AudioSource Source(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            source.volume = 0;
            return source;
        }

        public static void SetVolume(string channel, float value)
        {
            PlayerPrefs.SetFloat("Audio." + channel, Mathf.Clamp01(value));
            if (instance) { instance.saveAt = Time.unscaledTime + .5f; instance.StopEffects(); }
            else PlayerPrefs.Save();
        }

        public static void SetMuted(bool muted)
        {
            PlayerPrefs.SetInt("Audio.Muted", muted ? 1 : 0);
            PlayerPrefs.Save();
            if (instance) instance.StopEffects();
        }

        public static void Play(SoundCue cue, float strength = 1, float pitch = 1)
        {
            if (!Application.isPlaying || !instance || ((Muted || !instance.focused) && !MatchReplayRecorder.IsRecording)) return;
            instance.PlayCue(cue, strength, pitch);
        }

        static bool IsGame(SoundCue cue) => (cue >= SoundCue.Strike && cue <= SoundCue.Foul) || cue == SoundCue.ScoreCoin || cue >= SoundCue.MatchReady;

        readonly Assets.Scripts.Sight.Surface.Pavilion.SentimentTimingTrace presentationAudioTrace = new();
        void PlayCue(SoundCue cue, float strength, float pitch)
        {
            bool measured=cue==SoundCue.Score || cue==SoundCue.Combo || cue==SoundCue.Foul || cue==SoundCue.ScoreCoin || cue==SoundCue.Victory || cue==SoundCue.Defeat || cue==SoundCue.Draw;
            using var timing=measured ? presentationAudioTrace.Begin("audio:"+cue,true) : default;
            timing.VisualReady();
            float now = Time.unscaledTime;
            bool impact = cue == SoundCue.Ball || cue == SoundCue.Cushion;
            float interval = impact ? .025f : (cue == SoundCue.Count || cue == SoundCue.ScoreCoin) ? .07f : cue == SoundCue.Coin ? .09f : .12f;
            if (lastPlayed.TryGetValue(cue, out float last) && now - last < interval) return;
            string key = cue.ToString();
            if (impact || (cue >= SoundCue.Anger && cue <= SoundCue.Relief)) key += "_" + random.Next(1, 4);
            if (!clips.TryGetValue(key, out var clip)) return;
            float contactPitch = cue == SoundCue.Strike || cue == SoundCue.Ball
                ? 1 + (float)(random.NextDouble() * .03 - .015) : 1;
            float actualPitch = Mathf.Clamp(pitch * contactPitch, .7f, 1.5f);
            float gain = Mathf.Clamp01(strength);
            if (cue >= SoundCue.Anger && cue <= SoundCue.Relief && lastPlayed.TryGetValue(SoundCue.Score,out float scored) && now-scored<.5f)gain*=.5f;
            lastPlayed[cue] = now;
            // Recording describes the match, independent of this client's focus, mute,
            // device volume or asynchronous audio loading state.
            if(cue>=SoundCue.Strike && cue!=SoundCue.Equip && cue!=SoundCue.Reward && cue!=SoundCue.Attendance)
                MatchReplayRecorder.RecordAudio(key,gain,actualPitch,!IsGame(cue));
            if(Muted || !focused)return;
            if(((cue>=SoundCue.Anger && cue<=SoundCue.Relief) || measured) && clip.loadState!=AudioDataLoadState.Loaded) {
                if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                return;
            }
            AudioSource voice = null;
            for (int i = 0; i < voices.Length; i++)
            {
                var candidate = voices[(nextVoice + i) % voices.Length];
                if (!candidate.isPlaying) { voice = candidate; break; }
            }
            if (!voice) voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            voice.Stop();
            voice.clip = clip;
            voice.pitch = actualPitch;
            voice.volume = gain * (IsGame(cue) ? GameVolume : UiVolume);
            voice.Play();
            timing.AudioReady();
            if (cue == SoundCue.Victory || cue == SoundCue.Defeat || cue == SoundCue.Draw || cue == SoundCue.LevelUp)
                duckUntil = now + clip.length;
        }

        public static void Impact(Component ball, Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < .08f) return;
            bool otherBall = collision.collider.gameObject.layer == LayerMask.NameToLayer("Ball");
            // Cushion/table contacts are silent; only ball-to-ball contacts play audio.
            if (!otherBall) return;
            // A fast grazing pass is a soft contact: loudness follows the closing
            // velocity along the contact normal, not the tangential ball speed.
            if (collision.contactCount > 0)
            {
                speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
                if (speed < .08f) return;
            }
            // Both balls receive the same collision callback.
            if (ball.gameObject.GetEntityId() > collision.collider.gameObject.GetEntityId()) return;
            Play(SoundCue.Ball, Mathf.Clamp(speed / 5f, .08f, .85f));
        }

        readonly HashSet<AudioClip> preparedEmotionClips = new HashSet<AudioClip>();
        AudioSource emotionWarmVoice;

        // Loading an AudioClip alone does not exercise the native first-play path.
        // Use a separate, permanently silent voice; never consume gameplay voices,
        // emotion cooldowns, random choices or the crow's repeat counter.
        public static System.Collections.IEnumerator PrepareEmotion(int category, string code)
        {
            var owner=instance;
            if(!owner || category<1 || category>8)yield break;
            bool dedicated=(SentimentAudioPlayer.Supports(code) || System.Array.IndexOf(ScoreVoiceCodes,code)>=0) && owner.clips.ContainsKey(code);
            for(int variant=1;variant<=(dedicated ? 1 : 3);variant++) {
                string key=dedicated ? code : ((SoundCue)((int)SoundCue.Anger+category-1))+"_"+variant;
                yield return owner.PreparePresentationClip(key);
            }
        }
        public static readonly string[] MatchPresentationSounds = { "Score", "Combo", "Foul", "ScoreCoin", "Victory", "Defeat", "Draw" };
        public static System.Collections.IEnumerator PrepareMatchPresentation()
        {
            var owner=instance;
            if(!owner)yield break;
            foreach(string key in MatchPresentationSounds) {
                if(!owner)yield break;
                yield return owner.PreparePresentationClip(key);
            }
        }
        System.Collections.IEnumerator PreparePresentationClip(string key)
        {
            if(!clips.TryGetValue(key,out var clip) || preparedEmotionClips.Contains(clip))yield break;
            try {
                if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                while(clip.loadState==AudioDataLoadState.Loading)yield return null;
                if(clip.loadState!=AudioDataLoadState.Loaded)yield break;
                if(!emotionWarmVoice) {
                    emotionWarmVoice=Source(false);emotionWarmVoice.mute=true;emotionWarmVoice.volume=0;
                }
                emotionWarmVoice.clip=clip;emotionWarmVoice.Play();
                yield return null;
                preparedEmotionClips.Add(clip);
            } finally {
                if(emotionWarmVoice) { emotionWarmVoice.Stop();emotionWarmVoice.clip=null; }
            }
            yield return null;
        }

        public static void Emotion(int category, string actorCode = null, GameObject actor = null)
        {
            if (!instance || category < 1 || category > 8) return;
            if (category >= 6 && System.Array.IndexOf(ScoreVoiceCodes, actorCode) >= 0 &&
                instance.clips.TryGetValue(actorCode, out var line))
            {
                // The bubble can disappear before the line ends. Keep speech on the audio host.
                const float gain = .85f;
                MatchReplayRecorder.RecordAudio(actorCode, gain);
                if (!Muted && instance.focused)
                {
                    var source = instance.scoreVoice;
                    source.Stop();
                    source.clip = line;
                    source.volume = GameVolume * gain;
                    source.Play();
                }
                return;
            }
            if (actor && SentimentAudioPlayer.Supports(actorCode) && instance.clips.TryGetValue(actorCode, out var clip))
            {
                if (Application.isPlaying && ((!Muted && instance.focused) || MatchReplayRecorder.IsRecording)) SentimentAudioPlayer.Play(actor, clip);
                return;
            }
            if (Time.unscaledTime < instance.nextEmotion) return;
            instance.nextEmotion = Time.unscaledTime + 1.1f;
            Play((SoundCue)((int)SoundCue.Anger + category - 1), .4f);
        }
        float nextEmotion;

        public static void Music(string name)
        {
            if (!instance) return;
            instance.requestedMusic = name;
            string selected = musicOptions[MusicSelection];
            if (!string.IsNullOrEmpty(selected)) name = selected;
            if (instance.musicName == name) return;
            instance.musicName = name;
            instance.musicGain = 0;
            instance.music.Stop();
            instance.music.volume = 0;
            if (instance.clips.TryGetValue(name, out var clip))
            {
                instance.music.clip = clip;
                instance.music.Play();
            }
        }

        void SetSceneMusic(string scene)
        {
            Music(scene == "Hall" ? "Lounge" : scene == "Pavilion" || scene.StartsWith("TableSet") ? "Match" : "Lobby");
        }

        void SceneChanged(Scene previous, Scene current)
        {
            presentationAudioTrace.Save("score-audio");
            StopEffects();
            pressed = null;
            nextEmotion = 0;
            SetSceneMusic(current.name);
        }

        void StopEffects()
        {
            SentimentAudioPlayer.StopAll();
            if (scoreVoice) scoreVoice.Stop();
            foreach (var voice in voices) if (voice) voice.Stop();
            lastPlayed.Clear();
        }

        void Update()
        {
            presentationAudioTrace.Tick();
            if (saveAt >= 0 && Time.unscaledTime >= saveAt) { PlayerPrefs.Save(); saveAt = -1; }
            float target = Muted || !focused ? 0 : MusicVolume * (Time.unscaledTime < duckUntil ? .25f : 1);
            musicGain = Mathf.MoveTowards(musicGain, target, Time.unscaledDeltaTime * .7f);
            music.volume = musicGain;
            // Only raycast on input transitions, including dynamically created popup buttons.
            if (Input.GetMouseButtonDown(0)) { pressPosition = Input.mousePosition; pressed = ButtonAt(pressPosition); }
            if (Input.GetMouseButtonUp(0))
            {
                if (pressed && pressed.IsInteractable() && pressed == ButtonAt(Input.mousePosition) &&
                    Vector2.Distance(pressPosition, Input.mousePosition) < 15) Play(SoundCue.Click, .65f);
                pressed = null;
            }
            if (Input.GetButtonDown("Submit") && EventSystem.current)
            {
                var selected = EventSystem.current.currentSelectedGameObject;
                var button = selected ? selected.GetComponent<Button>() : null;
                if (button && button.IsInteractable()) Play(SoundCue.Click, .65f);
            }
        }

        Button ButtonAt(Vector2 position)
        {
            var events = EventSystem.current;
            if (!events) return null;
            hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            return hits.Count == 0 ? null : hits[0].gameObject.GetComponentInParent<Button>();
        }

        void OnApplicationFocus(bool value)
        {
            focused = value;
            if (!value) { StopEffects(); music.Pause(); }
            else music.UnPause();
        }

        void OnDestroy()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            if (instance == this) instance = null;
        }

        void OnApplicationQuit() { presentationAudioTrace.Save("score-audio"); if (saveAt >= 0) PlayerPrefs.Save(); }
    }
}
