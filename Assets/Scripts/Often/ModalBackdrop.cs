using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

namespace Assets.Scripts.Often
{
    // Shared modal contract: full-canvas dimming, outside click dismissal,
    // and a raycast surface shielding controls and empty space inside the card.
    public sealed class ModalBackdrop : MonoBehaviour,IPointerClickHandler,IPointerDownHandler,IBeginDragHandler,IDragHandler
    {
        static readonly System.Collections.Generic.HashSet<ModalBackdrop> active=new System.Collections.Generic.HashSet<ModalBackdrop>();
        static int dismissedFrame=-10;
        public static bool BlocksGameplayInput=>active.Count>0 || Time.frameCount<=dismissedFrame+1 || MatchPhaseMotion.BlocksInput || Assets.Scripts.Exert.Network.MatchCueChange.BlocksInput;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState(){active.Clear();dismissedFrame=-10;}
        void OnEnable(){active.Add(this);}
        void OnDisable(){active.Remove(this);}
        void OnDestroy(){active.Remove(this);}
        Action dismiss;
        RectTransform surface;
        Image shade;
        Vector2 down;
        bool dragged;
        readonly Vector3[] corners=new Vector3[4];
        public static ModalBackdrop Attach(Image image,RectTransform card,Action close)
        {
            var modal=image.GetComponent<ModalBackdrop>()??image.gameObject.AddComponent<ModalBackdrop>();
            modal.shade=image;modal.surface=card;modal.dismiss=close;
            image.color=new Color(0,0,0,.68f);image.raycastTarget=true;
            AttachSurface(card);
            modal.Fit();return modal;
        }
        public static void AttachSurface(RectTransform card)
        {
            if(!card)return;
            var graphic=card.GetComponent<Graphic>();
            if(!graphic){var blocker=card.gameObject.AddComponent<Image>();blocker.color=Color.clear;graphic=blocker;}
            graphic.raycastTarget=true;
            if(!card.GetComponent<ModalSurface>())card.gameObject.AddComponent<ModalSurface>();
        }
        public static ModalBackdrop Create(RectTransform card,Action close,bool showWithCard=true)
        {
            var rect=new GameObject("Modal Backdrop",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(card.parent,false);rect.SetSiblingIndex(card.GetSiblingIndex());
            var modal=Attach(rect.GetComponent<Image>(),card,close);
            var life=card.GetComponent<ModalBackdropOwner>()??card.gameObject.AddComponent<ModalBackdropOwner>();
            life.Backdrop=rect.gameObject;
            life.ShowWithCard=showWithCard;
            return modal;
        }
        void LateUpdate(){Fit();}
        void Fit()
        {
            var canvas=GetComponentInParent<Canvas>();
            if(!canvas || !transform.parent)return;
            var root=(RectTransform)canvas.rootCanvas.transform;root.GetWorldCorners(corners);
            var parent=transform.parent;
            var min=parent.InverseTransformPoint(corners[0]);var max=parent.InverseTransformPoint(corners[2]);
            var rect=(RectTransform)transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
            rect.sizeDelta=new Vector2(Mathf.Abs(max.x-min.x),Mathf.Abs(max.y-min.y));
            rect.localPosition=(min+max)*.5f;
        }
        public void OnPointerDown(PointerEventData e){down=e.position;dragged=false;}
        public void OnBeginDrag(PointerEventData e){dragged=true;}
        public void OnDrag(PointerEventData e){dragged=true;}
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || dragged || (e.position-down).sqrMagnitude>64)return;
            if(surface && RectTransformUtility.RectangleContainsScreenPoint(surface,e.position,e.pressEventCamera))return;
            dismissedFrame=Time.frameCount;
            dismiss?.Invoke();
        }
    }
    public static class PopupTextClarity
    {
        public static void Apply(TMP_Text text)
        {
            if(!text || !text.font)return;
            text.fontStyle &= ~FontStyles.Bold;
            // TMP owns this label's material instance; never edit the shared font asset.
            var material=text.fontMaterial;
            if(!material)return;
            material.DisableKeyword("UNDERLAY_ON");
            material.DisableKeyword("UNDERLAY_INNER");
            material.DisableKeyword("GLOW_ON");
            foreach(var property in new[]{"_OutlineWidth","_FaceDilate","_UnderlayDilate","_WeightBold"})
                if(material.HasProperty(property))material.SetFloat(property,0);
            text.UpdateMeshPadding();
        }
    }
    public sealed class ModalSurface : MonoBehaviour,IPointerClickHandler
    {
        readonly List<TMP_Text> labels=new List<TMP_Text>();
        readonly Dictionary<TMP_Text,Material> styled=new Dictionary<TMP_Text,Material>();
        // Popup content is often built after AttachSurface, including asynchronous lists.
        void LateUpdate()
        {
            GetComponentsInChildren(true,labels);
            foreach(var text in labels)
            {
                if(!text.font)continue;
                if(styled.TryGetValue(text,out var material)&&material==text.fontSharedMaterial&&
                    (text.fontStyle&FontStyles.Bold)==0)continue;
                PopupTextClarity.Apply(text);
                styled[text]=text.fontSharedMaterial;
            }
        }
        void OnDisable(){labels.Clear();styled.Clear();}
        public void OnPointerClick(PointerEventData e){} // Consume blank-space clicks within the popup.
    }
    public sealed class ModalBackdropOwner : MonoBehaviour
    {
        public GameObject Backdrop;
        internal bool ShowWithCard=true;
        void OnEnable(){if(Backdrop && ShowWithCard)Backdrop.SetActive(true);}
        void OnDisable(){if(Backdrop)Backdrop.SetActive(false);}
        void OnDestroy(){if(Backdrop){if(Application.isPlaying)Destroy(Backdrop);else DestroyImmediate(Backdrop);}}
    }
}
