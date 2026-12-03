using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    [DisallowMultipleComponent]
    public sealed class TigerCuePreviewAnimation : BaseMeshEffect
    {
        Material animated,previous;
        PremiumCueStyle style=PremiumCueStyle.Tiger;
        public static void Apply(RawImage image,PremiumCueStyle style=PremiumCueStyle.Tiger)
        {
            var rig=image.GetComponent<TigerCuePreviewAnimation>()??image.gameObject.AddComponent<TigerCuePreviewAnimation>();
            rig.style=style;rig.enabled=true;rig.Ensure(image);image.SetVerticesDirty();
        }
        protected override void OnEnable(){base.OnEnable();var image=GetComponent<RawImage>();if(image)Ensure(image);}
        void Ensure(RawImage image)
        {
            if(!animated){var shader=Resources.Load<Shader>("Gameplay/PremiumCues/TigerCueUI");if(!shader)return;previous=image.material;animated=new Material(shader){hideFlags=HideFlags.HideAndDontSave};}
            CreatureCueProfile.Configure(animated,style);
            image.material=animated;UpdateAnimation();
        }
        void Update(){UpdateAnimation();}
        public void UpdateAnimation()
        {
            if(!graphic||!animated)return;
            var clock=GetComponentInChildren<PremiumCuePreview>();float time=clock&&clock.PreviewTime>=0?clock.PreviewTime:Time.unscaledTime;
            CreatureCueProfile.Configure(graphic.materialForRendering,style);
            animated.SetFloat("_TigerTime",time);graphic.materialForRendering.SetFloat("_TigerTime",time);
        }
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive()||mesh.currentVertCount!=4)return;
            UIVertex first=default,last=default;mesh.PopulateUIVertex(ref first,0);mesh.PopulateUIVertex(ref last,2);float center=(first.position.y+last.position.y)*.5f;
            for(int i=0;i<4;i++){UIVertex v=default;mesh.PopulateUIVertex(ref v,i);v.position.y=center+(v.position.y-center)*1.2f;v.uv0.y=.5f+(v.uv0.y-.5f)*1.2f;mesh.SetUIVertex(v,i);}
        }
        protected override void OnDisable(){if(graphic&&graphic.material==animated)graphic.material=previous;base.OnDisable();}
        protected override void OnDestroy(){if(animated){if(Application.isPlaying)Destroy(animated);else DestroyImmediate(animated);}base.OnDestroy();}
    }
}
