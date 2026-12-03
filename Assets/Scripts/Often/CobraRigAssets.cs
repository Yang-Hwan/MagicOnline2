using UnityEngine;
namespace Assets.Scripts.Often
{
    public static class CobraRigAssets
    {
        static Texture2D heads,rigid,coils;
        public static void Configure(Material material)
        {
            if(!heads)heads=Resources.Load<Texture2D>("Gameplay/PremiumCues/CobraTurnNine");
            if(!rigid)rigid=Resources.Load<Texture2D>("Gameplay/PremiumCues/CobraRigidCue");
            if(!coils)coils=Resources.Load<Texture2D>("Gameplay/PremiumCues/CobraCoils");
            var art=DailyCueArt.Load(DailyCueArt.Prefix+"CobraSovereign");material.SetFloat("_CueAspect",art.height/(float)art.width);
            material.SetTexture("_HeadAtlas",heads);material.SetTexture("_RigidCue",rigid);material.SetTexture("_CoilArt",coils);
            material.SetVector("_HeadRect4",new Vector4(.35708630f,.36465863f,.28107680f,.26987952f));
            material.SetVector("_CoilRect",new Vector4(0.00368324f,0.24309392f,0.99263352f,0.57182320f));
        }
    }
}
