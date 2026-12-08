using System;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Exert.BackSys;

namespace Assets.Scripts.Often
{
    public static class CueShopPresentation
    {
        static readonly string[] SKeys = { "AbyssalSoul", "OlympianThunder", "OceanSovereign", "InfernalDemon", "DarkKnight", "SilverCyborg", "CrimsonFlame", "Nebula", "ThunderGod", "Pulsar" };
        static readonly string[] BKeys = { "AmberNoir", "MidnightLapis", "TropicalJade", "PearlDawn", "CheerPurple", "CheerGreen", "CheerYellow", "CheerBlue", "CheerRed", "SignatureInk", "GiftParade", "RainbowAurora", "BlossomGarden", "RoyalJoust" };
        static readonly string[] CKeys = { "WalnutHeritage", "EbonySilver", "RosewoodRoyal", "MapleVintage", "IvoryClassic", "Huntsman", "Seraphim" };
        public static string Grade(ShopProductData cue)
        {
            string key = cue.Visual ?? ""; key = key.Substring(key.LastIndexOf('/') + 1);
            if (Array.IndexOf(SKeys, key) >= 0) return "S";
            if (Array.IndexOf(BKeys, key) >= 0) return "B";
            if (Array.IndexOf(CKeys, key) >= 0) return "C";
            return cue.CueAbility?.Grade ?? "A";
        }
        public static string DisplayKey(string key)
        {
            if(string.IsNullOrEmpty(key) || !key.StartsWith("Gameplay/",StringComparison.Ordinal))return key;
            if(!(key.StartsWith("Gameplay/DailyCues20261126/",StringComparison.Ordinal) || key.StartsWith("Gameplay/PremiumCues/",StringComparison.Ordinal) || key.StartsWith("Gameplay/ShopCues/",StringComparison.Ordinal) || key.StartsWith(DailyCueArt.ClassicPrefix,StringComparison.Ordinal)))return key;
            return "Gameplay/CueShop/Display/"+key.Substring(key.LastIndexOf('/')+1);
        }
        public static bool IsPeriod(ShopProductData cue) => Grade(cue) == "S";
        static Sprite active, inactive;
        public static Sprite ButtonSprite(bool selected)
        {
            if (!active || !inactive)
            {
                var texture = Resources.Load<Texture2D>("Gameplay/CueShop/SlantedButtons");
                if (!texture) return null;
                // Both silhouettes share the same source dimensions, with genuine transparent corners.
                float sx = texture.width / 1619f, sy = texture.height / 972f;
                active = Sprite.Create(texture, new Rect(22 * sx, 582 * sy, 1576 * sx, 272 * sy), new Vector2(.5f,.5f));
                inactive = Sprite.Create(texture, new Rect(22 * sx, 98 * sy, 1576 * sx, 272 * sy), new Vector2(.5f,.5f));
            }
            return selected ? active : inactive;
        }
    }
}
