using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // Local audio preference only; not a gameplay or network setting.
    public static class MusicChoiceControl
    {
        public static TMP_Dropdown BuildDropdown(RectTransform root,TMP_FontAsset font)
        {
            var go=TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.name="MusicDropdown";go.transform.SetParent(root,false);
            var rect=(RectTransform)go.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            go.GetComponent<Image>().color=new Color(.035f,.05f,.12f);
            var border=go.AddComponent<Outline>();border.effectColor=new Color(.55f,.62f,.9f);border.effectDistance=new Vector2(1.5f,-1.5f);
            var dropdown=go.GetComponent<TMP_Dropdown>();
            foreach(var text in go.GetComponentsInChildren<TMP_Text>(true)){
                text.font=font;text.fontSize=23;text.color=Color.white;text.raycastTarget=false;
            }
            dropdown.template.GetComponent<Image>().color=new Color(.045f,.065f,.15f);
            var item=dropdown.template.GetComponentInChildren<Toggle>(true);
            var colors=item.colors;colors.normalColor=new Color(.06f,.09f,.19f);colors.highlightedColor=colors.selectedColor=new Color(.19f,.23f,.4f);item.colors=colors;
            dropdown.template.sizeDelta=new Vector2(dropdown.template.sizeDelta.x,190);
            go.transform.Find("Arrow").gameObject.SetActive(false);
            var arrow=new GameObject("Chevron",typeof(RectTransform),typeof(TextMeshProUGUI));arrow.transform.SetParent(go.transform,false);
            var ar=(RectTransform)arrow.transform;ar.anchorMin=new Vector2(1,0);ar.anchorMax=Vector2.one;ar.pivot=new Vector2(1,.5f);ar.sizeDelta=new Vector2(42,0);ar.anchoredPosition=Vector2.zero;
            var label=arrow.GetComponent<TextMeshProUGUI>();label.font=font;label.text="▼";label.fontSize=20;label.alignment=TextAlignmentOptions.Center;label.color=Color.white;label.raycastTarget=false;
            dropdown.ClearOptions();dropdown.AddOptions(new System.Collections.Generic.List<string>(GameAudio.MusicTitles));
            dropdown.SetValueWithoutNotify(GameAudio.MusicSelection);dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(GameAudio.SelectMusic);
            return dropdown;
        }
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
