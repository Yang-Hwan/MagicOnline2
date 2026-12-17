using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Sight.Surface.Consist
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlayerHeaderProgress : MaskableGraphic
    {
        public bool SlantedStart;

        // The main header's badge slopes 9 units across the 20-unit track.
        // Keep the round tip clear of that edge even on the first increment.
        public void SetHeaderProgress(float fraction)
        {
            const float trackWidth=290f;
            float width=fraction>0 ? Mathf.Clamp(trackWidth*fraction,23f,trackWidth) : 0;
            rectTransform.sizeDelta=new Vector2(width,20);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;if(r.width<=0)return;
            float radius=Mathf.Min(r.height/2,r.width/2);
            const int rows=24;
            for(int i=0;i<=rows;i++){
                float t=i/(float)rows,y=r.yMin+r.height*t;
                float d=Mathf.Max(0,Mathf.Abs(y-r.center.y)-(r.height/2-radius));
                float inset=radius-Mathf.Sqrt(Mathf.Max(0,radius*radius-d*d));
                var c=Color.Lerp(new Color(.68f,1,0),new Color(1,.94f,.05f),t);
                c=Color.Lerp(c,new Color(1,1,.85f),Mathf.Exp(-Mathf.Pow((t-.83f)/.14f,2))*.8f);
                float left=SlantedStart ? t*9f : inset;
                vh.AddVert(new Vector2(r.xMin+left,y),c,Vector2.zero);vh.AddVert(new Vector2(r.xMax-inset,y),c,Vector2.zero);
                if(i>0){int n=i*2;vh.AddTriangle(n-2,n-1,n+1);vh.AddTriangle(n-2,n+1,n);}
            }
        }
    }
}
