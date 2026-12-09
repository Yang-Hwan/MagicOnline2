using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    // Texture and hit halves rotate together; pressed tint preserves the PNG alpha.
    public sealed class CueFineDialGraphic : MaskableGraphic
    {
        Texture2D artwork;
        int pressed;
        public override Texture mainTexture {
            get {
                if(!artwork)artwork=Resources.Load<Texture2D>("Gameplay/CueFineDial");
                return artwork ? artwork : Texture2D.whiteTexture;
            }
        }
        public void SetPressed(int side){if(pressed==side)return;pressed=side;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var rect=rectTransform.rect;
            Half(vh,rect.xMin,rect.center.x,0,.5f,pressed<0);
            Half(vh,rect.center.x,rect.xMax,.5f,1,pressed>0);
        }
        void Half(VertexHelper v,float left,float right,float u0,float u1,bool down)
        {
            var rect=rectTransform.rect;Color tint=color;
            if(down){tint.r*=.55f;tint.g*=.55f;tint.b*=.55f;}
            int i=v.currentVertCount;
            v.AddVert(new Vector3(left,rect.yMin),tint,new Vector2(u0,0));
            v.AddVert(new Vector3(left,rect.yMax),tint,new Vector2(u0,1));
            v.AddVert(new Vector3(right,rect.yMax),tint,new Vector2(u1,1));
            v.AddVert(new Vector3(right,rect.yMin),tint,new Vector2(u1,0));
            v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);
        }
    }
}
