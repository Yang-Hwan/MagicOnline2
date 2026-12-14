using UnityEngine;
using UnityEngine.UI;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
namespace Assets.Scripts.Often
{
    public static class StageRetryArt
    {
        static Sprite sprite;static Material material;
        public static void Apply(Button button)
        {
            if(!sprite){
                var tex=Resources.Load<Texture2D>("Gameplay/ActionButtons/StageGuideConcept");
                var rect=new Rect(1126*tex.width/1536f,(1024-970)*tex.height/1024f,253*tex.width/1536f,238*tex.height/1024f);
                sprite=Sprite.Create(tex,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                material=new Material(Resources.Load<Shader>("Gameplay/ActionButtons/RoundedIcon"));
                material.SetVector("_IconRect",new Vector4(rect.x/tex.width,rect.y/tex.height,rect.width/tex.width,rect.height/tex.height));
            }
            var old=button.GetComponent<StageGoldPanel>();if(old)old.enabled=false;
            var node=new GameObject("Retry Artwork",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            var rectTransform=node.GetComponent<RectTransform>();rectTransform.SetParent(button.transform,false);
            rectTransform.anchorMin=Vector2.zero;rectTransform.anchorMax=Vector2.one;rectTransform.offsetMin=rectTransform.offsetMax=Vector2.zero;
            var image=node.GetComponent<Image>();image.sprite=sprite;image.material=material;image.preserveAspect=true;
            button.targetGraphic=image;
            foreach(var label in button.GetComponentsInChildren<TMPro.TMP_Text>(true))label.enabled=false;
        }
    }
}
