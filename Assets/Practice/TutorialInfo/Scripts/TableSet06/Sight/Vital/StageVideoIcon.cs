using UnityEngine;
using UnityEngine.UI;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    // Resolution-independent source mark, including Android builds without font symbols.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StageVideoIcon : MaskableGraphic
    {
        protected override void Awake(){base.Awake();raycastTarget=false;}
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;float radius=r.height*.23f;
            mesh.AddVert(r.center,new Color32(245,28,36,255),Vector2.zero);
            for(int corner=0;corner<4;corner++) {
                var center=new Vector2(corner==0||corner==3?r.xMax-radius:r.xMin+radius,corner<2?r.yMax-radius:r.yMin+radius);
                for(int i=0;i<6;i++) {
                    float a=(corner*90+i*18)*Mathf.Deg2Rad;
                    mesh.AddVert(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,new Color32(245,28,36,255),Vector2.zero);
                }
            }
            for(int i=0;i<24;i++)mesh.AddTriangle(0,i+1,(i+1)%24+1);
            int start=mesh.currentVertCount;
            mesh.AddVert(r.center+new Vector2(-r.width*.12f,-r.height*.26f),Color.white,Vector2.zero);
            mesh.AddVert(r.center+new Vector2(-r.width*.12f,r.height*.26f),Color.white,Vector2.zero);
            mesh.AddVert(r.center+new Vector2(r.width*.21f,0),Color.white,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2);
        }
    }
}
