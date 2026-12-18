using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // A single non-interactive mesh for the two links on the 1672 x 941 login artwork.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LoginFooterGraphic : MaskableGraphic
    {
        internal const float Height=174, NewsX=548, SupportX=834, DividerX=779;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=rectTransform.rect;
            float y=r.center.y;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb,Color cc,Color cd)
            {
                int n=vh.currentVertCount;
                vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,cb,Vector2.zero);
                vh.AddVert(c,cc,Vector2.zero);vh.AddVert(d,cd,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
            void Fade(float top,float bottom,Color start,Color end)
            {
                Quad(new Vector2(r.xMin,top),new Vector2(r.xMax,top),new Vector2(r.xMax,bottom),
                    new Vector2(r.xMin,bottom),start,start,end,end);
            }
            var dusk=new Color32(2,8,37,202);
            Fade(r.yMax,y+9,new Color32(2,8,37,0),dusk);
            Fade(y+9,r.yMin,dusk,new Color32(2,8,36,232));

            Color line=new Color32(181,204,255,173),clear=new Color32(181,204,255,0);
            void Rule(float x,float end,Color left,Color right)
            {
                Quad(new Vector2(x,y+1),new Vector2(end,y+1),new Vector2(end,y-1),
                    new Vector2(x,y-1),left,right,right,left);
            }
            Rule(350,500,clear,line);
            Rule(1172,1322,line,clear);
            Quad(new Vector2(DividerX-1,y+21),new Vector2(DividerX+1,y+21),new Vector2(DividerX+1,y-21),
                new Vector2(DividerX-1,y-21),line,line,line,line);

            // Match the 28-unit icon grid in the approved design, independent of font glyph coverage.
            var origin=new Vector2(NewsX,y+21);
            Color ink=new Color32(255,223,54,255);
            Vector2 P(float x,float v)=>origin+new Vector2(x,-v)*1.5f;
            void Fill(Vector2 a,Vector2 b,Vector2 c,Vector2 d)=>Quad(a,b,c,d,ink,ink,ink,ink);
            void Rect(float x,float v,float width,float height)
                =>Fill(P(x,v),P(x+width,v),P(x+width,v+height),P(x,v+height));
            void Arc(float x,float v,float radius,float start,float sweep,int segments)
            {
                Vector2 Point(float angle,float distance)=>P(x+Mathf.Cos(angle)*distance,v+Mathf.Sin(angle)*distance);
                for(int i=0;i<segments;i++)
                {
                    float a=(start+sweep*i/segments)*Mathf.Deg2Rad;
                    float b=(start+sweep*(i+1)/segments)*Mathf.Deg2Rad;
                    Fill(Point(a,radius+1.2f),Point(b,radius+1.2f),Point(b,radius-1.2f),Point(a,radius-1.2f));
                }
            }
            // Announcement horn and handle.
            Rect(2,10,7,7.5f);
            Fill(P(10.5f,10),P(21.5f,5),P(21.5f,22.5f),P(10.5f,17.5f));
            Fill(P(4.5f,17),P(8,17),P(10.5f,24),P(7,24));
            Arc(21,14,4.8f,-40,80,8);

            // Headset with ear cups and microphone.
            origin.x=SupportX;
            ink=new Color32(104,222,255,255);
            Arc(14,13,10.5f,180,180,24);
            Rect(1.5f,12,6.5f,8.5f);Rect(20,12,6.5f,8.5f);
            Arc(18,17.5f,6,8,82,10);
            Rect(12,21.5f,6.5f,4);
        }
    }
}
