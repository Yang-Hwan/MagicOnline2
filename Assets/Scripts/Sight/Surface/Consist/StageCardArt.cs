using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Sight.Surface.Consist
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StageCardArt : RawImage
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            // Clip atlas background away along the outer chamfered border, never a rectangular patch.
            Vector2[] p={new Vector2(.115f,.98f),new Vector2(.885f,.98f),new Vector2(.99f,.925f),new Vector2(.99f,.075f),new Vector2(.89f,.02f),new Vector2(.11f,.02f),new Vector2(.01f,.075f),new Vector2(.01f,.925f)};
            vh.AddVert(r.center,color,uvRect.center);
            for(int i=0;i<p.Length;i++){
                vh.AddVert(r.min+Vector2.Scale(r.size,p[i]),color,uvRect.min+Vector2.Scale(uvRect.size,p[i]));
                vh.AddTriangle(0,i+1,(i+1)%p.Length+1);
            }
        }
    }
}
