using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Often;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Shared passive notice: no icon, border, progress bar or dimming.
    public static class GameNoticeStyle
    {
        public static void Apply(TMP_Text text,string message,string emphasis=null)
        {
            text.richText=true;
            text.text=string.IsNullOrEmpty(emphasis)?message:message.Replace(emphasis,"<color=#F3CE78>"+emphasis+"</color>");
            PopupTextClarity.Apply(text);
            text.color=new Color(.96f,.97f,.98f);
            text.alignment=TextAlignmentOptions.Center;
            text.raycastTarget=false;
            text.textWrappingMode=TextWrappingModes.NoWrap;
            text.enableAutoSizing=true;
            text.fontSizeMax=text.fontSize; text.fontSizeMin=20;
        }
    }

    public class PopNoticeMsg : MonoBehaviour
    {
        [SerializeField] RectTransform rectTransform;
        [SerializeField] TextMeshProUGUI txtMsg;
        RectTransform notice;
        TMP_Text message;
        double expires;

        void Awake()
        {
            if(!rectTransform)rectTransform=(RectTransform)transform;
            if(!txtMsg)txtMsg=GetComponentInChildren<TextMeshProUGUI>(true);
            foreach(var graphic in GetComponentsInChildren<Graphic>(true))graphic.enabled=false;
        }
        public void NoticeView(NoticeHitBall kind)
        {
            // Keep foul scoring, but never restore the removed foul notification.
            if(kind==NoticeHitBall.Foul)return;
            string text;
            switch(kind)
            {
                case NoticeHitBall.Finish:
                    GameAudio.Play(SoundCue.FinishReady,.65f);
                    text="3쿠션으로 끝내기 매치입니다.";break;
                case NoticeHitBall.Survival:
                    text="초구는 후구 공격까지 기회가 주어집니다.";break;
                default:return;
            }
            if(!notice)
            {
                var obj=new GameObject("Game Notice",typeof(RectTransform),typeof(CanvasRenderer));
                obj.layer=gameObject.layer;obj.transform.SetParent(transform,false);
                notice=(RectTransform)obj.transform;
                var background=obj.AddComponent<MatchMenuGraphic>();
                background.Kind=MatchMenuGraphic.Style.Notice;background.raycastTarget=false;
                var label=new GameObject("Message",typeof(RectTransform),typeof(TextMeshProUGUI));
                label.layer=gameObject.layer;label.transform.SetParent(notice,false);
                message=label.GetComponent<TextMeshProUGUI>();
                message.font=txtMsg?txtMsg.font:Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
                message.fontSize=36;
                message.rectTransform.anchorMin=Vector2.zero;message.rectTransform.anchorMax=Vector2.one;
                message.rectTransform.offsetMin=new Vector2(32,8);message.rectTransform.offsetMax=new Vector2(-32,-8);
            }
            message.fontSize=36;
            GameNoticeStyle.Apply(message,text,kind==NoticeHitBall.Finish?"3쿠션":null);
            var canvas=GetComponentInParent<Canvas>().rootCanvas;
            var canvasRect=(RectTransform)canvas.transform;
            float maxWidth=Mathf.Min(1260,canvasRect.rect.width*.88f);
            notice.sizeDelta=new Vector2(Mathf.Min(maxWidth,message.GetPreferredValues(text,2000,100).x+88),82);
            rectTransform.anchoredPosition=Vector2.zero;
            // Halfway between the cloth's center and its upper edge.
            PlaceOnTable(notice, canvas, .75f, .65f);
            notice.gameObject.SetActive(true);
            // Repeated messages restart the timer rather than racing an earlier async close.
            expires=Time.unscaledTimeAsDouble+3;
        }

        internal static void PlaceOnTable(RectTransform notice, Canvas canvas, float clothHeight, float fallbackHeight)
        {
            var canvasRect=(RectTransform)canvas.transform;
            var position=new Vector2(canvasRect.rect.center.x,canvasRect.rect.yMin+canvasRect.rect.height*fallbackHeight);
            var cloth=GameObject.Find("Table/ClothSpace");var camera=Camera.main;
            if(cloth&&camera)
            {
                var bounds=new Bounds(cloth.transform.position,cloth.transform.lossyScale);
                var min=Vector2.one*float.MaxValue;var max=Vector2.one*float.MinValue;bool valid=true;
                var uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                {
                    var screen=camera.WorldToScreenPoint(new Vector3(bounds.center.x+x*bounds.extents.x,bounds.max.y,bounds.center.z+z*bounds.extents.z));
                    if(screen.z<=0){valid=false;continue;}
                    if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screen,uiCamera,out var point)){valid=false;continue;}
                    min=Vector2.Min(min,point);max=Vector2.Max(max,point);
                }
                if(valid)position=new Vector2((min.x+max.x)*.5f,Mathf.Lerp(min.y,max.y,clothHeight));
            }
            notice.position=canvasRect.TransformPoint(position);
        }
        void Update(){if(notice&&notice.gameObject.activeSelf&&Time.unscaledTimeAsDouble>=expires)notice.gameObject.SetActive(false);}
        void OnDisable(){if(notice)notice.gameObject.SetActive(false);expires=0;}
    }
}
