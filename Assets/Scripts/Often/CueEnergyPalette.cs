using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class CueEnergyPalette
    {
        public static bool UsesGemSweep(PremiumCueStyle style)=>style==PremiumCueStyle.Flame||style==PremiumCueStyle.Thunder||style==PremiumCueStyle.Nebula;
        public static bool IsMetalDischarge(PremiumCueStyle style)=>style==PremiumCueStyle.Silver||style==PremiumCueStyle.Dark;
        public static Color DischargeTint(PremiumCueStyle style)=>style==PremiumCueStyle.Silver?new Color(.08f,.5f,1):style==PremiumCueStyle.Dark?new Color(1,.62f,.06f):style==PremiumCueStyle.Ocean?new Color(.03f,1,.8f):new Color(1,.035f,.015f);
        public static Color DischargeHighlight(PremiumCueStyle style)=>style==PremiumCueStyle.Silver?new Color(.6f,.85f,1):style==PremiumCueStyle.Dark?new Color(1,.86f,.4f):style==PremiumCueStyle.Ocean?new Color(.58f,1,.94f):new Color(1,.5f,.34f);
        public static Vector4 DischargeGem(PremiumCueStyle style)=>style==PremiumCueStyle.Silver?new Vector4(.3097643f,.4974874f,.012025f,.1708543f):style==PremiumCueStyle.Dark?new Vector4(.3174224f,.5021277f,.0114558f,.1361702f):style==PremiumCueStyle.Ocean?new Vector4(.2879433f,.4974874f,.0236407f,.3065327f):new Vector4(.3327005f,.4945055f,.0142383f,.1391941f);
        public static bool IsDischarge(PremiumCueStyle style)=>style==PremiumCueStyle.Olympian||style==PremiumCueStyle.Ocean||style==PremiumCueStyle.Infernal||IsMetalDischarge(style);
        public static bool Supports(PremiumCueStyle style)=>style==PremiumCueStyle.Lunar||style==PremiumCueStyle.Celestial||style==PremiumCueStyle.Inferno||style==PremiumCueStyle.Abyss||style==PremiumCueStyle.VioletSpark||style==PremiumCueStyle.Scarlet||style==PremiumCueStyle.Emerald||IsDischarge(style);
        public static float Start(PremiumCueStyle style)=>style==PremiumCueStyle.Pulsar?.28f:style==PremiumCueStyle.Silver?.335f:style==PremiumCueStyle.Dark?.342f:style==PremiumCueStyle.Olympian?.34f:style==PremiumCueStyle.Ocean?.325f:style==PremiumCueStyle.Infernal?.357f:style==PremiumCueStyle.Scarlet?.36f:style==PremiumCueStyle.Emerald?.31f:.413f;
        public static Color Spark(PremiumCueStyle style)=>IsMetalDischarge(style)?DischargeTint(style):style==PremiumCueStyle.Olympian?new Color(1,.72f,.19f):style==PremiumCueStyle.Ocean||style==PremiumCueStyle.Pulsar?new Color(.03f,1,.8f):style==PremiumCueStyle.Infernal?new Color(1,.035f,.015f):style==PremiumCueStyle.Scarlet?new Color(1,.48f,.4f):style==PremiumCueStyle.Emerald?new Color(.52f,1,.65f):new Color(.84f,.66f,1);
        public static void Configure(Material material,PremiumCueStyle style)
        {
            if(!material)return;
            if(style==PremiumCueStyle.Lunar||style==PremiumCueStyle.Celestial){material.SetFloat("_EnergyKind",style==PremiumCueStyle.Lunar?15:16);return;}
            if(style==PremiumCueStyle.Inferno){material.SetFloat("_EnergyKind",14);material.SetFloat("_PulsarReverse",0);return;}
            if(UsesGemSweep(style))
            {
                bool thunder=style==PremiumCueStyle.Thunder,nebula=style==PremiumCueStyle.Nebula;
                material.SetFloat("_EnergyKind",thunder?12:nebula?13:9);
                material.SetVector("_GemRegion",thunder?new Vector4(.071f,.5f,.028f,.25f):nebula?new Vector4(.080f,.5f,.027f,.22f):new Vector4(.071f,.5f,.028f,.24f));
                material.SetColor("_HighlightTint",thunder?new Color(.5f,.85f,1):nebula?new Color(.85f,.65f,1):new Color(1,.8f,.5f));
                return;
            }
            if(style==PremiumCueStyle.Ion){material.SetFloat("_EnergyKind",11);return;}
            if(style==PremiumCueStyle.Pulsar){material.SetFloat("_EnergyKind",10);material.SetFloat("_PulsarReverse",0);return;}
            if(style==PremiumCueStyle.Abyss){material.SetFloat("_EnergyKind",8);return;}
            if(style==PremiumCueStyle.Ocean||style==PremiumCueStyle.Infernal||IsMetalDischarge(style))
            {
                bool ocean=style==PremiumCueStyle.Ocean;
                material.SetFloat("_EnergyKind",ocean?4:style==PremiumCueStyle.Silver?6:style==PremiumCueStyle.Dark?7:5);
                material.SetColor("_EnergyTint",DischargeTint(style));
                material.SetColor("_HighlightTint",DischargeHighlight(style));
                material.SetVector("_GemRegion",DischargeGem(style));
                material.SetVector("_ShaftRange",ocean?new Vector4(.325f,.976f,.31f,.03f):new Vector4(.357f,.976f,.20f,.025f));
                return;
            }
            if(style==PremiumCueStyle.Olympian)
            {
                material.SetFloat("_EnergyKind",3);
                material.SetVector("_GemRegion",new Vector4(.29439923f,.49820789f,.0239349f,.19713262f));
                return;
            }
            bool red=style==PremiumCueStyle.Scarlet,green=style==PremiumCueStyle.Emerald;
            material.SetFloat("_EnergyKind",red?1:green?2:0);
            material.SetColor("_EnergyTint",red?new Color(1,.16f,.12f):green?new Color(.18f,.95f,.42f):new Color(.58f,.25f,.9f));
            material.SetColor("_HighlightTint",red?new Color(1,.55f,.46f):green?new Color(.6f,1,.72f):new Color(.72f,.55f,.95f));
            material.SetVector("_ShaftRange",new Vector4(Start(style),.976f,red?.095f:green?.11f:.145f,red?.03f:green?.028f:.047f));
            material.SetVector("_GemRegion",red?new Vector4(.068f,.5f,.023f,.18f):green?new Vector4(.027f,.5f,.009f,.12f):new Vector4(.055f,.515f,.022f,.25f));
        }
    }
}
