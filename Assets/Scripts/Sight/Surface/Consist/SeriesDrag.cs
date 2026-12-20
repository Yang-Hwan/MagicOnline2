using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed class SeriesDrag : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        public ScrollRect Scroll;
        public RectTransform Row;
        public int Index,Count;
        public float Pitch;
        public System.Action<int,int> Drop;
        int target;
        float grab;
        PointerEventData pointer;
        RectTransform line;
        public void OnBeginDrag(PointerEventData e){
            if(pointer!=null)return;
            Scroll.StopMovement();pointer=e;target=Index;
            grab=Local(e,Scroll.content)-Index*Pitch;
            Row.SetAsLastSibling();
            var g=Row.GetComponent<SeriesGraphic>();g.Style=SeriesGraphic.Skin.Selected;g.SetVerticesDirty();
            line=new GameObject("Insertion",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            line.SetParent(Scroll.content,false);line.anchorMin=line.anchorMax=line.pivot=new Vector2(0,1);
            line.sizeDelta=new Vector2(Row.rect.width,5);
            var image=line.GetComponent<Image>();image.color=Color.yellow;image.raycastTarget=false;
            Move();
        }
        static float Local(PointerEventData e,RectTransform r){
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r,e.position,e.pressEventCamera,out var pos);
            return -pos.y;
        }
        public void OnDrag(PointerEventData e){if(pointer==e)Move();}
        void Update(){
            if(pointer==null)return;
            float y=Local(pointer,Scroll.viewport);
            float speed=Mathf.Clamp((y-Scroll.viewport.rect.height+58)/58,0,1)-Mathf.Clamp((58-y)/58,0,1);
            if(speed==0)return;
            Scroll.content.anchoredPosition=Vector2.up*Mathf.Clamp(Scroll.content.anchoredPosition.y+speed*Time.unscaledDeltaTime*600,0,Mathf.Max(0,Scroll.content.rect.height-Scroll.viewport.rect.height));
            Move();
        }
        void Move(){
            float y=Mathf.Clamp(Local(pointer,Scroll.content)-grab,0,(Count-1)*Pitch);
            target=Mathf.RoundToInt(y/Pitch);
            Row.anchoredPosition=new Vector2(0,-y);
            line.anchoredPosition=new Vector2(0,-(target+(target>Index?1:0))*Pitch+6);
        }
        public void OnEndDrag(PointerEventData e){
            if(pointer!=e)return;
            pointer=null;Destroy(line.gameObject);
            Drop(Index,target);
        }
    }
}
