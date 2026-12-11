using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Runs on the controller, never the inactive actor. No animation, audio or physics is played.
    public static class SentimentPreparation
    {
        // Opt-in: console stack traces can stall the Editor during a visible effect.
        public static bool VerboseLogging { get; set; }
        static readonly Unity.Profiling.ProfilerMarker PrepareMarker = new("Sentiment.Prepare");
        public static void PrepareArtwork(Texture2D artwork)
        {
            if (!artwork || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
            try { Graphics.Blit(artwork, target); }
            finally {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
        public static IEnumerator Run(PracticeSentimentActor[] actors)
        {
            yield return null; // Let the entering screen render first.
            var preparedArtwork = new HashSet<Texture2D>();
            foreach(var actor in actors)
            {
                if(!actor || actor.ResourcesPrepared)continue;
                var paths=actor.PreparationPaths;
                foreach(string path in paths)
                {
                    var request=Resources.LoadAsync<Object>(path);
                    yield return request;
                    if(!request.asset)Debug.LogError("감정 효과 준비 리소스 누락: "+path,actor);
                }
                if(!actor)continue;
                // Image-only reactions (including s2_3) have no PreparationPaths.
                // Touch their atlas on the GPU before the first visible RawImage draw.
                if (actor.artwork && preparedArtwork.Add(actor.artwork)) {
                    using (PrepareMarker.Auto()) PrepareArtwork(actor.artwork);
                    yield return null;
                }
                if (!actor) continue;
                if (Application.isPlaying)
                    yield return Assets.Scripts.Often.GameAudio.PrepareEmotion(actor.category, actor.name);
                if (!actor) continue;
                using (PrepareMarker.Auto()) actor.PrepareResources();
                // Spread each effect's sprite/material/UI allocations over separate frames.
                yield return null;
            }
        }
    }
}
