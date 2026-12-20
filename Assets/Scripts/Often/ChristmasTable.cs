using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    // All geometry is relative to the same 16:9 viewport as TableBg. No input or gameplay RNG.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChristmasTable : MaskableGraphic
    {
        public const string LayerName = "Christmas decorations";
        bool lights, snow, margin;
        float nextFrame;
        Rect bounds;
        Vector2 scale;
        static readonly Color Gold = new Color(1,.57f,.15f);
        static readonly Vector2[] Circle = MakeCircle();

        static Vector2[] MakeCircle()
        {
            var points = new Vector2[12];
            for(int i=0;i<points.Length;i++)
            {
                float a=i*Mathf.PI/6;
                points[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
            return points;
        }

        public static void Install(Transform panel,bool practice,BackendChart.Season settings,bool showHud=true)
        {
            if(settings==null || !settings.Enabled || panel.Find(LayerName)) return;
            if(practice && PracticeSceneFlow.Configuration.Execution==MatchExecutionMode.Replay) return;
            bool single=practice && PracticeSceneFlow.OnlineSession==null;
            int hall=practice ? PracticeSceneFlow.Configuration.HallId : NetworkManager.hallIdx;
            if(!settings.Applies(single,hall)) return;
            var atlas=Resources.Load<Texture2D>("ChristmasTrim");
            if(!atlas) return;

            var layer=Create(panel,settings,false);
            layer.transform.SetAsFirstSibling();
            // Atlas quadrants: upper row contains both corner sprays, lower row holly and hat.
            for(int side=0;side<2;side++)
            {
                bool flip=side==1;
                AddArt(layer.transform,atlas,1,flip?1718:202,230,130,flip,1920,1080);
                AddArt(layer.transform,atlas,0,flip?1714:206,992,161,flip,1920,1080);
            }
            if(!showHud) return;
            var hud=new GameObject(LayerName,typeof(RectTransform)).GetComponent<RectTransform>();
            hud.SetParent(panel.Find("PlayerBoxs"),false);
            hud.anchorMin=Vector2.zero; hud.anchorMax=Vector2.one;
            hud.offsetMin=hud.offsetMax=Vector2.zero;
            AddArt(hud,atlas,2,69,39,80,false,1560,178);
            AddArt(hud,atlas,2,1531,39,80,true,1560,178);
            AddArt(hud,atlas,3,824,29,67,false,1560,178);

        }

        protected override void Start()
        {
            base.Start();
            // Practice constructs its panel in Awake, before sceneLoaded creates the viewport.
            if(margin || !Application.isPlaying) return;
            var viewport=GameplayViewport.For(Camera.main);
            if(viewport && viewport.gameObject.scene==gameObject.scene)
                for(int side=0;side<2;side++)
                {
                    var parent=viewport.SideMargin(side);
                    if(!parent.Find(LayerName)) Create(parent,new BackendChart.Season{Snow=snow},true);
                }
        }

        static ChristmasTable Create(Transform parent,BackendChart.Season s,bool outside)
        {
            var go=new GameObject(LayerName,typeof(RectTransform),typeof(CanvasRenderer));
            go.transform.SetParent(parent,false);
            var effect=go.AddComponent<ChristmasTable>();
            effect.raycastTarget=false;
            effect.margin=outside; effect.lights=s.Lights && !outside; effect.snow=s.Snow;
            var rt=effect.rectTransform;
            rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one;
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            return effect;
        }

        static void AddArt(Transform parent,Texture2D atlas,int tile,float x,float y,float size,bool flip,float width,float height)
        {
            var art=new GameObject("Trim",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(parent,false);
            art.texture=atlas; art.raycastTarget=false;
            art.uvRect=new Rect((tile%2)*.5f+(flip?.5f:0),tile<2?.5f:0,flip?-.5f:.5f,.5f);
            var rt=art.rectTransform;
            rt.anchorMin=new Vector2((x-size/2)/width,1-(y+size/2)/height);
            rt.anchorMax=new Vector2((x+size/2)/width,1-(y-size/2)/height);
            rt.offsetMin=rt.offsetMax=Vector2.zero;
        }

        void Update()
        {
            if(!(lights||snow) || Time.unscaledTime<nextFrame) return;
            nextFrame=Time.unscaledTime+1f/30;
            SetVerticesDirty();
        }

        Vector2 Point(float x,float y) => new Vector2(bounds.xMin+x*scale.x,bounds.yMax-y*scale.y);

        void Box(VertexHelper vh,float x,float y,float w,float h,Color c)
        {
            int n=vh.currentVertCount;
            vh.AddVert(Point(x,y),c,Vector2.zero); vh.AddVert(Point(x+w,y),c,Vector2.zero);
            vh.AddVert(Point(x+w,y+h),c,Vector2.zero); vh.AddVert(Point(x,y+h),c,Vector2.zero);
            vh.AddTriangle(n,n+1,n+2); vh.AddTriangle(n,n+2,n+3);
        }

        void Spot(VertexHelper vh,float x,float y,float radius,Color c,bool fade=true)
        {
            int n=vh.currentVertCount;
            vh.AddVert(Point(x,y),c,Vector2.zero);
            if(fade)c.a=0;
            for(int i=0;i<Circle.Length;i++)
            {
                var p=Circle[i]*radius;
                vh.AddVert(Point(x+p.x,y+p.y),c,Vector2.zero);
                vh.AddTriangle(n,n+1+i,n+1+(i+1)%Circle.Length);
            }
        }

        void Strand(VertexHelper vh,float x,float y,float dx,float dy,int count,int seed,float time)
        {
            Box(vh,x,y,dx+1.4f,dy+1.4f,new Color(.91f,.64f,.32f,.58f));
            for(int i=0;i<count;i++)
            {
                float t=(i+.5f)/count, u=x+t*dx, v=y+t*dy;
                float k=seed+i*7.13f;
                float intensity=.18f+.82f*Mathf.SmoothStep(0,1,Mathf.PerlinNoise(k,time*(.65f+.32f*Mathf.Sin(k)))*1.5f-.24f);
                var glow=Gold; glow.a=.22f*intensity;
                Spot(vh,u,v,26,glow);
                glow.a=.26f*intensity;
                Spot(vh,u,v,15,glow);
                glow.a=.86f*intensity;
                Spot(vh,u,v,9,glow);
                Spot(vh,u,v,2.9f,new Color(1,.94f,.72f,.5f+.5f*intensity),false);
            }
        }

        void Side(VertexHelper vh,float x,float w,float time,int seed)
        {
            Box(vh,x,0,w,1080,new Color(.018f,.05f,.105f,.79f));
            if(!snow || w<16) return;
            int count=Mathf.Clamp(Mathf.RoundToInt(w*.14f),3,48);
            for(int i=0;i<count;i++)
            {
                float k=seed+i*17.71f;
                float u=x+8+(w-16)*(.5f+.39f*Mathf.Sin(k*1.3f)+.1f*Mathf.Sin(k+time*.56f));
                float v=Mathf.Repeat(i*391.2f+seed+time*(30+14*Mathf.Cos(k)),1080);
                float radius=2.7f+1.9f*Mathf.Sin(k);
                var tint=new Color(.83f,.91f,1,.54f+.29f*Mathf.Cos(time+k));
                Spot(vh,u,v,radius*1.25f,tint);
                if(radius>4)
                {
                    for(int j=1;j<12;j+=3)
                        Spot(vh,u+Circle[j].x*3,v+Circle[j].y*3,1.8f,tint);
                    Box(vh,u-.55f,v-radius,1.1f,2*radius,tint);
                    Box(vh,u-radius,v-.55f,2*radius,1.1f,tint);
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            bounds=rectTransform.rect;
            if(bounds.width<=0 || bounds.height<=0)return;
            float time=Time.unscaledTime;
            if(margin)
            {
                scale=Vector2.one*(bounds.height/1080);
                Side(vh,0,bounds.width/scale.x,time,transform.parent.GetSiblingIndex()*113+81);
                return;
            }
            scale=new Vector2(bounds.width/1920,bounds.height/1080);
            Side(vh,0,146,time,13); Side(vh,1774,146,time,203);
            if(!lights)return;
            Strand(vh,230,194,1460,0,23,7,time);
            Strand(vh,230,1040,1460,0,23,37,time);
            Strand(vh,163,274,0,692,10,67,time);
            Strand(vh,1757,274,0,692,10,97,time);
        }
    }
}
