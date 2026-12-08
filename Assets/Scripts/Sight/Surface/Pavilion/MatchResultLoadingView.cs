using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MatchResultLoadingView : MaskableGraphic
    {
        public const string Message = "경기 결과 확인 중";
        static readonly Color Cyan = new Color(0, .88f, .9f);
        float started;

        public static MatchResultLoadingView Create(RectTransform parent, TMP_FontAsset font)
        {
            var root = new GameObject("Result Loading", typeof(RectTransform), typeof(CanvasRenderer));
            root.layer = parent.gameObject.layer;
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(520, 112);
            rect.localScale = Vector3.one * Mathf.Min(1, Mathf.Max(1, parent.rect.width) / 560f);
            var panel = root.AddComponent<Image>();
            panel.color = Color.clear;
            panel.raycastTarget = true;
            var animation = new GameObject("Loading Animation", typeof(RectTransform), typeof(CanvasRenderer));
            animation.layer = root.layer;
            animation.transform.SetParent(root.transform, false);
            var animRect = (RectTransform)animation.transform;
            animRect.anchorMin = Vector2.zero; animRect.anchorMax = Vector2.one;
            animRect.offsetMin = animRect.offsetMax = Vector2.zero;
            var view = animation.AddComponent<MatchResultLoadingView>();
            view.raycastTarget = false;
            var label = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.layer = root.layer;
            label.transform.SetParent(root.transform, false);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = Message;
            text.fontSize = 32;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.94f, .95f, .96f);
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(480, 54);
            text.rectTransform.anchoredPosition = new Vector2(0, 18);
            return view;
        }

        public void SetVisible(bool visible)
        {
            transform.parent.gameObject.SetActive(visible);
            if (visible) { started = Time.unscaledTime; SetVerticesDirty(); }
        }
        void Update() { SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float elapsed = Time.unscaledTime - started;
            var center = rectTransform.rect.center;
            int active = Mathf.FloorToInt(elapsed / .45f) % 3;
            for (int dot = 0; dot < 3; dot++)
            {
                var origin = center + new Vector2((dot - 1) * 27, -36);
                var c = dot == active ? Cyan : new Color(.32f, .36f, .39f);
                int first = vh.currentVertCount;
                vh.AddVert(origin, c, Vector2.zero);
                for (int i = 0; i <= 20; i++)
                {
                    float a = i * Mathf.PI * 2 / 20;
                    vh.AddVert(origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5.5f, c, Vector2.zero);
                    if (i > 0) vh.AddTriangle(first, first + i, first + i + 1);
                }
            }
        }
    }
}
