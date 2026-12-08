using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Resolution-independent, restrained metal trim shared by all in-match popups.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MatchMenuGraphic : MaskableGraphic
    {
        public enum Style { Panel, Row, Danger, Handle, Cue, Flag, Notice }
        public Style Kind;
        VertexHelper mesh;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh=vh; var r=rectTransform.rect;
            if(Kind==Style.Notice){
                Rounded(r,r.height*.5f,new Color(.025f,.04f,.065f,.94f),new Color(.045f,.075f,.105f,.94f));return;
            }
            if(Kind==Style.Cue){
                Line(new Vector2(r.xMin,r.center.y),new Vector2(r.xMax,r.center.y),5,new Color(.82f,.65f,.37f));
                Line(new Vector2(r.xMin,r.center.y),new Vector2(r.xMin+r.width*.31f,r.center.y),9,new Color(.28f,.14f,.06f));
                Line(new Vector2(r.xMin,r.center.y+2),new Vector2(r.xMax,r.center.y+1),1,new Color(.99f,.89f,.65f));return;
            }
            if(Kind==Style.Flag){
                Vector2 P(float x,float y)=>new Vector2(r.x+x*r.width,r.y+y*r.height);
                Line(P(.23f,.08f),P(.35f,.93f),4,new Color(.7f,.72f,.72f));
                Polygon(new Color(.89f,.9f,.87f),P(.34f,.85f),P(.63f,.78f),P(.91f,.83f),P(.85f,.43f),P(.57f,.4f),P(.29f,.48f));return;
            }
            bool handle=Kind==Style.Handle, danger=Kind==Style.Danger;
            float radius=handle?r.height*.5f:Mathf.Min(23,r.height*.25f);
            Rounded(r,radius,handle?new Color(.76f,.76f,.73f):new Color(.39f,.34f,.24f),handle?Color.white:new Color(.53f,.47f,.34f));
            r=new Rect(r.x+1,r.y+1,r.width-2,r.height-2);
            Rounded(r,Mathf.Max(0,radius-1),handle?new Color(.4f,.41f,.41f):danger?new Color(.12f,.035f,.05f):new Color(.025f,.042f,.055f),
                handle?new Color(.86f,.86f,.82f):danger?new Color(.30f,.085f,.12f):Kind==Style.Panel?new Color(.055f,.085f,.105f):new Color(.095f,.145f,.185f));
        }
        void Line(Vector2 a,Vector2 b,float width,Color c){var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;Polygon(c,a+n,b+n,b-n,a-n);}
        void Polygon(Color c,params Vector2[] points){int start=mesh.currentVertCount;foreach(var p in points)mesh.AddVert(p,c*color,Vector2.zero);for(int i=1;i+1<points.Length;i++)mesh.AddTriangle(start,start+i,start+i+1);}
        void Rounded(Rect r,float radius,Color bottom,Color top)
        {
            if(r.width<=0||r.height<=0)return;
            // Vertical scrollbar handles are much taller than they are wide.
            // Keep corner arcs inside both dimensions, including the inset border.
            radius=Mathf.Clamp(radius,0,Mathf.Min(r.width,r.height)*.5f);
            int start=mesh.currentVertCount;mesh.AddVert(r.center,Color.Lerp(bottom,top,.5f)*color,Vector2.zero);
            for(int corner=0;corner<4;corner++)for(int step=0;step<=8;step++){
                float a=(corner*90+step*90f/8)*Mathf.Deg2Rad;
                var p=new Vector2((corner==0||corner==3?r.xMax-radius:r.xMin+radius)+Mathf.Cos(a)*radius,(corner<2?r.yMax-radius:r.yMin+radius)+Mathf.Sin(a)*radius);
                mesh.AddVert(p,Color.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,p.y))*color,Vector2.zero);
            }
            for(int i=0;i<36;i++)mesh.AddTriangle(start,start+i+1,start+(i+1)%36+1);
        }
    }
}
