using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Prack.BackSys.GameData;

namespace Assets.Scripts.Sight.Surface.Consist
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SeriesGraphic : MaskableGraphic
    {
        public enum Skin { Panel, Blue, Gold, Selected, Felt, Grip, Check }
        public Skin Style;
        public UserMissionReplay Shot;
        public RectTransform[] Balls;
        float started=-1;
        public void Play(){started=Time.unscaledTime;}
        void Update(){
            if(started<0||Shot==null)return;
            int frame=(int)((Time.unscaledTime-started)/Shot.Step);
            if(frame>Shot.Score+1/Shot.Step){started=-1;frame=0;}
            PositionBalls(Mathf.Min(frame,Shot.Motion.GetLength(0)-1));
        }
        Vector2 Point(int f,int j){
            var r=rectTransform.rect;
            var b=Shot.Motion[f,j];
            return new Vector2(Mathf.Lerp(r.xMin+18,r.xMax-18,(b.x+1.304f)/2.606f),Mathf.Lerp(r.yMax-18,r.yMin+18,(.473f-b.z)/1.265f));
        }
        public void PositionBalls(int frame){
            for(int i=0;i<Balls.Length;i++)Balls[i].anchoredPosition=Point(frame,i);
        }
        protected override void OnPopulateMesh(VertexHelper m){
            m.Clear();var r=rectTransform.rect;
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
            void Face(float inset,Color top,Color bottom){
                float l=r.xMin+inset,h=r.yMax-inset,b=r.yMin+inset,t=r.xMax-inset;
                float d=Mathf.Min(14,(h-b)*.2f);
                Quad(new Vector2(l+d,h),new Vector2(t-d,h),new Vector2(t-d,b),new Vector2(l+d,b),top,bottom);
                Quad(new Vector2(l,h-d),new Vector2(l+d,h),new Vector2(l+d,b),new Vector2(l,b+d),top,bottom);
                Quad(new Vector2(t-d,h),new Vector2(t,h-d),new Vector2(t,b+d),new Vector2(t-d,b),top,bottom);
            }
            if(Style==Skin.Check){
                Line(r.center+new Vector2(-12,1),r.center+new Vector2(-4,-8),6,color);
                Line(r.center+new Vector2(-6,-8),r.center+new Vector2(13,11),6,color);return;
            }
            if(Style==Skin.Grip){
                for(int i=-1;i<2;i++)for(int j=-1;j<=1;j+=2){
                    var p=r.center+new Vector2(j*7,i*14);
                    Line(p-Vector2.right*4,p+Vector2.right*4,8,color);
                }
                return;
            }
            bool gold=Style==Skin.Gold,selected=Style==Skin.Selected,blue=Style==Skin.Blue;
            Color edge=gold||selected?new Color(1,.84f,.05f):new Color(.22f,.73f,1);
            Face(0,edge,edge*.72f+new Color(0,0,0,.28f));
            Face(selected?4:2,new Color(.08f,.21f,.36f),new Color(.008f,.04f,.11f));
            if(blue||gold){
                Face(4,gold?new Color(1,1,.53f):new Color(.34f,.82f,1),gold?new Color(1,.58f,0):new Color(.02f,.23f,.64f));
                Face(7,gold?new Color(1,.92f,.03f):new Color(.04f,.55f,.98f),gold?new Color(1,.71f,0):new Color(.02f,.28f,.67f));
            }
            if(Style!=Skin.Felt)return;
            Face(7,new Color(.018f,.22f,.24f),new Color(.08f,.65f,.61f));
            Face(12,new Color(.018f,.52f,.46f),new Color(.006f,.24f,.26f));
            if(Shot==null)return;
            Vector2 last=Point(0,Shot.Cue);
            foreach(int f in Shot.Frames){
                var next=Point(f,Shot.Cue);float length=(next-last).magnitude;
                for(float i=0;i<length;i+=14)
                    Line(Vector2.Lerp(last,next,i/length),Vector2.Lerp(last,next,(i+8)/length),3,new Color(1,1,1,.87f));
                last=next;
            }
        }
    }
}
