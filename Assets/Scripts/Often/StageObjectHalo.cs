using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StageObjectHalo : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            const int rings=32,segments=96;
            // A soft foreground crescent: the rear fades out rather than drawing
            // a complete ellipse over the ball. Broad bloom surrounds a soft core.
            for(int band=0;band<=rings;band++)for(int i=0;i<=segments;i++){
                float radius=band/(float)rings,a=i*Mathf.PI*2/segments;
                float depth=Mathf.Sin(a);
                float front=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.65f,.12f,depth));
                float d=radius-.54f;
                float core=Mathf.Exp(-d*d/.0064f)*.42f;
                float bloom=Mathf.Exp(-d*d/.065f)*.24f;
                float edge=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,radius));
                var c=color;c.a*=front*(core+bloom)*edge;
                vh.AddVert(r.center+new Vector2(Mathf.Cos(a)*r.width/2,depth*r.height/2)*radius,c,Vector2.zero);
                if(band<rings&&i<segments){
                    int n=band*(segments+1)+i;
                    vh.AddTriangle(n,n+segments+1,n+segments+2);
                    vh.AddTriangle(n,n+segments+2,n+1);
                }
            }
        }
    }
}
