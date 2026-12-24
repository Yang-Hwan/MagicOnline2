using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Prack.BackSys.GameData;

namespace Assets.Scripts.Sight.Surface.Consist
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SeriesGraphic : MaskableGraphic
    {
        public enum Skin { Background, Row, Panel, Blue, Gold, Selected, Inset, Active, Felt, Grip, Check,
            Back, More, Clock, Trend, Close, Sort, Down, Up, Next, Prev, People, Vote, Target, Flag, Lock, Block, Pencil, Trash, Medal, Step }
        public Skin Style;
        public int Grade;
        [System.NonSerialized] public UserMissionReplay Shot;
        public RectTransform[] Balls;
        public SeriesCover Cover;
        float started=-1;
        public void Play(){started=Time.unscaledTime;}
        void Update(){
            if(started<0||Shot==null)return;
            int frame=(int)((Time.unscaledTime-started)/Shot.Step);
            if(frame>Shot.Score+1/Shot.Step){started=-1;frame=0;}
            PositionBalls(Mathf.Min(frame,Shot.Motion.GetLength(0)-1));
        }
        Vector2 Point(float x,float y){
            var r=rectTransform.rect;
            return new Vector2(Mathf.Lerp(r.xMin+52,r.xMax-52,x),Mathf.Lerp(r.yMax-52,r.yMin+52,y));
        }
        public void PositionBalls(int frame){
            for(int i=0;i<Balls.Length;i++){
                if(frame==0)Balls[i].anchoredPosition=Point(Cover.Layout[2*i],Cover.Layout[2*i+1]);
                else{
                    var b=Shot.Motion[frame,i];
                    Balls[i].anchoredPosition=Point((b.x+1.304f)/2.606f,(.473f-b.z)/1.265f);
                }
            }
        }
        static Color Ink(byte r,byte g,byte b)=>new Color32(r,g,b,255);
        static readonly Color[] Metals={Ink(107,163,190),Ink(246,144,79),Ink(216,236,255),
            Ink(255,181,23),Ink(34,214,255),Ink(255,203,44)};
        protected override void OnPopulateMesh(VertexHelper m){
            m.Clear();var r=rectTransform.rect;
            var gold=Ink(255,217,53);var deep=Ink(5,16,31);
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color top,Color bottom){
                int i=m.currentVertCount;
                m.AddVert(a,top,Vector2.zero);m.AddVert(b,top,Vector2.zero);
                m.AddVert(c,bottom,Vector2.zero);m.AddVert(d,bottom,Vector2.zero);
                m.AddTriangle(i,i+1,i+2);m.AddTriangle(i,i+2,i+3);
            }
            void Line(Vector2 a,Vector2 b,float w,Color col){
                Vector2 n=Vector2.Perpendicular(b-a).normalized*w*.5f;
                Quad(a+n,b+n,b-n,a-n,col,col);
            }
            void Face(float inset,Color top,Color bottom,float radius=14){
                float l=r.xMin+inset,h=r.yMax-inset,b=r.yMin+inset,t=r.xMax-inset;
                float d=Mathf.Max(0,radius-inset*.4f);
                if(Style!=Skin.Back&&Style!=Skin.Felt){
                    d=Mathf.Min(d,(h-b)*.5f);
                    Quad(new Vector2(l,h-d),new Vector2(t,h-d),new Vector2(t,b+d),new Vector2(l,b+d),
                        Color.Lerp(top,bottom,d/(h-b)),Color.Lerp(bottom,top,d/(h-b)));
                    float dx=d,dy=0;
                    for(int i=1;i<=5;i++){
                        float x=i==5?0:Mathf.Cos(i*Mathf.PI/10)*d,y=Mathf.Sin(i*Mathf.PI/10)*d;
                        void Strip(float edge,float sign,Color from,Color to){
                            float v=edge+sign*(d-dy),u=edge+sign*(d-y);
                            Quad(new Vector2(l+d-dx,v),new Vector2(t-d+dx,v),new Vector2(t-d+x,u),new Vector2(l+d-x,u),
                                Color.Lerp(from,to,(d-dy)/(h-b)),Color.Lerp(from,to,(d-y)/(h-b)));
                        }
                        Strip(h,-1,top,bottom);Strip(b,1,bottom,top);
                        dx=x;dy=y;
                    }
                    return;
                }
                Quad(new Vector2(l+d,h),new Vector2(t-d,h),new Vector2(t-d,b),new Vector2(l+d,b),top,bottom);
                Quad(new Vector2(l,h-d),new Vector2(l+d,h),new Vector2(l+d,b),new Vector2(l,b+d),top,bottom);
                Quad(new Vector2(t-d,h),new Vector2(t,h-d),new Vector2(t,b+d),new Vector2(t-d,b),top,bottom);
            }
            switch(Style){
                case Skin.Background:
                    Color dark=Ink(7,19,36),light=Ink(24,58,93),navy=Ink(10,24,43);
                    // A shared row of vertices avoids visible bands across wide displays.
                    for(int i=0;i<=12;i++){
                        float t=i/12f;
                        int n=m.currentVertCount;
                        m.AddVert(new Vector2(t*r.width,0),Color.Lerp(light,navy,t*1.5f),Vector2.zero);
                        m.AddVert(new Vector2(t*r.width,-r.height),dark,Vector2.zero);
                        if(i==0)continue;
                        m.AddTriangle(n-2,n,n+1);m.AddTriangle(n-2,n+1,n-1);
                    }
                    return;
                case Skin.Row:return; // The shared list panel draws the idle row. Dragging switches to Selected.
                case Skin.Panel:
                    Face(0,Ink(44,78,110),Ink(35,66,98));
                    Face(2,Ink(20,48,78),Ink(16,37,63));return;
                case Skin.Inset:Face(0,Ink(9,28,48),Ink(9,28,48));return;
                case Skin.Selected:
                    Face(0,gold,gold);Face(5,Ink(39,70,94),Ink(32,56,77));return;
                case Skin.Active:
                case Skin.Blue:
                    Face(0,Ink(66,112,149),Ink(47,87,124));
                    var blue=Style==Skin.Active?Ink(39,78,113):Ink(24,55,85);
                    Face(2,blue,blue);return;
                case Skin.Gold:
                    Face(0,Ink(255,248,157),Ink(216,133,13));
                    Face(3,Ink(255,237,124),Ink(255,196,34));return;
                case Skin.Back:
                    Face(0,Color.white,IceBlue,21);Face(3,deep,deep,21);Face(7,Ink(255,234,89),gold,21);break;
                case Skin.Felt:
                    Face(0,Ink(72,105,128),Ink(72,105,128),18);Face(5,deep,deep);
                    Face(13,Ink(10,82,117),Ink(10,82,117),10);Face(27,deep,deep,7);
                    Color cloth=Grade==1?Ink(38,137,127):Grade==2?Ink(54,113,175):Ink(33,126,157);
                    Face(32,cloth,cloth,5);
                    for(int i=1;i<8;i++){
                        float x=r.width*i/8;
                        Line(new Vector2(x-3,-20),new Vector2(x+3,-20),6,IceBlue);
                        Line(new Vector2(x-3,20-r.height),new Vector2(x+3,20-r.height),6,IceBlue);
                    }
                    if(Cover?.Route==null)return;
                    var route=Cover.Route;
                    for(int i=2;i+1<route.Length;i+=2){
                        var a=Point(route[i-2],route[i-1]);var b=Point(route[i],route[i+1]);
                        float length=(b-a).magnitude;
                        for(float t=0;t<length;t+=21)
                            Line(Vector2.Lerp(a,b,t/length),Vector2.Lerp(a,b,(t+12)/length),4.5f,new Color(1,1,1,.8f));
                    }
                    return;
            }
            // Glyphs use a 32-unit grid so hit areas need not match their visual size.
            float unit=Mathf.Min(r.width,r.height)/32f;
            Vector2 P(float x,float y)=>r.center+new Vector2(x-16,16-y)*unit;
            void Stroke(float x,float y,float u,float v,float width=2.4f)=>Line(P(x,y),P(u,v),width*unit,color);
            void Circle(float x,float y,float radius,Color c,float ring=0){
                var center=P(x,y);var last=center+Vector2.right*radius*unit;
                for(int i=1;i<=24;i++){
                    float angle=i*Mathf.PI/12;
                    var next=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius*unit;
                    if(ring>0)Line(last,next,ring*unit,c);
                    else Quad(center,last,next,center,c,c);
                    last=next;
                }
            }
            switch(Style){
                case Skin.Back:
                    Quad(P(6,16),P(16,7),P(16,25),P(6,16),deep,deep);
                    Line(P(14,16),P(25,16),5*unit,deep);return;
                case Skin.Step:Circle(16,16,14,color,Grade==1?0:1.4f);return;
                case Skin.Grip:
                    for(int i=0;i<3;i++)for(int j=0;j<2;j++)Circle(12+j*8,8+i*8,2,color);return;
                case Skin.More:
                    for(int i=0;i<3;i++)Circle(5+i*11,16,2.4f,color);return;
                case Skin.Check:Stroke(4,16,13,24,3);Stroke(11,24,28,7,3);return;
                case Skin.Down:Stroke(5,11,16,21);Stroke(15,21,27,11);return;
                case Skin.Up:Stroke(5,21,16,11);Stroke(15,11,27,21);return;
                case Skin.Next:Stroke(11,5,22,16);Stroke(22,15,11,27);return;
                case Skin.Prev:Stroke(21,5,10,16);Stroke(10,15,21,27);return;
                case Skin.Close:Stroke(6,6,26,26);Stroke(6,26,26,6);return;
                case Skin.Clock:Circle(16,16,12,color,2);Stroke(16,8,16,17);Stroke(16,16,22,20);return;
                case Skin.Trend:
                    Stroke(3,25,13,14);Stroke(12,14,18,19);Stroke(17,19,28,6);
                    Stroke(19,7,28,7);Stroke(27,6,27,15);return;
                case Skin.Sort:
                    Stroke(2,7,19,7);Stroke(2,15,15,15);Stroke(2,23,11,23);
                    Stroke(24,6,24,26);Stroke(18,20,24,26);Stroke(24,26,30,20);return;
                case Skin.Lock:
                    Circle(16,11,6,color,2);Stroke(7,15,25,15);Stroke(7,28,25,28);
                    Stroke(8,15,8,28);Stroke(24,15,24,28);Stroke(16,20,16,24);return;
                case Skin.Block:Circle(16,16,12,color,2.3f);Stroke(7,7,25,25);return;
                case Skin.Pencil:Stroke(6,23,23,6,6);Stroke(24,5,27,2,6);Stroke(6,23,3,27,3);return;
                case Skin.Trash:
                    Stroke(4,8,28,8);Stroke(11,4,21,4);Stroke(8,9,10,28);Stroke(24,9,22,28);
                    Stroke(10,27,22,27);Stroke(14,12,14,23,1.6f);Stroke(18,12,18,23,1.6f);return;
                case Skin.People:
                    Circle(12,10,5,color,2);Circle(23,10,4,color,2);
                    Stroke(2,27,5,20);Stroke(5,20,12,18);Stroke(12,18,19,20);Stroke(19,20,22,27);
                    Stroke(22,18,27,20);Stroke(27,20,30,26);return;
                case Skin.Vote:
                    Stroke(3,14,3,27);Stroke(3,26,24,26);Stroke(8,14,8,26);Stroke(2,14,9,14);
                    Stroke(8,14,16,3);Stroke(15,4,19,5);Stroke(18,5,18,13);
                    Stroke(17,12,28,12);Stroke(27,12,24,26);return;
                case Skin.Flag:
                    Stroke(6,4,6,29);Stroke(6,5,15,5);Stroke(15,5,20,9);Stroke(19,9,27,9);
                    Stroke(26,9,26,20);Stroke(26,19,19,19);Stroke(20,19,15,15);Stroke(16,15,6,15);return;
                case Skin.Target:
                    Circle(15,17,12,color,2);Circle(15,17,6,color,2);
                    Stroke(14,18,29,3);Stroke(28,3,28,10);Stroke(22,4,29,4);return;
                case Skin.Medal:
                    Color metal=Metals[Mathf.Clamp(Grade,0,5)];
                    Color core=Grade==5?Ink(123,68,209):Grade==4?Ink(6,116,192):Color.Lerp(deep,metal,.44f);
                    void Badge(float scale,Color tint){
                        Vector2 V(float x,float y)=>Vector2.Lerp(r.center,P(x,y),scale);
                        Quad(V(4,8),V(16,2),V(28,8),V(16,30),tint,tint);
                        Quad(V(4,8),V(16,30),V(4,19),V(4,8),tint,tint);
                        Quad(V(28,8),V(28,19),V(16,30),V(28,8),tint,tint);
                    }
                    if(Grade>=3)for(int i=0;i<2;i++){
                        int y=9+i*6;
                        Quad(P(0,y),P(32,y),P(23,y+6),P(9,y+6),metal,deep);
                    }
                    Badge(1,metal);Badge(.83f,deep);Badge(.69f,core);
                    if(Grade>=4){
                        Quad(P(9,12),P(16,9),P(23,12),P(16,22),Color.white,metal);
                        Quad(P(9,12),P(23,12),P(16,22),P(16,22),IceBlue,Color.white);
                    }else{
                        Vector2 Star(int i){
                            float a=i*Mathf.PI/5;return P(16,15)+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*(i%2==0?7:3.8f)*unit;
                        }
                        for(int i=0;i<10;i++)Quad(P(16,15),Star(i),Star(i+1),P(16,15),Color.white,Color.white);
                    }
                    return;
            }
        }
        static readonly Color IceBlue=Ink(181,220,251);
    }
}
