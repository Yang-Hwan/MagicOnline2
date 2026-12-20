using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace Assets.Scripts.Often
{
    // One viewport for table, HUD and input on both wide phones and narrow tablets.
    [DefaultExecutionOrder(-20000)]
    public sealed class GameplayViewport : MonoBehaviour
    {
        public const float Aspect=16f/9f;
        Camera view;Rect originalRect;
        bool replayView;
        Vector2 replaySize;
        Rect replayRect;
        public static GameplayViewport For(Camera camera)=>camera ? camera.gameObject.scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<GameplayViewport>(true)).FirstOrDefault(v=>v.view==camera) : null;
        public void SetReplayView(int width,int height,Rect recordedRect){replayView=true;replaySize=new Vector2(width,height);replayRect=recordedRect;Apply();}
        public void ClearReplayView(){replayView=false;Apply();}
        public static Rect FitReplay(int width,int height,Vector2 recordedSize,Rect recordedRect){
            float fit=Mathf.Min(width/recordedSize.x,height/recordedSize.y);
            float w=fit*recordedSize.x/width,h=fit*recordedSize.y/height;
            return new Rect((1-w)*.5f+recordedRect.x*w,(1-h)*.5f+recordedRect.y*h,recordedRect.width*w,recordedRect.height*h);
        }
        Canvas bars;readonly Image[] margins=new Image[4];
        public Transform SideMargin(int side) => margins[side].transform;
        readonly Dictionary<Canvas,CanvasState> canvases=new Dictionary<Canvas,CanvasState>();
        sealed class CanvasState {public RenderMode mode;public Camera camera;public float distance,scale;public CanvasScaler scaler;public bool scalerEnabled;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
        static void Loaded(Scene scene,LoadSceneMode mode){
            if(scene.name!="TableSet07"&&scene.name!="Pavilion")return;
            foreach(var root in scene.GetRootGameObjects())if(root.GetComponentInChildren<GameplayViewport>(true))return;
            var camera=Camera.main;if(!camera||camera.gameObject.scene!=scene)return;
            var host=new GameObject("16 by 9 gameplay viewport");SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<GameplayViewport>().Initialize(camera);
        }
        public static Rect Fit(int width,int height){
            if(width<1||height<1)return new Rect(0,0,1,1);
            float ratio=width/(float)height;
            if(ratio>Aspect){float w=Aspect/ratio;return new Rect((1-w)*.5f,0,w,1);}
            float h=ratio/Aspect;return new Rect(0,(1-h)*.5f,1,h);
        }
        public static Camera EventCamera(RectTransform rect){var canvas=rect?rect.GetComponentInParent<Canvas>():null;return canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;}
        public void Initialize(Camera camera){view=camera;originalRect=view.rect;CreateBars();Apply();}
        void CreateBars(){
            var go=new GameObject("Gameplay black margins",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));go.transform.SetParent(transform,false);
            bars=go.GetComponent<Canvas>();bars.renderMode=RenderMode.ScreenSpaceOverlay;bars.sortingOrder=32767;
            for(int i=0;i<4;i++){var child=new GameObject("Margin "+i,typeof(RectTransform),typeof(Image));child.transform.SetParent(go.transform,false);margins[i]=child.GetComponent<Image>();margins[i].color=Color.black;margins[i].raycastTarget=true;}
        }
        void LateUpdate(){Apply();}
        public void Apply(){
            if(!view)return;
            ApplySize(view.targetTexture?view.targetTexture.width:Screen.width,view.targetTexture?view.targetTexture.height:Screen.height);
        }
        public void ApplySize(int width,int height){
            if(!view)return;
            // Replay and live layout must share the camera rectangle, UI scale and margins.
            // Otherwise replay's later camera update invalidates the UI scale calculated here.
            var rect=replayView?FitReplay(width,height,replaySize,replayRect):Fit(width,height);
            view.rect=rect;view.aspect=replayView?replaySize.x*replayRect.width/(replaySize.y*replayRect.height):Aspect;
            foreach(var canvas in gameObject.scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Canvas>(true))){
                if(!canvas||canvas==bars||!canvas.isRootCanvas||canvas.gameObject.scene!=gameObject.scene||canvas.renderMode==RenderMode.WorldSpace)continue;
                if(!canvases.TryGetValue(canvas,out var saved)){
                    saved=new CanvasState{mode=canvas.renderMode,camera=canvas.worldCamera,distance=canvas.planeDistance,scale=canvas.scaleFactor,scaler=canvas.GetComponent<CanvasScaler>()};
                    saved.scalerEnabled=saved.scaler&&saved.scaler.enabled;canvases.Add(canvas,saved);
                }
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=view;canvas.planeDistance=Mathf.Max(view.nearClipPlane+.1f,.5f);
                var scaler=saved.scaler;
                if(scaler&&scaler.uiScaleMode==CanvasScaler.ScaleMode.ScaleWithScreenSize){
                    scaler.enabled=false;Vector2 pixels=view.pixelRect.size;Vector2 reference=scaler.referenceResolution;
                    float x=pixels.x/Mathf.Max(1,reference.x),y=pixels.y/Mathf.Max(1,reference.y);
                    canvas.scaleFactor=scaler.screenMatchMode==CanvasScaler.ScreenMatchMode.Expand?Mathf.Min(x,y):scaler.screenMatchMode==CanvasScaler.ScreenMatchMode.Shrink?Mathf.Max(x,y):Mathf.Pow(2,Mathf.Lerp(Mathf.Log(x,2),Mathf.Log(y,2),scaler.matchWidthOrHeight));
                }
            }
            Margin(0,new Vector2(0,0),new Vector2(rect.xMin,1));Margin(1,new Vector2(rect.xMax,0),Vector2.one);
            Margin(2,new Vector2(rect.xMin,0),new Vector2(rect.xMax,rect.yMin));Margin(3,new Vector2(rect.xMin,rect.yMax),new Vector2(rect.xMax,1));
        }
        void Margin(int i,Vector2 min,Vector2 max){if(!margins[i])return;var r=margins[i].rectTransform;r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;margins[i].gameObject.SetActive(max.x-min.x>.0001f&&max.y-min.y>.0001f);}
        void OnDisable(){
            if(view){view.rect=originalRect;view.ResetAspect();}
            foreach(var item in canvases){if(!item.Key)continue;var saved=item.Value;item.Key.renderMode=saved.mode;item.Key.worldCamera=saved.camera;item.Key.planeDistance=saved.distance;item.Key.scaleFactor=saved.scale;if(saved.scaler)saved.scaler.enabled=saved.scalerEnabled;}
            if(bars)bars.gameObject.SetActive(false);
        }
    }
}
