using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    [DisallowMultipleComponent]
    public sealed class BlossomCuePreviewAnimation : MonoBehaviour
    {
        RawImage image;
        Material animationMaterial,previousMaterial;
        public static void Apply(RawImage image)
        {
            var animation=image.GetComponent<BlossomCuePreviewAnimation>()??image.gameObject.AddComponent<BlossomCuePreviewAnimation>();
            animation.enabled=true;animation.EnsureMaterial();
        }
        void OnEnable(){EnsureMaterial();}
        void EnsureMaterial()
        {
            if(!image)image=GetComponent<RawImage>();
            if(!image)return;
            if(!animationMaterial)
            {
                var shader=Resources.Load<Shader>("Gameplay/PremiumCues/BlossomCueUI");
                if(!shader)return;
                previousMaterial=image.material;
                animationMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            image.material=animationMaterial;UpdateAnimation();
        }
        void Update(){UpdateAnimation();}
        public void UpdateAnimation()
        {
            if(!image||!animationMaterial)return;
            var preview=image.GetComponentInChildren<PremiumCuePreview>();
            float time=preview&&preview.PreviewTime>=0?preview.PreviewTime:Time.unscaledTime;
            animationMaterial.SetFloat("_BlossomTime",time);animationMaterial.SetFloat("_Charge",0);
            image.materialForRendering.SetFloat("_BlossomTime",time);image.materialForRendering.SetFloat("_Charge",0);
        }
        void OnDisable(){if(image&&image.material==animationMaterial)image.material=previousMaterial;}
        void OnDestroy()
        {
            if(animationMaterial){if(Application.isPlaying)Destroy(animationMaterial);else DestroyImmediate(animationMaterial);}
        }
    }
}
