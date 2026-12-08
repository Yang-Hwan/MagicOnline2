using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // One presenter per match panel. Presentation never changes physics timeScale.
    public sealed class MatchPhaseMotion : MonoBehaviour
    {
        public const float ReadyDuration = 1.2f, GoDuration = .65f, FinishDuration = 1.3f;
        public const float OpeningDuration = ReadyDuration + GoDuration;
        static MatchPhaseMotion active;
        public static bool BlocksInput => active && (active.waiting || active.playing);
        public static bool OpeningComplete => !active || active.opened;
        public static bool NeedsFinish => active && !active.finished;
        bool waiting, playing, opened, finished;
        Coroutine opening;
        RectTransform overlay, title;
        RawImage artwork;
        RectMask2D reveal;
        MatchPhaseShards shards;

        public static void BeginMatch(GameObject panel)
        {
            var motion = panel.GetComponent<MatchPhaseMotion>() ?? panel.AddComponent<MatchPhaseMotion>();
            motion.StopAllCoroutines();
            motion.opening = null;
            motion.waiting = true; motion.playing = motion.opened = motion.finished = false;
            active = motion;
            motion.Build(); motion.overlay.gameObject.SetActive(false);
        }
        public static void StartOpening(Action complete, double at = 0, Func<double> clock = null)
        {
            if (!active) { complete?.Invoke(); return; }
            if (active.opened) { complete?.Invoke(); return; }
            if (active.opening != null || active.finished) return;
            active.opening = active.StartCoroutine(active.Open(complete, at, clock));
        }
        IEnumerator Open(Action complete, double at, Func<double> clock)
        {
            clock = clock ?? (() => Time.unscaledTimeAsDouble);
            if (at <= 0) at = clock();
            while (clock() < at) yield return null;
            playing = true;
            yield return Animate("ready", ReadyDuration, SoundCue.MatchReady, 0, at, clock);
            yield return Animate("go", GoDuration, SoundCue.MatchGo, 1, at + ReadyDuration, clock);
            overlay.gameObject.SetActive(false);
            waiting = playing = false; opened = true; opening = null;
            complete?.Invoke();
        }
        public static IEnumerator Finish()
        {
            if (!active || active.finished) yield break;
            var owner = active;
            owner.finished = true;
            if (owner.opening != null) owner.StopCoroutine(owner.opening);
            owner.opening = null; owner.waiting = false; owner.playing = true;
            yield return owner.Animate("finish", FinishDuration, SoundCue.MatchFinish, 2,
                Time.unscaledTimeAsDouble, () => Time.unscaledTimeAsDouble);
            if (owner) { owner.overlay.gameObject.SetActive(false); owner.playing = false; }
        }
        public static void HideFinish()
        {
            if (!active || !active.finished) return;
            active.playing = false;
            if (active.overlay) active.overlay.gameObject.SetActive(false);
        }
        void Build()
        {
            if (overlay) return;
            var root = new GameObject("Match Phase Overlay", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(transform, false);
            overlay = root.GetComponent<RectTransform>();
            overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var blocker = root.GetComponent<Image>(); blocker.color = Color.clear; blocker.raycastTarget = true;
            var mask = new GameObject("Title Reveal", typeof(RectTransform), typeof(RectMask2D));
            mask.transform.SetParent(overlay, false);
            var maskRect = mask.GetComponent<RectTransform>();
            maskRect.anchorMin = Vector2.zero; maskRect.anchorMax = Vector2.one;
            maskRect.offsetMin = maskRect.offsetMax = Vector2.zero;
            reveal = mask.GetComponent<RectMask2D>();
            var art = new GameObject("Title", typeof(RectTransform), typeof(RawImage));
            art.transform.SetParent(mask.transform, false);
            artwork = art.GetComponent<RawImage>(); artwork.raycastTarget = false;
            title = artwork.rectTransform;
            var particles = new GameObject("Gold Fragments", typeof(RectTransform), typeof(MatchPhaseShards));
            particles.transform.SetParent(overlay, false);
            shards = particles.GetComponent<MatchPhaseShards>(); shards.raycastTarget = false;
        }
        IEnumerator Animate(string asset, float duration, SoundCue sound, int kind, double at, Func<double> clock)
        {
            Build(); overlay.SetAsLastSibling(); overlay.gameObject.SetActive(true);
            artwork.texture = Resources.Load<Texture2D>("Gameplay/match-" + asset);
            if (!artwork.texture) Debug.LogError("Missing match phase artwork: " + asset);
            float width = Mathf.Min(700, overlay.rect.width * (kind == 1 ? .56f : .62f));
            title.sizeDelta = new Vector2(width, artwork.texture ? width * artwork.texture.height / artwork.texture.width : width * .42f);
            if (clock() - at < duration) GameAudio.Play(sound, .75f);
            while (clock() - at < duration)
            {
                if (!this || !isActiveAndEnabled) yield break;
                float t = Mathf.Max(0, (float)(clock() - at));
                float scale = 1, x = 0, alpha = 1;
                if (kind == 0)
                {
                    scale = Mathf.Lerp(.87f, 1, Ease(t / .28f));
                    if (t > .98f) { alpha = 1 - (t - .98f) / .22f; scale *= Mathf.Lerp(1, .94f, 1 - alpha); }
                    reveal.padding = new Vector4(0, 0, overlay.rect.width * (1 - Ease(t / .3f)), 0);
                }
                else if (kind == 1)
                {
                    reveal.padding = Vector4.zero;
                    float travel = overlay.rect.width * .8f;
                    x = t < .15f ? Mathf.Lerp(-travel, 20, Ease(t / .15f)) : t < .23f ? Mathf.Lerp(20, 0, Ease((t - .15f) / .08f)) : 0;
                    scale = t < .23f ? Mathf.Lerp(1.12f, 1, Ease(t / .23f)) : 1;
                    if (t > .45f) { float p = (t - .45f) / .2f; x = travel * p * p; alpha = 1 - p; }
                }
                else
                {
                    reveal.padding = Vector4.zero;
                    scale = t < .16f ? Mathf.Lerp(1.55f, .96f, Ease(t / .16f)) : t < .27f ? Mathf.Lerp(.96f, 1.035f, Ease((t - .16f) / .11f)) : Mathf.Lerp(1.035f, 1, Ease((t - .27f) / .12f));
                    alpha = t < .08f ? t / .08f : t > 1.05f ? 1 - (t - 1.05f) / .25f : 1;
                }
                title.anchoredPosition = new Vector2(x, -overlay.rect.height * .025f);
                title.localScale = Vector3.one * scale;
                artwork.color = new Color(1, 1, 1, Mathf.Clamp01(alpha));
                shards.Sample(kind == 2 ? t - .16f : -1, width);
                yield return null;
            }
            artwork.color = Color.clear; shards.Sample(-1, width);
        }
        static float Ease(float t) { t = Mathf.Clamp01(t); return 1 - (1-t)*(1-t)*(1-t); }
        void OnDisable()
        {
            StopAllCoroutines(); opening = null; waiting = playing = false;
            if (overlay) overlay.gameObject.SetActive(false);
            if (active == this) active = null;
        }
    }

    public sealed class MatchPhaseShards : MaskableGraphic
    {
        float age = -1, width;
        public void Sample(float time, float span) { age = time; width = span; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); if (age < 0 || age > .48f) return;
            for (int i = 0; i < 8; i++)
            {
                float angle = (i * 47 + 18) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var center = Vector2.Scale(direction, new Vector2(width * .36f + age * 110, width * .11f + age * 75));
                var side = new Vector2(-direction.y, direction.x) * (3 + i % 3);
                Color tint = new Color(1, .72f + (i % 2) * .16f, .16f, 1 - age / .48f);
                int n = mesh.currentVertCount;
                mesh.AddVert(center + direction * 12, tint, Vector2.zero);
                mesh.AddVert(center - direction * 5 + side, tint, Vector2.zero);
                mesh.AddVert(center - direction * 5 - side, tint, Vector2.zero);
                mesh.AddTriangle(n, n + 1, n + 2);
            }
        }
    }
}
