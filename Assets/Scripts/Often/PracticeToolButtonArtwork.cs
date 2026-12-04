using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    public static class PracticeToolButtonArtwork
    {
        static readonly Sprite[] sprites=new Sprite[3];
        static readonly Material[] materials=new Material[3];
        static readonly int[] top={128,596,1065};
        public static readonly Vector2 Size=new Vector2(208,68);
        public static void Apply(Button button,int index)
        {
            var texture=Resources.Load<Texture2D>("Gameplay/PracticeTools/ButtonAtlas");
            if(!button||!texture||index<0||index>=3)return;
            if(!sprites[index])
            {
                float sx=texture.width/1040f,sy=texture.height/1513f;
                var cut=new Rect(30*sx,(1513-top[index]-339)*sy,980*sx,339*sy);
                sprites[index]=Sprite.Create(texture,cut,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                sprites[index].name="Practice tool "+index;
            }
            if(!materials[index])
            {
                materials[index]=new Material(Resources.Load<Shader>("Gameplay/PracticeTools/PracticeToolButton"));
                var cut=sprites[index].rect;
                materials[index].SetVector("_IconRect",new Vector4(cut.x/texture.width,cut.y/texture.height,cut.width/texture.width,cut.height/texture.height));
            }
            var image=button.GetComponent<Image>();
            image.sprite=sprites[index];image.overrideSprite=null;image.material=materials[index];
            image.color=Color.white;image.type=Image.Type.Simple;image.preserveAspect=false;image.raycastTarget=true;image.useSpriteMesh=false;
            button.targetGraphic=image;button.transition=Selectable.Transition.ColorTint;
            var colors=button.colors;colors.normalColor=colors.highlightedColor=colors.selectedColor=Color.white;
            colors.pressedColor=new Color(.72f,.85f,.95f,1);colors.disabledColor=new Color(.52f,.58f,.64f,.72f);colors.fadeDuration=.08f;button.colors=colors;
            ((RectTransform)button.transform).sizeDelta=Size;
            var label=button.GetComponentInChildren<TMP_Text>(true);
            if(label)
            {
                label.enabled=true;label.raycastTarget=false;label.color=Color.white;label.fontStyle=FontStyles.Bold;
                label.alignment=TextAlignmentOptions.Center;label.enableAutoSizing=true;label.fontSizeMin=16;label.fontSizeMax=24;
                label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
                var rect=label.rectTransform;rect.anchorMin=new Vector2(.445f,.12f);rect.anchorMax=new Vector2(.96f,.88f);rect.offsetMin=rect.offsetMax=Vector2.zero;
            }
        }
        public static void Arrange(Button undo,Button save,Button placement)
        {
            var buttons=new[]{undo,save,placement};
            for(int i=0;i<buttons.Length;i++)
            {
                if(!buttons[i])continue;
                var rect=(RectTransform)buttons[i].transform;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);
                rect.anchoredPosition=new Vector2((i-1)*226,4);rect.sizeDelta=Size;
            }
        }
    }
}
