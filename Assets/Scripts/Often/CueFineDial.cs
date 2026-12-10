using System;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    [DefaultExecutionOrder(1100)]
    public sealed class CueFineDial : MonoBehaviour
    {
        public const float StepDegrees = .05f;
        public const float ExpandedScale=2.25f, ExpandedHitScale=1.8f, IdleSeconds=3f, TransitionSeconds=.15f;
        public bool IsExpanded {get;private set;}
        public static float Diameter(Rect viewport)=>Mathf.Min(viewport.height*.19f,viewport.width*.066f)*1.10f;
        public static Vector2 Center(Rect viewport)
        {
            float radius=Diameter(viewport)*.5f;
            float scale=viewport.height/768f;
            // Same bottom margin as the left power/follow control housing.
            return new Vector2(Mathf.Min(viewport.xMin+viewport.width*.965f,viewport.xMax-radius-4*scale),viewport.yMin+32*scale+radius);
        }
        public static CueFineDial Active { get; private set; }
        public static bool Installed => Active;
        MonoBehaviour owner;
        Transform cue, legacy;
        Func<Camera> cameraProvider;
        Func<bool> allowed;
        Canvas canvas;
        CueFineDialGraphic face;
        Renderer[] oldRenderers;
        bool[] oldEnabled;
        Vector2 center, down;
        float radius, angle;
        int pressed;
        bool cancelled;
        bool openingPress, outsideGesture;
        float expansion, lastInteraction;

        public static CueFineDial Install(MonoBehaviour owner, Transform handle, Transform cue,
            Func<Camera> cameraProvider, Func<bool> allowed)
        {
            var view = owner.gameObject.AddComponent<CueFineDial>();
            view.owner=owner; view.cue=cue; view.legacy=handle ? handle.parent : null;
            view.cameraProvider=cameraProvider; view.allowed=allowed;
            view.oldRenderers=view.legacy ? view.legacy.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
            view.oldEnabled=Array.ConvertAll(view.oldRenderers,r=>r.enabled);
            var go=new GameObject("Cue fine rotation dial",typeof(RectTransform),typeof(Canvas));
            go.transform.SetParent(view.transform,false);
            view.canvas=go.GetComponent<Canvas>();view.canvas.renderMode=RenderMode.ScreenSpaceOverlay;view.canvas.sortingOrder=108;
            var disk=new GameObject("Rotating left and right halves",typeof(RectTransform),typeof(CanvasRenderer),typeof(CueFineDialGraphic));
            disk.transform.SetParent(go.transform,false);view.face=disk.GetComponent<CueFineDialGraphic>();view.face.raycastTarget=false;
            Active=view;view.Refresh();return view;
        }
        public static int SideAt(Vector2 delta, float rotationDegrees)
        {
            var local=Quaternion.Euler(0,0,-rotationDegrees)*delta;
            return local.x<0 ? -1 : 1;
        }
        public static bool Contains(Vector2 screen)
        {
            if(!Active || !Active.isActiveAndEnabled)return false;
            Active.Refresh();
            float hit=Active.radius*(Active.IsExpanded?ExpandedHitScale:1);
            return Active.face && Active.face.gameObject.activeSelf && (screen-Active.center).sqrMagnitude<=hit*hit;
        }
        // Consume the complete outside gesture so closing cannot also aim/shoot on the table.
        public static bool ConsumeOutsidePointer(Vector2 screen,bool down,bool up)
        {
            if(!Active||!Active.isActiveAndEnabled)return false;
            if(down){
                Active.outsideGesture=false;
                if(Active.IsExpanded&&!Contains(screen)){
                    Active.Collapse();Active.outsideGesture=true;
                }
            }
            bool consumed=Active.outsideGesture;
            if(up)Active.outsideGesture=false;
            return consumed;
        }
        public void BeginPress(Vector2 screen)
        {
            CancelPress();if(!Contains(screen)||!allowed())return;
            openingPress=!IsExpanded;lastInteraction=Time.unscaledTime;
            down=screen;pressed=SideAt(screen-center,angle);cancelled=false;
            if(!openingPress)face.SetPressed(pressed);
        }
        public void TrackPress(Vector2 screen)
        {
            if(pressed!=0&&(screen-down).sqrMagnitude>144){cancelled=true;face.SetPressed(0);}
        }
        public int EndPress(Vector2 screen)
        {
            TrackPress(screen);
            int result=!cancelled&&pressed!=0&&allowed()&&Contains(screen)&&SideAt(screen-center,angle)==pressed ? pressed : 0;
            if(result!=0){
                lastInteraction=Time.unscaledTime;
                if(openingPress){IsExpanded=true;result=0;}
            }
            CancelPress();return result;
        }
        public void CancelPress(){pressed=0;cancelled=false;openingPress=false;if(face)face.SetPressed(0);}
        public void Collapse(bool immediate=false)
        {IsExpanded=false;CancelPress();if(immediate)expansion=0;}
        public void Advance(float now,float delta,bool holding)
        {
            if(!allowed()){Collapse(true);}
            else if(IsExpanded&&!holding&&now-lastInteraction>=IdleSeconds)Collapse();
            expansion=Mathf.MoveTowards(expansion,IsExpanded?1:0,delta/TransitionSeconds);
            Refresh();
        }
        void LateUpdate()
        {
            Advance(Time.unscaledTime,Time.unscaledDeltaTime,Input.GetMouseButton(0)&&pressed!=0);
            if(!Input.GetMouseButton(0)||!allowed())CancelPress();
        }
        void Refresh()
        {
            if(!face)return;
            var camera=cameraProvider();
            bool show=owner&&owner.isActiveAndEnabled&&camera&&legacy&&legacy.gameObject.activeInHierarchy;
            face.gameObject.SetActive(show);
            foreach(var renderer in oldRenderers)if(renderer)renderer.enabled=false;
            if(!show){Collapse(true);return;}
            var rect=camera.pixelRect;
            // Fit entirely in the existing right-hand control strip, on phones and tablets.
            float diameter=Diameter(rect)*Mathf.Lerp(1,ExpandedScale,Mathf.SmoothStep(0,1,expansion));
            radius=diameter*.5f;center=Center(rect);
            Vector2 direction=camera.WorldToScreenPoint(cue.position+cue.forward)-camera.WorldToScreenPoint(cue.position);
            if(direction.sqrMagnitude>.0001f)angle=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg-90;
            var r=face.rectTransform;r.anchorMin=r.anchorMax=Vector2.zero;r.pivot=Vector2.one*.5f;
            // GameplayViewport can switch this canvas from overlay to camera space.
            // Screen pixels include letterbox offsets; anchoredPosition is canvas-local.
            var parent=(RectTransform)r.parent;
            var eventCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,center,eventCamera,out var localCenter))
                r.localPosition=new Vector3(localCenter.x,localCenter.y,0);
            r.sizeDelta=Vector2.one*(diameter/Mathf.Max(.0001f,canvas.scaleFactor));
            r.localRotation=Quaternion.Euler(0,0,angle);
            face.color=allowed()?Color.white:new Color(.6f,.6f,.6f,1);
        }
        void OnDisable(){Collapse(true);outsideGesture=false;if(canvas)canvas.gameObject.SetActive(false);}
        void OnEnable(){if(canvas)canvas.gameObject.SetActive(true);}
        void OnApplicationFocus(bool focused){if(!focused){Collapse(true);outsideGesture=false;}}
        void OnDestroy()
        {
            if(Active==this)Active=null;
            if(oldRenderers!=null)for(int i=0;i<oldRenderers.Length;i++)if(oldRenderers[i])oldRenderers[i].enabled=oldEnabled[i];
        }
    }
}
