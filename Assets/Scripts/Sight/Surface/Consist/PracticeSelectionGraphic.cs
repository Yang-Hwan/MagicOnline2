using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    // Vector selection overlay follows the artwork's bevels at any canvas scale.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PracticeSelectionGraphic : MaskableGraphic
    {
        public int Option;
        static readonly Vector2[][] Outlines={
            new[]{new Vector2(47,7),new Vector2(348,7),new Vector2(376,33),new Vector2(375,180),new Vector2(352,204),new Vector2(22,204),new Vector2(4,181),new Vector2(17,34)},
            new[]{new Vector2(42,10),new Vector2(373,10),new Vector2(395,29),new Vector2(391,180),new Vector2(369,204),new Vector2(22,204),new Vector2(5,184),new Vector2(13,36)},
            new[]{new Vector2(43,11),new Vector2(349,7),new Vector2(378,29),new Vector2(371,181),new Vector2(345,203),new Vector2(24,203),new Vector2(4,182),new Vector2(15,35)},
            new[]{new Vector2(43,9),new Vector2(384,7),new Vector2(404,28),new Vector2(388,181),new Vector2(369,204),new Vector2(24,204),new Vector2(6,184),new Vector2(15,34)}
        };
        static readonly Vector2[] Sizes={new Vector2(385,211),new Vector2(405,211),new Vector2(387,210),new Vector2(414,210)};
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();int index=Mathf.Clamp(Option,0,3);
            var rect=rectTransform.rect;var scale=rect.size/Sizes[index];float unit=scale.x;
            Vector2 Point(Vector2 p)=>new Vector2(rect.xMin+p.x*scale.x,rect.yMax-p.y*scale.y);
            var points=Outlines[index];
            // Soft spread surrounding the sharp yellow contour, without square corners.
            for(int layer=7;layer>=1;layer--)
                Outline(vh,points,Point,(6+layer*3)*unit,new Color(1,.78f,0,.025f));
            Outline(vh,points,Point,9*unit,new Color(1,.7f,0));
            Outline(vh,points,Point,5*unit,new Color(1,1,.12f));
            Outline(vh,points,Point,1.5f*unit,new Color(1,1,.72f));

            var center=Point(new Vector2(Sizes[index].x-39,24));float radius=51*unit;
            Disc(vh,center+new Vector2(3,-5)*unit,radius+3*unit,new Color(0,0,0,.45f));
            Disc(vh,center,radius,new Color(.025f,.025f,.025f));
            Disc(vh,center,radius-4*unit,Color.white);
            Disc(vh,center,radius-9*unit,new Color(.03f,.03f,.02f));
            Disc(vh,center,radius-13*unit,new Color(1,.84f,.01f),new Color(1,.97f,.12f));
            // Small enamel reflection leaves the bold check unmistakable.
            Disc(vh,center+new Vector2(-19,24)*unit,7*unit,new Color(1,1,1,.82f));
            var a=center+new Vector2(-23,0)*unit;
            var b=center+new Vector2(-6,-17)*unit;
            var c=center+new Vector2(24,18)*unit;
            var ink=new Color(.015f,.015f,.01f);
            Stroke(vh,a,b,12*unit,ink);Stroke(vh,b,c,12*unit,ink);
            Disc(vh,a,6*unit,ink);Disc(vh,b,6*unit,ink);Disc(vh,c,6*unit,ink);
        }
        static void Outline(VertexHelper vh,Vector2[] points,System.Func<Vector2,Vector2> map,float width,Color color)
        {
            for(int i=0;i<points.Length;i++){
                var p=map(points[i]);Stroke(vh,p,map(points[(i+1)%points.Length]),width,color);
                Disc(vh,p,width*.5f,color);
            }
        }
        static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,float width,Color color)
        {
            var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*width*.5f;int start=vh.currentVertCount;
            vh.AddVert(a-n,color,Vector2.zero);vh.AddVert(a+n,color,Vector2.zero);
            vh.AddVert(b+n,color,Vector2.zero);vh.AddVert(b-n,color,Vector2.zero);
            vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
        }
        static void Disc(VertexHelper vh,Vector2 center,float radius,Color color,Color? top=null)
        {
            const int count=64;int start=vh.currentVertCount;
            vh.AddVert(center,top.HasValue?Color.Lerp(color,top.Value,.5f):color,Vector2.zero);
            for(int i=0;i<count;i++){
                float angle=i*Mathf.PI*2/count;var d=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                vh.AddVert(center+d*radius,top.HasValue?Color.Lerp(color,top.Value,(d.y+1)*.5f):color,Vector2.zero);
                vh.AddTriangle(start,start+1+i,start+1+(i+1)%count);
            }
        }
    }
}
