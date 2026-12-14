using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Sight.Surface.Consist
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlayerHeaderAvatarMask : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            Vector2[] points={new Vector2(0,.78f),new Vector2(.22f,1),Vector2.one,new Vector2(1,.2f),new Vector2(.8f,0),Vector2.zero};
            vh.AddVert(r.center,Color.white,Vector2.zero);
            for(int i=0;i<points.Length;i++){vh.AddVert(r.min+Vector2.Scale(r.size,points[i]),Color.white,Vector2.zero);vh.AddTriangle(0,i+1,(i+1)%points.Length+1);}
        }
    }
}
