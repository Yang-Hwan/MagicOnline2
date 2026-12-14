using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    public static class ReplayActionButton
    {
        static readonly Sprite[] sprites=new Sprite[2];
        static readonly Material[] materials=new Material[2];
        public static void ApplyJump(Button button,bool selected)
        {
            var image=GameplayActionButton.Apply(button.gameObject,2);
            image.color=selected?new Color(.83f,1,1):Color.white;
            var chrome=button.transform.Find("Replay Chrome");if(chrome)chrome.gameObject.SetActive(false);
            var icon=button.transform.Find("Control Icon");if(icon)icon.gameObject.SetActive(false);
            foreach(var text in button.GetComponentsInChildren<TMPro.TMP_Text>(true))text.enabled=false;
            var caption=button.transform.Find("Jump Caption");
            if(!caption){
                var node=new GameObject("Jump Caption",typeof(RectTransform),typeof(Image));
                var rect=node.GetComponent<RectTransform>();rect.SetParent(button.transform,false);
                rect.anchorMin=new Vector2(.15f,.12f);rect.anchorMax=new Vector2(.85f,.38f);rect.offsetMin=rect.offsetMax=Vector2.zero;
                node.GetComponent<Image>().color=new Color(.025f,.07f,.11f);node.GetComponent<Image>().raycastTarget=false;
                var label=new GameObject("Label",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TextMeshProUGUI>();
                label.transform.SetParent(rect,false);label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
                label.font=Resources.Load<TMPro.TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");label.text="점프";label.fontSize=18;label.fontStyle=TMPro.FontStyles.Bold;label.alignment=TMPro.TextAlignmentOptions.Center;label.raycastTarget=false;
                caption=rect;
            }
            caption.GetComponentInChildren<TMPro.TMP_Text>(true).enabled=true;
        }
        public static void Apply(Button button,int index,bool selected)
        {
            if(!sprites[index]){
                var texture=Resources.Load<Texture2D>("Gameplay/ActionButtons/ReplayConceptAtlas");
                float sx=texture.width/1536f,sy=texture.height/1024f;
                var rect=new Rect((index==0?54:537)*sx,(1024-727)*sy,444*sx,460*sy);
                sprites[index]=Sprite.Create(texture,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                materials[index]=new Material(Resources.Load<Shader>("Gameplay/ActionButtons/RoundedIcon"));
                materials[index].SetVector("_IconRect",new Vector4(rect.x/texture.width,rect.y/texture.height,rect.width/texture.width,rect.height/texture.height));
            }
            var image=button.GetComponent<Image>();image.enabled=true;image.sprite=sprites[index];image.material=materials[index];
            image.type=Image.Type.Simple;image.preserveAspect=true;image.color=selected?new Color(.83f,1,1):Color.white;
            image.raycastTarget=true;button.targetGraphic=image;
            foreach(var text in button.GetComponentsInChildren<TMPro.TMP_Text>(true))text.enabled=false;
            var chrome=button.transform.Find("Replay Chrome");if(chrome)chrome.gameObject.SetActive(false);
            var icon=button.transform.Find("Control Icon");if(icon)icon.gameObject.SetActive(false);
            button.transition=Selectable.Transition.ColorTint;
            var colors=ColorBlock.defaultColorBlock;colors.highlightedColor=new Color(1,1,.92f);colors.pressedColor=new Color(.65f,.82f,.9f);button.colors=colors;
        }
    }
}
