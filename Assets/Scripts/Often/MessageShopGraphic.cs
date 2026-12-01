using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    /// <summary>Native rounded comic panels; transparent corners at every UI scale.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MessageShopGraphic : MaskableGraphic
    {
        public Color Fill = new Color(.045f, .048f, .055f, .95f);
        public Color Border = Color.white;
        public float Radius = 20, Stroke = 2;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            float stroke = Mathf.Clamp(Stroke, 0, Mathf.Min(rect.width, rect.height) * .5f);
            var inner = new Rect(rect.x + stroke, rect.y + stroke, rect.width - stroke * 2, rect.height - stroke * 2);
            if (stroke > 0)
            {
                int start = vh.currentVertCount;
                for (int i = 0; i < 36; i++) vh.AddVert(Point(rect, Radius, i), Border, Vector2.zero);
                for (int i = 0; i < 36; i++) vh.AddVert(Point(inner, Mathf.Max(0, Radius - stroke), i), Border, Vector2.zero);
                for (int i = 0; i < 36; i++)
                {
                    int next = (i + 1) % 36;
                    vh.AddTriangle(start + i, start + next, start + 36 + i);
                    vh.AddTriangle(start + next, start + 36 + next, start + 36 + i);
                }
            }
            if (inner.width > 0 && inner.height > 0) Layer(vh, inner, Mathf.Max(0, Radius - stroke), Fill);
        }

        static Vector2 Point(Rect r, float radius, int i)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * .5f);
            int corner = i / 9, step = i % 9;
            var center = new Vector2(corner == 0 || corner == 3 ? r.xMax - radius : r.xMin + radius,
                corner < 2 ? r.yMax - radius : r.yMin + radius);
            float angle = (corner * 90 + step * 90f / 8) * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        static void Layer(VertexHelper vh, Rect r, float radius, Color tint)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * .5f);
            int start = vh.currentVertCount;
            vh.AddVert(r.center, tint, Vector2.zero);
            for (int i = 0; i < 36; i++) vh.AddVert(Point(r, radius, i), tint, Vector2.zero);
            const int count = 36;
            for (int i = 0; i < count; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % count);
        }
    }
}
