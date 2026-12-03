using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class CueEnergyPalette
    {
        public static bool Supports(PremiumCueStyle style)=>style==PremiumCueStyle.VioletSpark||style==PremiumCueStyle.Scarlet||style==PremiumCueStyle.Emerald;
        public static float Start(PremiumCueStyle style)=>style==PremiumCueStyle.Scarlet?.36f:style==PremiumCueStyle.Emerald?.31f:.413f;
        public static Color Spark(PremiumCueStyle style)=>style==PremiumCueStyle.Scarlet?new Color(1,.48f,.4f):style==PremiumCueStyle.Emerald?new Color(.52f,1,.65f):new Color(.84f,.66f,1);
        public static void Configure(Material material,PremiumCueStyle style)
        {
            if(!material)return;
            bool red=style==PremiumCueStyle.Scarlet,green=style==PremiumCueStyle.Emerald;
            material.SetFloat("_EnergyKind",red?1:green?2:0);
            material.SetColor("_EnergyTint",red?new Color(1,.16f,.12f):green?new Color(.18f,.95f,.42f):new Color(.58f,.25f,.9f));
            material.SetColor("_HighlightTint",red?new Color(1,.55f,.46f):green?new Color(.6f,1,.72f):new Color(.72f,.55f,.95f));
            material.SetVector("_ShaftRange",new Vector4(Start(style),.976f,red?.095f:green?.11f:.145f,red?.03f:green?.028f:.047f));
            material.SetVector("_GemRegion",red?new Vector4(.068f,.5f,.023f,.18f):green?new Vector4(.027f,.5f,.009f,.12f):new Vector4(.055f,.515f,.022f,.25f));
        }
    }
}
