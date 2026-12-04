using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    [DisallowMultipleComponent]
    public sealed class CobraRigPreviewAnimation : BaseMeshEffect
    {
        Material animated,previous;
        public static void Apply(RawImage image)
        {
            var rig=image.GetComponent<CobraRigPreviewAnimation>()??image.gameObject.AddComponent<CobraRigPreviewAnimation>();
            rig.enabled=true;rig.Ensure(image);image.SetVerticesDirty();
        }
        protected override void OnEnable(){base.OnEnable();var image=GetComponent<RawImage>();if(image)Ensure(image);}
        void Ensure(RawImage image)
        {
            if(!animated){var shader=Resources.Load<Shader>("Gameplay/PremiumCues/CobraRigUI");if(!shader)return;previous=image.material;animated=new Material(shader){hideFlags=HideFlags.HideAndDontSave};CobraRigAssets.Configure(animated);}
            image.material=animated;UpdateAnimation();
        }
        void Update(){UpdateAnimation();}
        public void UpdateAnimation()
        {
            if(!graphic||!animated)return;
            var clock=GetComponentInChildren<PremiumCuePreview>();float time=clock&&clock.PreviewTime>=0?clock.PreviewTime:Time.unscaledTime;
            animated.SetFloat("_CobraTime",time);graphic.materialForRendering.SetFloat("_CobraTime",time);
        }
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive()||mesh.currentVertCount!=4)return;
            UIVertex first=default,last=default;mesh.PopulateUIVertex(ref first,0);mesh.PopulateUIVertex(ref last,2);float center=(first.position.y+last.position.y)*.5f;
            float width=last.position.x-first.position.x;
            for(int i=0;i<4;i++)
            {
                UIVertex v=default;mesh.PopulateUIVertex(ref v,i);
                v.position.y=center+(v.position.y-center)*1.8f;v.uv0.y=.5f+(v.uv0.y-.5f)*1.8f;
                // Extend the sampling surface, without stretching or shifting the cue artwork.
                if(v.uv0.x<.5f){v.position.x-=width*.02f;v.uv0.x-=.02f;}
                mesh.SetUIVertex(v,i);
            }
        }
        protected override void OnDisable(){if(graphic&&graphic.material==animated)graphic.material=previous;base.OnDisable();}
        protected override void OnDestroy(){if(animated){if(Application.isPlaying)Destroy(animated);else DestroyImmediate(animated);}base.OnDestroy();}
    }
}
