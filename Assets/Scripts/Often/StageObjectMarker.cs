using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // Sample the approved artwork along its silhouette, keeping the table visible outside it.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StageObjectMarker : MaskableGraphic
    {
        public int Index;
        static Texture2D atlas;
        public override Texture mainTexture => atlas ? atlas : (atlas=Resources.Load<Texture2D>("Gameplay/ActionButtons/StageGuideConcept"));
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float x=Index==0?235:569, y=740, w=Index==0?211:218,h=75;
            var r=rectTransform.rect;
            Vector2 Map(Vector2 p)=>new Vector2(r.xMin+p.x/w*r.width,r.yMax-p.y/104*r.height);
            void Vertex(Vector2 p){vh.AddVert(Map(p),color,new Vector2((x+p.x)/1536f,1-(y+p.y)/1024f));}
            Vertex(new Vector2(w/2,h/2));
            int count=0;
            for(int corner=0;corner<4;corner++)for(int s=0;s<=8;s++){
                float a=(corner*90+s*90f/8)*Mathf.Deg2Rad;
                var c=new Vector2(corner==0||corner==3?w-20:20,corner<2?h-20:20);
                Vertex(c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*20);count++;
            }
            for(int i=0;i<count;i++)vh.AddTriangle(0,1+i,1+(i+1)%count);
            int n=vh.currentVertCount;
            Vertex(new Vector2(w/2-23,h-3));Vertex(new Vector2(w/2,103));Vertex(new Vector2(w/2+23,h-3));vh.AddTriangle(n,n+1,n+2);
        }
    }
}
