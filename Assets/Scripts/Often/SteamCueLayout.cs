using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // Enlarge the locomotive uniformly, then fit the shaft into the remaining length.
    public sealed class SteamCueLayout : BaseMeshEffect
    {
        const float LocomotiveScale = 1.7f * .8f;
        Material animationMaterial;
        Material previousMaterial;
        public float PreviewTime = -1;
        public static void Apply(RawImage image)
        {
            bool steam = image.texture && (image.texture.name == DailyCueArt.Prefix + "SteamLegend" || image.texture.name == "SteamLegend");
            var effect = image.GetComponent<SteamCueLayout>();
            if (steam && !effect) effect = image.gameObject.AddComponent<SteamCueLayout>();
            if (effect) { effect.enabled = steam; if (steam) effect.EnsureAnimation(image); image.SetVerticesDirty(); }
        }

        void EnsureAnimation(RawImage image)
        {
            if (!animationMaterial)
            {
                var shader = Resources.Load<Shader>("Gameplay/PremiumCues/SteamCueUI");
                if (!shader) return;
                previousMaterial = image.material;
                animationMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            image.material = animationMaterial;
            UpdateAnimation();
        }

        void Update() { UpdateAnimation(); }
        protected override void OnEnable()
        {
            base.OnEnable();
            var image = GetComponent<RawImage>();
            if (image && image.texture && (image.texture.name == DailyCueArt.Prefix + "SteamLegend" || image.texture.name == "SteamLegend"))
                EnsureAnimation(image);
        }
        public void UpdateAnimation()
        {
            if (!animationMaterial || !graphic) return;
            float time = PreviewTime >= 0 ? PreviewTime : Time.unscaledTime;
            animationMaterial.SetFloat("_SteamTime", time);
            // Masking may create a stencil material; it needs the same animation clock.
            graphic.materialForRendering.SetFloat("_SteamTime", time);
        }

        protected override void OnDisable()
        {
            if (graphic && animationMaterial && graphic.material == animationMaterial) graphic.material = previousMaterial;
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            if (animationMaterial) { if (Application.isPlaying) Destroy(animationMaterial); else DestroyImmediate(animationMaterial); }
            base.OnDestroy();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4) return;
            var image = graphic as RawImage;
            if (!image || !image.texture) return;
            UIVertex lower = default, upper = default;
            mesh.PopulateUIVertex(ref lower, 0); mesh.PopulateUIVertex(ref upper, 2);
            float width = upper.position.x - lower.position.x;
            float height = upper.position.y - lower.position.y;
            float naturalWidth = height * image.texture.width / image.texture.height;
            if (naturalWidth >= width) return;
            // The first 36% includes the entire engine and coupling; the last 4% retains the tip.
            float[] u = { 0, .36f, .96f, 1 };
            float[] x = { 0, naturalWidth * .36f * LocomotiveScale, width - naturalWidth * .04f * LocomotiveScale, width };
            // Keep every strip rectangular: interpolating UVs across a tapered quad bends
            // the painted shaft at its triangle diagonal. The artwork already contains its taper.
            float centerY = (lower.position.y + upper.position.y) * .5f;
            mesh.Clear();
            for (int part = 0; part < 3; part++)
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    bool right = corner >= 2, top = corner == 1 || corner == 2;
                    int end = part + (right ? 1 : 0);
                    var vertex = lower;
                    float y = centerY + (top ? .5f : -.5f) * height * LocomotiveScale;
                    vertex.position = new Vector3(lower.position.x + x[end], y, lower.position.z);
                    vertex.uv0 = new Vector4(Mathf.Lerp(lower.uv0.x, upper.uv0.x, u[end]), top ? upper.uv0.y : lower.uv0.y, 0, 0);
                    mesh.AddVert(vertex);
                }
                int start = part * 4;
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start + 2, start + 3, start);
            }
        }
    }
}
