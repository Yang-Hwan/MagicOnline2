using UnityEngine;
namespace Assets.Scripts.Often
{
    public static class CreatureCueProfile
    {
        public static bool Supports(PremiumCueStyle style)=>style==PremiumCueStyle.Tiger||style==PremiumCueStyle.Azure||style==PremiumCueStyle.Phoenix;
        public static void Configure(Material material,PremiumCueStyle style)
        {
            bool azure=style==PremiumCueStyle.Azure,phoenix=style==PremiumCueStyle.Phoenix;
            material.SetVector("_GlowGem",phoenix?Vector4.zero:azure?new Vector4(.085f,.29f,.014f,.11f):new Vector4(.038f,.29f,.015f,.12f));
            material.SetColor("_GlowGemTint",azure?new Color(.12f,.7f,1):new Color(1,.6f,.08f));
            material.SetVector("_TorsoX",azure?new Vector4(.115f,.15f,.29f,.325f):phoenix?new Vector4(.075f,.13f,.30f,.34f):new Vector4(.095f,.135f,.28f,.32f));
            material.SetVector("_TorsoY",azure?new Vector4(.46f,.58f,.46f,.05f):phoenix?new Vector4(.30f,.49f,.32f,.045f):new Vector4(.43f,.56f,.43f,.05f));
            material.SetVector("_HeadProfile",azure?new Vector4(.10f,.15f,.43f,.57f):phoenix?new Vector4(.06f,.115f,.44f,.58f):new Vector4(.085f,.135f,.46f,.59f));
            material.SetVector("_HeadRoot",azure?new Vector4(.115f,.55f,.13179f,.035f):phoenix?new Vector4(.09f,.55f,.14642f,.035f):new Vector4(.103f,.56f,.130766f,.04f));
            material.SetVector("_FixedRegion",azure?new Vector4(.085f,.29f,.025f,.11f):phoenix?new Vector4(.121f,.45f,.04f,.17f):Vector4.zero);
        }
    }
}
