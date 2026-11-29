using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    // Native vector artwork: outlines, circular handles and halftone stay crisp at any canvas scale.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsGraphic : MaskableGraphic
    {
        public enum Shape { Panel, Brush, Capsule, Thumb, Music, Impact, Cursor, Speaker, Gear }
        public Shape Kind;
        static readonly Color Ink=new Color(.035f,.035f,.04f), Yellow=new Color(1,.9f,0);
        VertexHelper mesh;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();mesh=vh;var r=rectTransform.rect;
            if(Kind==Shape.Panel){
                Card(new Rect(r.x+9,r.y-10,r.width,r.height),Yellow,30);
                Card(r,Color.white,30);Card(Inset(r,5),Ink,27);Card(Inset(r,11),new Color(.15f,.15f,.15f),23);Card(Inset(r,13),Ink,22);
                for(int side=0;side<2;side++)for(int x=0;x<13;x++)for(int y=0;y<11;y++){
                    float radius=2.8f*(1-x/16f)*(1-y/14f);
                    Circle(new Vector2(side==0?r.x+20+x*9:r.xMax-20-x*9,r.y+20+y*9),radius,new Color(1,1,1,.11f));
                    Circle(new Vector2(side==0?r.x+20+x*9:r.xMax-20-x*9,r.yMax-20-y*9),radius,new Color(1,1,1,.11f));
                }return;
            }
            if(Kind==Shape.Capsule){Capsule(r,color);return;}
            if(Kind==Shape.Thumb){Circle(r.center+new Vector2(2,-2),r.width*.5f,Yellow);Circle(r.center,r.width*.48f,Color.black);Circle(r.center,r.width*.37f,Color.white);Circle(r.center+new Vector2(-3,4),r.width*.26f,new Color(.96f,.96f,.96f));return;}
            if(Kind==Shape.Brush){
                for(int i=0;i<9;i++){
                    float yy=r.y+i*r.height/9;float left=(i*17%11),right=(i*13%29);
                    Poly(color,new Vector2(r.x+left,yy),new Vector2(r.xMax-right,yy+2),new Vector2(r.xMax-right-18,yy+r.height/9+2),new Vector2(r.x+left-6,yy+r.height/9));
                }return;
            }
            Vector2 P(float x,float y)=>new Vector2(r.x+x*r.width,r.y+y*r.height);
            void L(float x,float y,float xx,float yy,float width=5)=>Line(P(x,y),P(xx,yy),width,color);
            if(Kind==Shape.Music){L(.4f,.25f,.4f,.82f,7);L(.4f,.82f,.86f,.93f,8);L(.86f,.93f,.86f,.36f,7);Circle(P(.27f,.25f),r.width*.15f,color);Circle(P(.73f,.36f),r.width*.15f,color);}
            if(Kind==Shape.Impact){
                Poly(Yellow,P(.5f,.55f),P(.65f,1),P(.72f,.72f),P(1,.9f),P(.87f,.62f),P(1,.55f),P(.7f,.38f));
                Circle(P(.4f,.4f),r.width*.35f,Color.black);Circle(P(.4f,.4f),r.width*.30f,color);Circle(P(.4f,.4f),r.width*.25f,Ink);Circle(P(.4f,.4f),r.width*.22f,color);Circle(P(.33f,.51f),r.width*.06f,Ink);
            }
            if(Kind==Shape.Cursor){Poly(Color.black,P(.09f,.95f),P(.88f,.49f),P(.61f,.38f),P(.82f,.08f),P(.6f,0),P(.4f,.29f),P(.16f,.1f));Poly(color,P(.16f,.83f),P(.73f,.5f),P(.52f,.43f),P(.71f,.13f),P(.62f,.09f),P(.42f,.41f),P(.22f,.22f));Line(P(.69f,.86f),P(.82f,1),4,Yellow);}
            if(Kind==Shape.Speaker){Poly(color,P(.08f,.36f),P(.3f,.36f),P(.57f,.12f),P(.57f,.88f),P(.3f,.64f),P(.08f,.64f));Arc(P(.51f,.5f),r.width*.25f,-55,55,4,Yellow);Arc(P(.51f,.5f),r.width*.44f,-55,55,4,Yellow);}
            if(Kind==Shape.Gear){
                var points=new Vector2[48];for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;float radius=r.width*(i%6<3?.48f:.37f);points[i]=r.center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;}
                Poly(color,points);Circle(r.center,r.width*.31f,Ink);Circle(r.center,r.width*.19f,color);Circle(r.center,r.width*.12f,Ink);
            }
        }
        static Rect Inset(Rect r,float n)=>new Rect(r.x+n,r.y+n,r.width-2*n,r.height-2*n);
        void Card(Rect r,Color c,float cut)=>Poly(c,new Vector2(r.x+cut,r.y),new Vector2(r.xMax-cut,r.y),new Vector2(r.xMax,r.y+cut),new Vector2(r.xMax,r.yMax-cut),new Vector2(r.xMax-cut,r.yMax),new Vector2(r.x+cut,r.yMax),new Vector2(r.x,r.yMax-cut),new Vector2(r.x,r.y+cut));
        void Capsule(Rect r,Color c){
            if(r.width<=0||r.height<=0)return;
            float rad=Mathf.Min(r.width,r.height)*.5f;var pts=new Vector2[34];
            for(int i=0;i<=16;i++){float a=(-90+i*180f/16)*Mathf.Deg2Rad;pts[i]=new Vector2(r.xMax-rad,r.center.y)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*rad;
                a=(90+i*180f/16)*Mathf.Deg2Rad;pts[17+i]=new Vector2(r.x+rad,r.center.y)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*rad;}Poly(c,pts);
        }
        void Circle(Vector2 centre,float radius,Color c){var pts=new Vector2[40];for(int i=0;i<40;i++){float a=i*Mathf.PI*2/40;pts[i]=centre+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;}Poly(c,pts);}
        void Arc(Vector2 centre,float radius,float from,float to,float width,Color c){Vector2 last=centre+new Vector2(Mathf.Cos(from*Mathf.Deg2Rad),Mathf.Sin(from*Mathf.Deg2Rad))*radius;for(int i=1;i<=16;i++){float a=Mathf.Lerp(from,to,i/16f)*Mathf.Deg2Rad;var next=centre+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;Line(last,next,width,c);last=next;}}
        void Line(Vector2 a,Vector2 b,float width,Color c){var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;Poly(c,a+n,b+n,b-n,a-n);}
        void Poly(Color c,params Vector2[] pts){int start=mesh.currentVertCount;Vector2 mid=Vector2.zero;foreach(var p in pts)mid+=p;mid/=pts.Length;mesh.AddVert(mid,c,Vector2.zero);foreach(var p in pts)mesh.AddVert(p,c,Vector2.zero);for(int i=0;i<pts.Length;i++)mesh.AddTriangle(start,start+1+i,start+1+(i+1)%pts.Length);}
    }
}
