using UnityEngine;

namespace Assets.Scripts.Often
{
    /// <summary>Bundled defaults keep personality icons available without a local admin upload directory.</summary>
    public static class MessagePackFaceArt
    {
        public static string ResourceKey(string personality, string productName)
        {
            string key = Key(personality);
            return key ?? Key(productName);
        }

        static string Key(string name)
        {
            switch ((name ?? "").Trim().Replace(" ", ""))
            {
                case "기본형": return "Gameplay/MessagePackFaces/Basic";
                case "카리스마": return "Gameplay/MessagePackFaces/Charisma";
                case "영화광": return "Gameplay/MessagePackFaces/MovieBuff";
                case "비아냥": return "Gameplay/MessagePackFaces/Sarcastic";
                case "핑계쟁이": return "Gameplay/MessagePackFaces/Excuses";
                case "부처": return "Gameplay/MessagePackFaces/Serene";
                case "현실도피": return "Gameplay/MessagePackFaces/Daydreamer";
                default: return null;
            }
        }

        public static Texture2D Load(string personality, string productName)
        {
            string key = ResourceKey(personality, productName);
            return key == null ? null : Resources.Load<Texture2D>(key);
        }
    }
}
