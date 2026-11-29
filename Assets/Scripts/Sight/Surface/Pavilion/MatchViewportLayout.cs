using UnityEngine;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Match the table's centred 16:9 composition, independently of CanvasScaler's
    // width/height blend. Keep the hierarchy intact for input and replay paths.
    [DefaultExecutionOrder(-100)]
    public sealed class MatchViewportLayout : MonoBehaviour
    {
        RectTransform panel;
        Vector2 anchorMin, anchorMax, position, size;
        Vector3 scale;
        bool fitted;

        public static void Install(Transform target)
        {
            if (!target.GetComponent<MatchViewportLayout>())
                target.gameObject.AddComponent<MatchViewportLayout>();
        }

        void Awake()
        {
            panel = (RectTransform)transform;
            anchorMin = panel.anchorMin;
            anchorMax = panel.anchorMax;
            position = panel.anchoredPosition;
            size = panel.sizeDelta;
            scale = panel.localScale;
        }

        void OnEnable() { ApplyLayout(); }
        void Update() { ApplyLayout(); }

        public void ApplyLayout()
        {
            if (!panel || !(panel.parent is RectTransform parent)) return;
            var bounds = parent.rect;
            if (bounds.height <= 0 || bounds.width <= bounds.height * (16f / 9f) + .01f)
            {
                Restore();
                return;
            }

            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(1920, 1080);
            float factor = bounds.height / 1080f;
            panel.localScale = Vector3.one * factor;
            panel.anchoredPosition = Vector2.Scale(panel.pivot - Vector2.one * .5f, panel.sizeDelta) * factor;
            fitted = true;
        }

        void OnDisable() { Restore(); }
        void Restore()
        {
            if (!fitted || !panel) return;
            panel.anchorMin = anchorMin;
            panel.anchorMax = anchorMax;
            panel.anchoredPosition = position;
            panel.sizeDelta = size;
            panel.localScale = scale;
            fitted = false;
        }
    }
}
