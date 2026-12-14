using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CueLockerGraphic : MaskableGraphic
    {
        public enum Finish { Panel, Inset, Gold, Muted, Fill, Blue, Header, Background, Group, Cream, Equipped, Outline }
        public Finish finish;
        public bool playerTheme;
        public float previewEndWidth;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;float solidEnd=r.xMax;
            if(finish==Finish.Outline){
                float outlineRadius=Mathf.Min(20,Mathf.Min(r.width,r.height)*.5f);var inside=Inset(r,2.5f);
                for(int corner=0;corner<4;corner++)for(int step=0;step<=8;step++){
                    float angle=(corner*90+step*90f/8)*Mathf.Deg2Rad;
                    Vector2 Point(Rect bounds,float curve)=>new Vector2((corner==0||corner==3?bounds.xMax-curve:bounds.xMin+curve)+Mathf.Cos(angle)*curve,(corner<2?bounds.yMax-curve:bounds.yMin+curve)+Mathf.Sin(angle)*curve);
                    vh.AddVert(Point(r,outlineRadius),new Color(1,.88f,.28f),Vector2.zero);
                    vh.AddVert(Point(inside,Mathf.Max(0,outlineRadius-2.5f)),new Color(1,.88f,.28f),Vector2.zero);
                }
                for(int i=0;i<36;i++){int next=(i+1)%36;vh.AddTriangle(i*2,next*2,next*2+1);vh.AddTriangle(i*2,next*2+1,i*2+1);}
                return;
            }
            bool preview=finish==Finish.Fill&&previewEndWidth>r.width;
            if(preview)r.width=previewEndWidth;
            bool gold=finish==Finish.Gold,fill=finish==Finish.Fill;
            bool header=finish==Finish.Header,backdrop=finish==Finish.Background||finish==Finish.Group;
            bool panel=finish==Finish.Panel||finish==Finish.Equipped,cream=finish==Finish.Cream;
            float radius=backdrop?28:panel?20:Mathf.Min(13,r.height*.3f);
            if(r.width<1||r.height<1)return;
            Layer(vh,new Rect(r.x+1,r.y-3,r.width,r.height),radius,new Color(0,0,0,.25f),new Color(0,0,0,.25f));
            bool inset=finish==Finish.Inset||finish==Finish.Muted;
            var brass=finish==Finish.Equipped?new Color(1,.86f,.25f):inset?new Color(.63f,.65f,.38f,.10f):new Color(.68f,.59f,.33f,.88f);
            if(playerTheme&&!inset&&finish!=Finish.Equipped)brass=new Color(.25f,.67f,.88f,.88f);
            Layer(vh,r,radius,brass,playerTheme&&!inset&&finish!=Finish.Equipped?new Color(.8f,.93f,1):finish==Finish.Equipped?new Color(1,.96f,.58f):inset?new Color(.78f,.75f,.44f,.12f):new Color(.90f,.79f,.47f,.92f));
            r=Inset(r,finish==Finish.Equipped?2.5f:1.4f);
            Color bottom=gold||fill?new Color(.68f,.49f,.08f):cream?new Color(.88f,.83f,.65f):finish==Finish.Muted?new Color(.18f,.20f,.11f,1):inset?new Color(.003f,.045f,.023f,1):new Color(.005f,.16f,.095f,1);
            Color top=gold||fill?new Color(1,.88f,.25f):cream?new Color(1,.975f,.86f):header?new Color(.035f,.29f,.18f):finish==Finish.Muted?new Color(.27f,.29f,.12f,1):inset?new Color(.01f,.10f,.055f,1):new Color(.012f,.34f,.21f,1);
            if(playerTheme){
                bottom=fill?new Color(.23f,.65f,0):gold?new Color(.95f,.65f,0):new Color(.01f,.045f,.09f,1);
                top=fill?new Color(.65f,1,.12f):gold?new Color(1,.97f,.25f):new Color(.035f,.22f,.36f,1);
                if(inset){bottom=new Color(.015f,.055f,.09f);top=new Color(.035f,.12f,.17f);}
            }
            Layer(vh,r,Mathf.Max(1,radius-1.4f),bottom,top);
            if(gold||fill)Layer(vh,new Rect(r.x+2,r.y+r.height*.55f,r.width-4,r.height*.4f),Mathf.Max(1,radius-3),new Color(1,1,1,.03f),new Color(1,1,.8f,.22f));
            if(preview)SplitPreview(vh,solidEnd);
        }
        // Split the same bar mesh at the current value: no second cap or border at the join.
        static void SplitPreview(VertexHelper vh,float edge)
        {
            var triangles=new List<UIVertex>();vh.GetUIVertexStream(triangles);vh.Clear();
            for(int i=0;i<triangles.Count;i+=3){
                Emit(false);Emit(true);
                void Emit(bool future){
                    var polygon=new List<UIVertex>(4);
                    for(int j=0;j<3;j++){
                        var a=triangles[i+j];var b=triangles[i+(j+1)%3];
                        bool insideA=future?a.position.x>=edge:a.position.x<=edge;
                        bool insideB=future?b.position.x>=edge:b.position.x<=edge;
                        if(insideA)polygon.Add(a);
                        if(insideA!=insideB){float t=(edge-a.position.x)/(b.position.x-a.position.x);var cut=a;cut.position=Vector3.Lerp(a.position,b.position,t);cut.color=Color.Lerp(a.color,b.color,t);cut.uv0=Vector4.Lerp(a.uv0,b.uv0,t);polygon.Add(cut);}
                    }
                    int start=vh.currentVertCount;
                    foreach(var vertex in polygon){var v=vertex;if(future){var c=v.color;c.a=(byte)(c.a*.42f);v.color=c;}vh.AddVert(v);}
                    for(int n=1;n+1<polygon.Count;n++)vh.AddTriangle(start,start+n,start+n+1);
                }
            }
        }
        void Dot(VertexHelper vh,Vector2 centre,float radius,Color tint)
        {
            int n=vh.currentVertCount;vh.AddVert(centre,tint*color,Vector2.zero);
            for(int i=0;i<8;i++){float angle=i*Mathf.PI/4;vh.AddVert(centre+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,tint*color,Vector2.zero);}
            for(int i=0;i<8;i++)vh.AddTriangle(n,n+1+i,n+1+(i+1)%8);
        }
        void Ring(VertexHelper vh,Vector2 centre,float radius,float thickness,Color tint)
        {
            for(int i=0;i<64;i++){
                float a=i*Mathf.PI/32,b=(i+1)*Mathf.PI/32;int n=vh.currentVertCount;
                var u=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var v=new Vector2(Mathf.Cos(b),Mathf.Sin(b));
                vh.AddVert(centre+u*radius,tint*color,Vector2.zero);vh.AddVert(centre+v*radius,tint*color,Vector2.zero);
                vh.AddVert(centre+v*(radius-thickness),tint*color,Vector2.zero);vh.AddVert(centre+u*(radius-thickness),tint*color,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
        }
        static Rect Inset(Rect r,float p)=>new Rect(r.x+p,r.y+p,Mathf.Max(0,r.width-p*2),Mathf.Max(0,r.height-p*2));
        void Layer(VertexHelper vh,Rect r,float radius,Color bottom,Color top)
        {
            if(r.width<=0||r.height<=0)return;radius=Mathf.Clamp(radius,0,Mathf.Min(r.width,r.height)*.5f);
            int start=vh.currentVertCount;Add(r.center,Color.Lerp(bottom,top,.5f));
            for(int corner=0;corner<4;corner++)for(int step=0;step<=8;step++){
                float a=(corner*90+step*90f/8)*Mathf.Deg2Rad;
                var p=new Vector2((corner==0||corner==3?r.xMax-radius:r.xMin+radius)+Mathf.Cos(a)*radius,(corner<2?r.yMax-radius:r.yMin+radius)+Mathf.Sin(a)*radius);
                Add(p,Color.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,p.y)));
            }
            for(int i=0;i<36;i++)vh.AddTriangle(start,start+1+i,start+1+(i+1)%36);
            void Add(Vector2 p,Color c){c*=color;vh.AddVert(p,c,Vector2.zero);}
        }
    }
}
