using System;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.Often
{
    // Move the existing form, including any sibling artwork and action buttons.
    // TMP retains ownership of composition, selection, masking and submission.
    [DefaultExecutionOrder(1000), DisallowMultipleComponent, RequireComponent(typeof(TMP_InputField))]
    public sealed class MobileKeyboardLayout : MonoBehaviour
    {
        static MobileKeyboardLayout active;
        readonly Vector3[] corners = new Vector3[4];
        TMP_InputField input;
        Action<bool> compact;
        RectTransform panel;
        float appliedShift;
        Vector3 originalScale;
        float focusTime;

        public static void Attach(TMP_InputField field, Action<bool> compact = null)
        {
            // Edit-mode preview scenes also exercise the real layout code.
            if (Application.isPlaying && !Application.isMobilePlatform) return;
            var layout = field.GetComponent<MobileKeyboardLayout>();
            if (!layout) layout = field.gameObject.AddComponent<MobileKeyboardLayout>();
            layout.compact = compact;
        }

        void Awake()
        {
            input = GetComponent<TMP_InputField>();
            input.shouldHideMobileInput = true;
            // TMP scrolls the text to the caret. Ellipsis would hide the typed suffix.
            if (input.textComponent && input.textViewport && input.textViewport.GetComponent<UnityEngine.UI.RectMask2D>())
                input.textComponent.overflowMode = TextOverflowModes.Overflow;
        }

        void LateUpdate()
        {
            if (!input.isFocused || !input.IsInteractable() || !input.isActiveAndEnabled)
            {
                // A pointer-down on a submit button deselects TMP before pointer-up.
                // Keep that button under the finger until its click is dispatched.
                if (active == this && Input.touchCount == 0 && !Input.GetMouseButton(0)) Release();
                return;
            }
            if (active != this)
            {
                if (active) active.Release();
                active = this;
                focusTime = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
                StartMeasuring();
#endif
            }
            Apply(KeyboardHeight(), Screen.safeArea);
        }

        float KeyboardHeight()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            float fraction = insets?.Get<float>("fraction") ?? -1f;
            if (fraction >= 0) return fraction * Screen.height;
#endif
            if (!TouchScreenKeyboard.visible) return 0;
            var area = TouchScreenKeyboard.area;
            if (area.height > 0) return area.yMax;
            // Some keyboard dialogs report visibility without supplying bounds.
            if (Time.unscaledTime - focusTime < .15f) return 0;
            return Screen.height * (Screen.width > Screen.height ? .65f : .45f);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject insets;
        void StartMeasuring()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                insets = new AndroidJavaObject("com.starloft.magic.KeyboardInsets", activity);
            }
            catch (AndroidJavaException e)
            {
                Debug.LogWarning("Keyboard insets unavailable: " + e.Message);
            }
        }
#endif

        void Apply(float keyboardHeight, Rect safe)
        {
            if (keyboardHeight <= 0) { Restore(); return; }
            if (!panel)
            {
                var modal = GetComponentInParent<ModalSurface>();
                panel = (modal ? modal.transform : transform.parent) as RectTransform;
                if (!panel || panel.GetComponent<Canvas>()) panel = (RectTransform)transform;
                originalScale = transform.localScale;
                compact?.Invoke(true);
            }
            if (!(panel.parent is RectTransform parent)) return;
            var canvas = panel.GetComponentInParent<Canvas>()?.rootCanvas;
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (camera)
            {
                safe.yMin = Mathf.Max(safe.yMin, camera.pixelRect.yMin);
                safe.yMax = Mathf.Min(safe.yMax, camera.pixelRect.yMax);
            }
            float bottom = Mathf.Max(keyboardHeight, safe.yMin);
            float padding = Mathf.Min(safe.height * .025f, (safe.yMax - bottom) * .1f);
            if (bottom >= safe.yMax) return;
            // Convert screen pixels through the canvas camera and all nested 16:9 scales.
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,
                    new Vector2(safe.center.x, bottom + padding), camera, out var low) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,
                    new Vector2(safe.center.x, safe.yMax - padding), camera, out var high)) return;
            float space = high.y - low.y;
            if (space <= 0) return;

            var field = (RectTransform)transform;
            field.GetWorldCorners(corners);
            float height = parent.InverseTransformVector(corners[1] - corners[0]).y;
            if (height <= 0 || field.localScale.y <= 0) return;
            // A tall multi-line editor can itself be higher than the visible region.
            float fullHeight = height * originalScale.y / field.localScale.y;
            var scale = originalScale * Mathf.Min(1, space / fullHeight);
            if (field.localScale != scale)
            {
                field.localScale = scale;
                field.GetWorldCorners(corners);
            }
            float fieldBottom = parent.InverseTransformPoint(corners[0]).y - appliedShift;
            float fieldTop = parent.InverseTransformPoint(corners[1]).y - appliedShift;
            float shift = Mathf.Clamp(0, low.y - fieldBottom, high.y - fieldTop);
            if (compact != null)
            {
                panel.GetWorldCorners(corners);
                float min = parent.InverseTransformPoint(corners[0]).y - appliedShift;
                float max = parent.InverseTransformPoint(corners[1]).y - appliedShift;
                if (max - min <= space) shift = (low.y + high.y - min - max) * .5f;
            }
            // Keep other changes, e.g. the account form loading social providers.
            if (Mathf.Abs(shift - appliedShift) < .001f) return;
            panel.anchoredPosition += Vector2.up * (shift - appliedShift);
            appliedShift = shift;
        }

        void Restore()
        {
            if (!panel) return;
            panel.anchoredPosition -= Vector2.up * appliedShift;
            appliedShift = 0;
            transform.localScale = originalScale;
            compact?.Invoke(false);
            panel = null;
        }

        void Release()
        {
            if (active == this) active = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (insets != null)
            {
                insets.Call("stop");
                insets.Dispose();
                insets = null;
            }
#endif
            Restore();
        }

        void OnDisable() => Release();
        void OnApplicationPause(bool paused) { if (paused) Release(); }
    }
}
