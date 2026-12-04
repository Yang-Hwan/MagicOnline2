using System;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // Covers scene buttons, popup buttons and buttons created after an asynchronous load.
    public sealed class ButtonHoverPolicy : MonoBehaviour
    {
        static ButtonHoverPolicy instance;
        Selectable[] buffer = new Selectable[128];
        int previousCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInstance() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var node = new GameObject("Button hover policy");
            DontDestroyOnLoad(node);
            instance = node.AddComponent<ButtonHoverPolicy>();
        }

        void LateUpdate()
        {
            int required = Selectable.allSelectableCount;
            if (buffer.Length < required) Array.Resize(ref buffer, Mathf.NextPowerOfTwo(required));
            int count = Selectable.AllSelectablesNoAlloc(buffer);
            for (int i = 0; i < count; i++)
                if (buffer[i] is Button button) Normalize(button);
            for (int i = count; i < previousCount; i++) buffer[i] = null;
            previousCount = count;
        }

        public static void Normalize(Button button)
        {
            if (!button) return;
            var sprites = button.spriteState;
            if (sprites.highlightedSprite)
            {
                sprites.highlightedSprite = null; // SpriteSwap now uses the normal image on hover.
                button.spriteState = sprites;
            }
            var colors = button.colors;
            // Invisible click overlays must stay invisible after Unity retains keyboard/mouse focus.
            // Page selection is drawn separately by the menu's labels/icons/underline.
            bool transparentOverlay = button.transition == Selectable.Transition.ColorTint && colors.normalColor.a <= .001f;
            if (colors.highlightedColor != colors.normalColor || (transparentOverlay && colors.selectedColor != colors.normalColor))
            {
                colors.highlightedColor = colors.normalColor;
                if (transparentOverlay) colors.selectedColor = colors.normalColor;
                button.colors = colors;
            }
            var triggers = button.animationTriggers;
            if (button.transition == Selectable.Transition.Animation && triggers.highlightedTrigger != triggers.normalTrigger)
            {
                button.animationTriggers = new AnimationTriggers {
                    normalTrigger = triggers.normalTrigger,
                    highlightedTrigger = triggers.normalTrigger,
                    pressedTrigger = triggers.pressedTrigger,
                    selectedTrigger = triggers.selectedTrigger,
                    disabledTrigger = triggers.disabledTrigger
                };
            }
        }
    }
}
