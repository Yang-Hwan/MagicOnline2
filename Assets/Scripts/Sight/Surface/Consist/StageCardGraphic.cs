using Assets.Scripts.Often;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    // One mesh per preview instead of thousands of little route-dot GameObjects.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StageCardGraphic : MaskableGraphic
    {
        public enum Element { Preview,Thumb }
        public Element Kind;
        public StageMissions.Mission Mission;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;
            if(Kind==Element.Thumb){
                float radius=r.height*.5f;
                Quad(mesh,new Rect(r.xMin+radius,r.yMin,Mathf.Max(0,r.width-2*radius),r.height),Color.yellow);
                Disc(mesh,new Vector2(r.xMin+radius,r.center.y),radius,Color.yellow);
                Disc(mesh,new Vector2(r.xMax-radius,r.center.y),radius,Color.yellow);return;
            }
            if(Mission==null)return;
            const float ballRadius=14;
            Vector2 Position(Vector2 p)=>new Vector2(Mathf.Lerp(r.xMin+ballRadius+2,r.xMax-ballRadius-2,Mathf.Clamp01(p.y)),Mathf.Lerp(r.yMin+ballRadius+2,r.yMax-ballRadius-2,Mathf.Clamp01(p.x)));
            // Resample along distance, not recording frame count: consistent dashes and bounded geometry.
            if(Mission.route!=null&&Mission.route.Length>1){
                float total=0;for(int i=1;i<Mission.route.Length;i++)total+=Vector2.Distance(Position(Mission.route[i-1]),Position(Mission.route[i]));
                float spacing=Mathf.Max(8,total/350f),next=0,travel=0;
                for(int i=1;i<Mission.route.Length;i++){
                    var a=Position(Mission.route[i-1]);var b=Position(Mission.route[i]);float length=Vector2.Distance(a,b);
                    if(length<.001f)continue;
                    while(next<=travel+length){
                        float offset=next-travel;
                        var p=Vector2.Lerp(a,b,Mathf.Clamp01(offset/length));
                        var end=Vector2.Lerp(a,b,Mathf.Clamp01((offset+spacing*.48f)/length));
                        Line(mesh,p,end,2,new Color(.85f,1,1,.8f));next+=spacing;
                    }
                    travel+=length;
                }
            }
        }
        static void Triangle(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,Color color){int n=m.currentVertCount;m.AddVert(a,color,Vector2.zero);m.AddVert(b,color,Vector2.zero);m.AddVert(c,color,Vector2.zero);m.AddTriangle(n,n+1,n+2);}
        static void Line(VertexHelper m,Vector2 a,Vector2 b,float width,Color color){var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*width*.5f;Triangle(m,a-n,a+n,b+n,color);Triangle(m,a-n,b+n,b-n,color);}
        static void Quad(VertexHelper m,Rect r,Color color){Triangle(m,new Vector2(r.xMin,r.yMin),new Vector2(r.xMin,r.yMax),new Vector2(r.xMax,r.yMax),color);Triangle(m,new Vector2(r.xMin,r.yMin),new Vector2(r.xMax,r.yMax),new Vector2(r.xMax,r.yMin),color);}
        static void Disc(VertexHelper m,Vector2 c,float radius,Color color){const int count=32;for(int i=0;i<count;i++){float a=i*Mathf.PI*2/count,b=(i+1)*Mathf.PI*2/count;Triangle(m,c,c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,c+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,color);}}
    }
}
