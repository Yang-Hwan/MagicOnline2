using System.Collections.Generic;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Prack.BackSys.ChartData;
using Assets.Scripts.Prack.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        sealed class ArenaCard
        {
            public RectTransform Root,Swing;
            public Graphic Blue,Gold;
            public RawImage Entrance;
            public GameObject GuideBadge;

            public RawImage TierBadge;
            public string ImageBinding;
            public Graphic Entry;
            public Button HitArea;
            public TMP_Text Title,Status,Prize,Rules,Goal,Time,Finish,Action;
            public int Logical=int.MinValue,Index=-1;
            public bool Selected;
        }
        readonly List<ArenaCard> arenaCards=new List<ArenaCard>();
        ArenaSnapCarousel arenaCarousel;
        Texture2D arenaAtlas;
        Sprite arenaBlueFrame;
        Material arenaSelectionMaterial;
        ArenaRoundedGraphic Rounded(string name,Transform parent,Rect area,float radius,Color tint)
        {
            var graphic=Node(name,parent,area.x,area.y,area.width,area.height).gameObject.AddComponent<ArenaRoundedGraphic>();
            graphic.Radius=radius;graphic.color=tint;graphic.raycastTarget=false;return graphic;
        }
        RawImage ApprovedArenaArt(string name,Transform parent,Rect area,Rect source)
        {
            var texture=Resources.Load<Texture2D>("Menu/Arenas/ApprovedControls");
            var image=Art(name,parent,texture,area.x,area.y,area.width,area.height);
            image.uvRect=new Rect(source.x/1672,1-(source.y+source.height)/941,source.width/1672,source.height/941);
            return image;
        }
        Image ArenaFrame(Transform parent,bool gold)
        {
            if(!arenaAtlas)arenaAtlas=Resources.Load<Texture2D>("Menu/Arenas/Cards");
            var sprite=arenaBlueFrame;
            if(!sprite){
                var r=new Rect(96,110,514,790);
                sprite=Sprite.Create(arenaAtlas,new Rect(r.x,1254-r.y-r.height,r.width,r.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(35,140,35,285));
                arenaBlueFrame=sprite;
            }
            var image=Node(gold?"Selected Sign":"Blue Sign",parent,0,0,320,587).gameObject.AddComponent<Image>();
            if(gold) {
                if(!arenaSelectionMaterial)arenaSelectionMaterial=new Material(Resources.Load<Shader>("Menu/Arenas/SelectionFrame"));
                image.material=arenaSelectionMaterial;
                var glow=image.gameObject.AddComponent<Outline>();glow.effectColor=new Color(1,.72f,.05f,.30f);glow.effectDistance=new Vector2(1.5f,1.5f);
            }
            image.sprite=sprite;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=1.6f;image.raycastTarget=false;return image;
        }
        RawImage ArenaArt(string name,Transform parent,Rect area,Rect source)
        {
            if(!arenaAtlas)arenaAtlas=Resources.Load<Texture2D>("Menu/Arenas/Cards");
            var image=Art(name,parent,arenaAtlas,area.x,area.y,area.width,area.height);
            image.uvRect=new Rect(source.x/1254,1-(source.y+source.height)/1254,source.width/1254,source.height/1254);
            return image;
        }
        void BuildArenaCarousel()
        {
            arenaCards.Clear();
            var scene=Resources.Load<Texture2D>("Menu/Arenas/Backdrop");
            if(scene)backplate.texture=scene;
            // Clip at the screen bounds only. The foreground wall's real alpha silhouette
            // determines which parts of the moving signs show through the broken opening.
            var viewport=Node("Arena Carousel",body,0,143,Width,692);
            viewport.gameObject.AddComponent<RectMask2D>();
            var touch=viewport.gameObject.AddComponent<Image>();touch.color=Color.clear;
            arenaCarousel=viewport.gameObject.AddComponent<ArenaSnapCarousel>();
            for(int i=0;i<5;i++)arenaCards.Add(CreateArenaCard(viewport,i));
            var foreground=Resources.Load<Texture2D>("Menu/Arenas/Foreground");
            if(foreground)
            {
                var wall=Art("Foreground Broken Wall",body,foreground,0,130,Width,705);
                wall.uvRect=new Rect(0,1-835f/941,1,705f/941);
                wall.raycastTarget=true;wall.gameObject.AddComponent<ArenaWallHitBlocker>();
            }
            if(BackendChart.skillMatchData.Count==0)
                Text("NoArena",body,"현재 입장 가능한 경기장이 없습니다.",480,420,710,80,30,Color.white);
            arenaCarousel.Changed=PositionArenaCards;
            arenaCarousel.Initialize(BackendChart.skillMatchData.Count,selectedHall);
        }
        ArenaCard CreateArenaCard(Transform parent,int slot)
        {
            var c=new ArenaCard();
            c.Root=Node("Hanging Arena "+slot,parent,0,0,320,649);
            c.Root.pivot=new Vector2(.5f,1);
            // Rail slider stays level; only the hook and the suspended sign swing below it.
            ArenaArt("Steel Slider",c.Root,new Rect(140,0,39,69),new Rect(320,12,63,110));
            c.Swing=Node("Suspended Sign",c.Root,160,62,320,587);c.Swing.pivot=new Vector2(.5f,1);
            c.Blue=ArenaFrame(c.Swing,false);c.Gold=ArenaFrame(c.Swing,true);
            var content=Node("Live Arena Information",c.Swing,0,-62,320,649);
            var badge=Rounded("Tier Badge Mask",content,new Rect(184,122,122,49),12,Color.white);
            badge.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            c.TierBadge=Art("Tier Badge",badge.transform,Resources.Load<Texture2D>("Menu/Arenas/TierBadges"),0,0,122,49);
            c.Title=Text("ArenaTitle",content,"",24,165,272,51,31,Color.white,autoSize:true);
            c.Title.textWrappingMode=TextWrappingModes.NoWrap;
            Rounded("Information Backing",content,new Rect(20,216,280,344),18,new Color(.015f,.05f,.09f));
            var entranceMask=Rounded("Entrance Mask",content,new Rect(20,216,280,174),18,Color.white);
            entranceMask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            c.Entrance=Art("Arena Entrance",entranceMask.transform,Resources.Load<Texture2D>("Menu/Arenas/Entrances"),0,0,280,174);
            c.GuideBadge=CreateGuideBadge(entranceMask.transform);
            Box("Presence Backing",content,20,390,280,28,new Color(.015f,.06f,.10f));
            c.Status=Text("ArenaPresence",content,"",30,390,260,28,20,Color.white,autoSize:true);
            TMP_Text Row(string label,float y,out TMP_Text value)
            {
                var caption=Text("Label"+label,content,label,34,y,106,29,22,Color.white,TextAlignmentOptions.Left);
                value=Text("Value"+label,content,"",139,y,145,29,24,Color.white,TextAlignmentOptions.Right,true);
                value.textWrappingMode=TextWrappingModes.NoWrap;
                Box("Divider",content,34,y+29,250,1,new Color(.27f,.51f,.62f,.5f));
                return caption;
            }
            Row("규칙",422,out c.Rules);Row("목표",451,out c.Goal);Row("제한시간",480,out c.Time);
            Rounded("Fee Outline",content,new Rect(20,516,280,44),22,new Color(.30f,.49f,.60f));
            Rounded("Fee Backing",content,new Rect(22,518,276,40),20,new Color(.015f,.05f,.09f));
            Text("Fee Caption",content,"입장",34,521,48,34,23,Yellow);
            ApprovedArenaArt("Fee Coin",content,new Rect(86,523,30,30),new Rect(437,691,37,36));
            c.Prize=Text("Value입장",content,"",120,521,164,34,23,Color.white,TextAlignmentOptions.Right,true);
            c.Finish=Text("ArenaFinish",content,"",35,445,250,32,23,new Color(.7f,.94f,1),autoSize:true);
            var entryMask=Rounded("Entry Mask",content,new Rect(20,566,280,64),32,Color.white);
            entryMask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            c.Entry=ApprovedArenaArt("Entry Artwork",entryMask.transform,new Rect(0,0,280,64),new Rect(343,737,280,64));
            // Button covers the sign, so a tap anywhere on a side card brings it to centre.
            var hit=Hit("ArenaAction"+slot,content,0,80,320,559,()=>
            {
                if(!arenaCarousel || c.Index<0)return;
                if(!arenaCarousel.Settled || c.Logical!=arenaCarousel.Target)arenaCarousel.SnapTo(c.Logical);
                else if(c.Index<BackendChart.skillMatchData.Count)EnterArena(BackendChart.skillMatchData[c.Index]);
            });
            c.HitArea=hit;
            hit.transition=UnityEngine.UI.Selectable.Transition.None;
            hit.targetGraphic.color=Color.clear;
            return c;
        }
        GameObject CreateGuideBadge(Transform photo)
        {
            var badge=Rounded("Guide Limit Badge",photo,new Rect(7,128,196,40),20,new Color(1,.79f,.16f)).rectTransform;
            var ink=new Color(.035f,.04f,.055f);
            Rounded("Backing",badge,new Rect(2,2,192,36),18,ink);
            Rounded("Sight",badge,new Rect(14,8,24,24),12,Color.white);
            Rounded("Sight Center",badge,new Rect(16,10,20,20),10,ink);
            Box("Top",badge,25,5,2,7,Color.white);
            Box("Bottom",badge,25,28,2,7,Color.white);
            Box("Left",badge,11,19,7,2,Color.white);
            Box("Right",badge,34,19,7,2,Color.white);
            var slash=Rounded("Slash",badge,new Rect(0,0,38,4),2,new Color(1,.09f,.1f)).rectTransform;
            slash.pivot=new Vector2(.5f,.5f);
            slash.anchoredPosition=new Vector2(26,-20);
            slash.localRotation=Quaternion.Euler(0,0,42);
            Text("Guide Limit Label",badge,"조준선 제한",45,0,141,40,24,new Color(1,.96f,.81f)).fontStyle|=FontStyles.Italic;
            return badge.gameObject;
        }
        void BindArenaCard(ArenaCard c)
        {
            if(c.Index<0 || c.Index>=BackendChart.skillMatchData.Count)return;
            var hall=BackendChart.skillMatchData[c.Index];
            int tier=Mathf.Clamp(hall.ArenaTier,0,4);
            c.GuideBadge.SetActive(MatchEquipmentRuntime.IsGuideRestricted(hall.ArenaTier));
            var crop=new[]{new Rect(245,194,124,52),new Rect(580,194,125,52),new Rect(915,194,126,52),new Rect(1250,194,127,52),new Rect(1571,192,145,54)}[tier];
            c.TierBadge.uvRect=new Rect(crop.x/1752,1-(crop.y+crop.height)/897,crop.width/1752,crop.height/897);
            string imageBinding=hall.HallIdx+":"+tier+":"+hall.ArenaImage;
            if(c.ImageBinding!=imageBinding) {
                c.ImageBinding=imageBinding;
                c.Entrance.texture=Resources.Load<Texture2D>("Menu/Arenas/Entrances");
                float ratio=c.Entrance.texture.width/(c.Entrance.texture.height*.2f),boxRatio=280f/174;
                float w=ratio>boxRatio?boxRatio/ratio:1,h=ratio>boxRatio?1:ratio/boxRatio;
                c.Entrance.uvRect=new Rect((1-w)/2,1-(tier+1)*.2f+(1-h)*.1f,w,h*.2f);
                if(!string.IsNullOrEmpty(hall.ArenaImage) && System.Text.RegularExpressions.Regex.IsMatch(hall.ArenaImage,@"^/arena-images/[0-4]-2\.png$")) {
                    var alternate=Resources.Load<Texture2D>("Menu/Arenas/Alternates/"+System.IO.Path.GetFileNameWithoutExtension(hall.ArenaImage));
                    if(alternate) {
                        c.Entrance.texture=alternate;
                        float aspect=(float)alternate.width/alternate.height;
                        float cw=aspect>boxRatio?boxRatio/aspect:1,ch=aspect>boxRatio?1:aspect/boxRatio;
                        c.Entrance.uvRect=new Rect((1-cw)/2,(1-ch)/2,cw,ch);
                    }
                }
                else if(Application.isPlaying && !string.IsNullOrEmpty(hall.ArenaImage))
                    StartCoroutine(LoadArenaImage(c,hall.ArenaImage,imageBinding));
            }
            c.Title.text=hall.HallName;
            bool connected = !Application.isPlaying || arenaReady;
            c.Status.text = !connected
                ? (arenaRetrying ? "서버 재연결 중…" : "서버 연결 중…")
                : roomCounts.TryGetValue(hall.HallIdx,out int count) ? $"접속자 {count:N0}명" : "접속자 확인 중";
            c.HitArea.interactable = !c.Selected || connected;
            c.Entry.color = connected ? Color.white : new Color(1,1,1,.35f);
            c.Prize.text=$"{hall.PrizeCoin:N0} 코인";
            c.Rules.text=$"{hall.MatchBall}구";c.Goal.text=$"{hall.TargetHit}개";c.Time.text=$"{hall.MatchTotMin}분";
            // Finish rules remain active in play; omit this row from the arena card.
            c.Finish.text="";
            c.Finish.gameObject.SetActive(false);
            // Side cards can still be tapped to centre them; entry is shown only when settled.
            c.Entry.gameObject.SetActive(c.Selected);
        }
        System.Collections.IEnumerator LoadArenaImage(ArenaCard card,string key,string binding)
        {
            // Images stay on the configured game server; never send credentials to an image host.
            if(!System.Text.RegularExpressions.Regex.IsMatch(key,@"^/shop-images/uploads/[a-f0-9]{64}\.png$"))yield break;
            using(var request=UnityEngine.Networking.UnityWebRequestTexture.GetTexture(GameApiClient.BaseUrl.TrimEnd('/')+key)) {
                request.timeout=10;
                yield return request.SendWebRequest();
                if(request.result!=UnityEngine.Networking.UnityWebRequest.Result.Success)yield break;
                var texture=UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
                if(!card.Entrance || card.ImageBinding!=binding){Destroy(texture);yield break;}
                shopTextures.Add(texture);card.Entrance.texture=texture;
                // Centre-crop to the entrance window without stretching the uploaded artwork.
                float ratio=(float)texture.width/texture.height,boxRatio=280f/174;
                float w=ratio>boxRatio?boxRatio/ratio:1,h=ratio>boxRatio?1:ratio/boxRatio;
                card.Entrance.uvRect=new Rect((1-w)/2,(1-h)/2,w,h);
            }
        }
        void PositionArenaCards()
        {
            if(!arenaCarousel || CurrentPage!=2)return;
            int count=BackendChart.skillMatchData.Count;
            if(count!=arenaCarousel.Count)
            {
                arenaCarousel.Initialize(count,Mathf.Clamp(selectedHall,0,Mathf.Max(0,count-1)));return;
            }
            int anchor=Mathf.RoundToInt(arenaCarousel.Position);
            for(int i=0;i<arenaCards.Count;i++)
            {
                var c=arenaCards[i];int logical=anchor+i-2;
                bool visible=count>0 && (arenaCarousel.Loop || logical>=0 && logical<count);
                c.Root.gameObject.SetActive(visible);if(!visible)continue;
                int index=arenaCarousel.Index(logical);
                bool chosen=arenaCarousel.Settled && logical==arenaCarousel.Target;
                bool rebind=c.Index!=index || c.Selected!=chosen;
                c.Logical=logical;c.Index=index;c.Selected=chosen;
                float distance=logical-arenaCarousel.Position;
                c.Root.anchoredPosition=new Vector2(Width*.5f+distance*ArenaSnapCarousel.Pitch,0);
                c.Swing.localRotation=Quaternion.Euler(0,0,arenaCarousel.Sway*(1-Mathf.Min(.3f,Mathf.Abs(distance)*.12f)));
                float glow=Mathf.SmoothStep(0,1,1-Mathf.Clamp01(Mathf.Abs(distance)));
                c.Gold.color=new Color(1,1,1,glow);
                if(rebind)BindArenaCard(c);
            }
            int page=arenaCarousel.Index(arenaCarousel.Target);
            if(arenaCarousel.Settled && page>=0)selectedHall=page;
        }
        void RefreshArenaCards()
        {
            if(CurrentPage!=2 || !arenaCarousel)return;
            PositionArenaCards();
            foreach(var card in arenaCards)if(card.Root.gameObject.activeSelf)BindArenaCard(card);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArenaRoundedGraphic : MaskableGraphic
    {
        public float Radius=18;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;float radius=Mathf.Min(Radius,Mathf.Min(r.width,r.height)*.5f);
            vh.AddVert(r.center,color,Vector2.zero);
            for(int corner=0;corner<4;corner++) {
                var centre=new Vector2(corner<2?r.xMax-radius:r.xMin+radius,corner==0||corner==3?r.yMin+radius:r.yMax-radius);
                for(int step=0;step<=12;step++) {
                    float a=(-90+corner*90+step*7.5f)*Mathf.Deg2Rad;
                    vh.AddVert(centre+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,color,Vector2.zero);
                }
            }
            for(int i=0;i<52;i++)vh.AddTriangle(0,i+1,(i+1)%52+1);
        }
    }

    // Radius follows half the button height, so both ends remain true semicircles.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArenaEntryCapsuleGraphic : MaskableGraphic
    {
        public bool UseTint;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect=rectTransform.rect;
            float radius=Mathf.Min(rect.width,rect.height)*.5f;
            if(radius<=0)return;
            const int steps=24;
            Color Paint(float y)
            {
                var tint=Color.Lerp(new Color(1,.65f,.035f),new Color(1,.95f,.24f),Mathf.InverseLerp(rect.yMin,rect.yMax,y));
                if(UseTint)tint=Color.Lerp(color*.65f,color,Mathf.InverseLerp(rect.yMin,rect.yMax,y));
                tint.a=color.a;return tint;
            }
            vh.AddVert(rect.center,Paint(rect.center.y),Vector2.zero);
            for(int side=0;side<2;side++)
            {
                float cx=side==0?rect.xMax-radius:rect.xMin+radius;
                for(int i=0;i<=steps;i++)
                {
                    float angle=(-90f+180f*side+180f*i/steps)*Mathf.Deg2Rad;
                    var point=new Vector2(cx+Mathf.Cos(angle)*radius,rect.center.y+Mathf.Sin(angle)*radius);
                    vh.AddVert(point,Paint(point.y),Vector2.zero);
                }
            }
            int perimeter=2*(steps+1);
            for(int i=0;i<perimeter;i++)vh.AddTriangle(0,i+1,(i+1)%perimeter+1);
            // Deterministic spray flecks and angled paint scratches, contained by the capsule.
            // Keep the centre quiet for the black entry label; no per-frame random flicker.
            float Noise(int seed)=>Mathf.Repeat(Mathf.Sin(seed*91.71f+13.3f)*43758.54f,1);
            bool Inside(Vector2 p)
            {
                float cx=Mathf.Clamp(p.x,rect.xMin+radius,rect.xMax-radius);
                return (p-new Vector2(cx,rect.center.y)).sqrMagnitude<(radius-1)*(radius-1);
            }
            void Mark(Vector2 a,Vector2 b,float halfWidth,Color tint)
            {
                var offset=new Vector2(-(b-a).y,(b-a).x).normalized*halfWidth;
                if(!Inside(a-offset)||!Inside(a+offset)||!Inside(b-offset)||!Inside(b+offset))return;
                int start=vh.currentVertCount;tint.a*=color.a;
                vh.AddVert(a-offset,tint,Vector2.zero);vh.AddVert(b-offset,tint,Vector2.zero);
                vh.AddVert(b+offset,tint,Vector2.zero);vh.AddVert(a+offset,tint,Vector2.zero);
                vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start+2,start+3,start);
            }
            for(int i=0;i<13;i++)
            {
                float u=(i+.5f)/13;
                var a=new Vector2(rect.xMin+rect.width*u,rect.yMin+rect.height*(i%2==0?.12f:.72f));
                var b=a+new Vector2(rect.height*.24f,rect.height*.17f);
                Mark(a,b,.6f+Noise(i)*1.1f,i%3==0?new Color(1,1,.62f,.34f):new Color(.57f,.29f,.015f,.16f));
            }
            for(int i=0;i<90;i++)
            {
                float u=Noise(i+100),v=Noise(i+300);
                var p=new Vector2(rect.xMin+u*rect.width,rect.yMin+v*rect.height);
                float quiet=u>.2f&&u<.8f&&v>.25f&&v<.75f?.35f:1;
                float size=.25f+Noise(i+500)*.65f;
                var tint=i%3==0?new Color(1,1,.65f,.28f*quiet):new Color(.43f,.25f,.015f,.19f*quiet);
                Mark(p,p+Vector2.right*size*2,size,tint);
            }
        }
    }

    // The foreground wall receives hits only outside its opening. Hidden cards cannot be tapped.
    public sealed class ArenaWallHitBlocker : MonoBehaviour,ICanvasRaycastFilter
    {
        public const float AlphaHitThreshold=.075f;
        Material opaqueWall;
        void Awake()
        {
            var shader=Resources.Load<Shader>("Menu/Arenas/OpaqueWall");
            if(!shader)return;
            opaqueWall=new Material(shader);
            GetComponent<RawImage>().material=opaqueWall;
        }
        void OnDestroy(){if(opaqueWall)Destroy(opaqueWall);}
        public bool IsRaycastLocationValid(Vector2 screenPoint,Camera camera)
        {
            var rect=(RectTransform)transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screenPoint,camera,out var p))return false;
            var image=GetComponent<RawImage>();
            var texture=image.texture as Texture2D;
            if(!texture || !texture.isReadable)return true;
            float u=(p.x-rect.rect.xMin)/rect.rect.width;
            float v=(p.y-rect.rect.yMin)/rect.rect.height;
            var uv=image.uvRect;
            // Match hit occlusion to the same irregular pixels that cover the cards.
            return texture.GetPixelBilinear(uv.x+u*uv.width,uv.y+v*uv.height).a>AlphaHitThreshold;
        }
    }
}
