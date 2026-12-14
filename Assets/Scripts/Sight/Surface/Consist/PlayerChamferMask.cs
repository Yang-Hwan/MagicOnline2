using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Sight.Surface.Consist
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlayerChamferMask:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;float c=Mathf.Min(15,r.height*.24f);
            var points=new[]{new Vector2(r.xMin+c,r.yMin),new Vector2(r.xMax-c,r.yMin),new Vector2(r.xMax,r.yMin+c),new Vector2(r.xMax,r.yMax-c),new Vector2(r.xMax-c,r.yMax),new Vector2(r.xMin+c,r.yMax),new Vector2(r.xMin,r.yMax-c),new Vector2(r.xMin,r.yMin+c)};
            vh.AddVert(r.center,Color.white,Vector2.zero);foreach(var p in points)vh.AddVert(p,Color.white,Vector2.zero);
            for(int i=0;i<8;i++)vh.AddTriangle(0,i+1,(i+1)%8+1);
        }
    }
}
