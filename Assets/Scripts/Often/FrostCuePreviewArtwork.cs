using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    [DisallowMultipleComponent]
    public sealed class FrostCuePreviewArtwork : MonoBehaviour
    {
        RawImage image;
        Material animationMaterial,previousMaterial;
        public static void Apply(RawImage image)
        {
            var animation=image.GetComponent<FrostCuePreviewArtwork>()??image.gameObject.AddComponent<FrostCuePreviewArtwork>();
            animation.enabled=true;animation.EnsureMaterial();
        }
        void OnEnable(){EnsureMaterial();}
        void EnsureMaterial()
        {
            if(!image)image=GetComponent<RawImage>();
            if(!image)return;
            if(!animationMaterial)
            {
                var shader=Resources.Load<Shader>("Gameplay/PremiumCues/FrostCueUI");
                if(!shader)return;
                previousMaterial=image.material;
                animationMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            image.material=animationMaterial;
        }
        void OnDisable(){if(image&&image.material==animationMaterial)image.material=previousMaterial;}
        void OnDestroy()
        {
            if(animationMaterial){if(Application.isPlaying)Destroy(animationMaterial);else DestroyImmediate(animationMaterial);}
        }
    }
}
