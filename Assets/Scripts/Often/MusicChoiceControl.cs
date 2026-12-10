using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // Local audio preference only; not a gameplay or network setting.
    public static class MusicChoiceControl
    {
        public static void Build(RectTransform root, TMP_FontAsset font)
        {
            var background=root.gameObject.AddComponent<Image>();
            background.color=new Color(.06f,.09f,.12f,.96f);
            TMP_Text Label(string name,string value,float left,float right)
            {
                var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(root,false);
                var text=go.GetComponent<TextMeshProUGUI>();text.font=font;text.text=value;text.fontSize=24;
                text.alignment=TextAlignmentOptions.Center;text.color=new Color(1,.88f,.3f);text.raycastTarget=false;
                var rect=text.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(left,0);rect.offsetMax=new Vector2(-right,0);
                return text;
            }
            var title=Label("TrackName",GameAudio.MusicTitles[GameAudio.MusicSelection],52,52);
            void Arrow(string name,string glyph,bool next)
            {
                var go=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button));go.transform.SetParent(root,false);
                var rect=go.GetComponent<RectTransform>();rect.anchorMin=new Vector2(next?1:0,0);rect.anchorMax=new Vector2(next?1:0,1);
                rect.pivot=new Vector2(next?1:0,.5f);rect.sizeDelta=new Vector2(52,0);rect.anchoredPosition=Vector2.zero;
                var image=go.GetComponent<Image>();image.color=new Color(.18f,.23f,.28f);
                var label=Label(name+"Text",glyph,0,0);label.transform.SetParent(rect,false);
                go.GetComponent<Button>().onClick.AddListener(()=>{GameAudio.SelectMusic((GameAudio.MusicSelection+(next?1:GameAudio.MusicTitles.Length-1))%GameAudio.MusicTitles.Length);title.text=GameAudio.MusicTitles[GameAudio.MusicSelection];});
            }
            Arrow("PreviousTrack","‹",false);Arrow("NextTrack","›",true);
        }
    }
}
