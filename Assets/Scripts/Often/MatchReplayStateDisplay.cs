using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Assets.Scripts.Sight.Surface.Pavilion;

namespace Assets.Scripts.Often
{
    // Creates only render components. Recorded events cannot execute game logic.
    public sealed class MatchReplayStateDisplay : IDisposable
    {
        sealed class Item {public ReplayVisualNode node;public GameObject go;public Graphic graphic;public Renderer renderer;public ParticleSystem particle;public CanvasGroup group;public MatchHudView hud;public PremiumCueWorld premium;public ReplayVisualState state;public bool initialized,excluded;public float hudAnchor,particleAnchor,particlePlayed=-1;public bool particleRestart;public float particleEmissionEnd=float.PositiveInfinity;}
        struct Change {public int frame,id;public ReplayVisualState state;public ReplayMaterialState material;public bool clock;public ReplayVisualParent parent;public float time,timeline;}
        readonly MatchReplayPresentation data;readonly MatchReplayAssets assets;readonly GameObject root;
        readonly Dictionary<int,Item> items=new Dictionary<int,Item>();readonly Dictionary<int,Material> materials=new Dictionary<int,Material>();
        readonly List<Change> changes=new List<Change>();readonly Dictionary<Behaviour,bool> hidden=new Dictionary<Behaviour,bool>();readonly Dictionary<Renderer,bool> hiddenRenderers=new Dictionary<Renderer,bool>();
        readonly Dictionary<int,List<ReplayVisualState>> motionTracks = new Dictionary<int,List<ReplayVisualState>>();
        public Transform AdditionalControls {get;set;}
        readonly Transform controls;int cursor,lastFrame=-1;
        float shaderTime,timelineTime;
        readonly Dictionary<string,Sprite> runtimeSprites=new Dictionary<string,Sprite>();readonly Dictionary<string,ReplaySpriteAsset> spriteAssets=new Dictionary<string,ReplaySpriteAsset>();readonly Dictionary<int,Texture2D> runtimeTextures=new Dictionary<int,Texture2D>();
        readonly Dictionary<string,string> parts=new Dictionary<string,string>();
        readonly List<(float time,ReplayShotClockBell bell)> alarmBells=new List<(float,ReplayShotClockBell)>();
        int alarmBellCursor;
        ShotClockAlarmSound alarmSound;
        readonly List<Item> alarmImages=new List<Item>();
        string Part(string value)=>value!=null&&value.StartsWith("@part:",StringComparison.Ordinal)?parts[value]:value;
        public Transform Root=>root.transform;
        public MatchReplayStateDisplay(Transform parent,MatchReplayPresentation data,Transform controls)
        {
            this.data=data;this.controls=controls;assets=MatchReplayAssets.Current;if(!assets)throw new InvalidOperationException("리플레이 에셋 목록이 없습니다.");
            root=new GameObject("Replay state presentation");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,parent.gameObject.scene);
            foreach(var e in data.events){
                if(e.kind=="shot-clock-bell"){
                    var bell=JsonUtility.FromJson<ReplayShotClockBell>(e.value);
                    if(bell!=null&&bell.stage>=0&&bell.stage<=2&&bell.volume>=0&&bell.volume<=1)alarmBells.Add((e.time,bell));
                }
                if(e.kind=="visual-sprite"){var sprite=JsonUtility.FromJson<ReplaySpriteAsset>(e.value);spriteAssets[sprite.id]=sprite;}
                else if(e.kind.StartsWith("visual-part:",StringComparison.Ordinal))parts[e.kind.Substring(12)]=e.value;
                if(e.kind=="visual-node"){var node=JsonUtility.FromJson<ReplayVisualNode>(e.value);if(items.ContainsKey(node.id))throw new InvalidOperationException("Duplicate replay visual node");items.Add(node.id,new Item{node=node});}
                else if(e.kind=="visual-parent"){var p=JsonUtility.FromJson<ReplayVisualParent>(e.value);changes.Add(new Change{frame=p.frame,id=p.id,parent=p});}
                else if(e.kind=="visual-state"){var s=JsonUtility.FromJson<ReplayVisualState>(e.value);changes.Add(new Change{frame=s.frame,id=s.id,state=s,timeline=e.time});}
                else if(e.kind.StartsWith("visual-material:",StringComparison.Ordinal)){var parts=e.kind.Split(':');changes.Add(new Change{frame=int.Parse(parts[2]),id=int.Parse(parts[1]),material=JsonUtility.FromJson<ReplayMaterialState>(e.value)});}
                else if(e.kind.StartsWith("visual-clock:",StringComparison.Ordinal))changes.Add(new Change{frame=int.Parse(e.kind.Substring(13)),clock=true,timeline=e.time,time=float.Parse(e.value,System.Globalization.CultureInfo.InvariantCulture)});
            }
            // Stable ordering preserves multiple state changes within one frame.
            var sorted=changes.OrderBy(c=>c.frame).ToArray();changes.Clear();changes.AddRange(sorted);
            foreach (var item in items.Values)
            {
                var ancestor = item; var visited = new HashSet<int>(); bool motion = false;
                while (ancestor != null && visited.Add(ancestor.node.id))
                {
                    string name = ancestor.node.name ?? "";
                    if (name == "ball_0" || name == "ball_1" || name == "ball_2" || name == "ball_3" || name.StartsWith("BallShadow", StringComparison.Ordinal)) { motion = true; break; }
                    ancestor = items.TryGetValue(ancestor.node.parent, out var parentNode) ? parentNode : null;
                }
                if (motion) motionTracks[item.node.id] = new List<ReplayVisualState>();
            }
            foreach (var change in changes)
                if (!change.clock && change.material == null && change.parent == null && motionTracks.TryGetValue(change.id, out var track)) track.Add(change.state);
            // Hide the private chooser in existing recordings as well as new ones.
            var menuParents=new HashSet<int>(items.Values.Where(v=>v.node.name=="EquippedChatMenu").Select(v=>v.node.parent));
            var pointParents=new HashSet<int>(items.Values.Where(v=>v.node.name=="PointBig").Select(v=>v.node.parent));
            foreach(var item in items.Values){
                var ancestor=item;var visited=new HashSet<int>();
                while(ancestor!=null&&visited.Add(ancestor.node.id)){
                    if(MatchReplayStateCapture.IsRemovedOverlay(ancestor.node.name)||MatchReplayStateCapture.IsPrivateMatchControl(ancestor.node.name)||ancestor.node.name=="BlindBack"&&pointParents.Contains(ancestor.node.parent)||ancestor.node.name=="Inning Score UI"||ancestor.node.name=="Replay Inning Controls"||ancestor.node.name=="EquippedChatMenu"||ancestor.node.name=="EquippedChatMenu Backdrop"||ancestor.node.name=="Modal Backdrop"&&menuParents.Contains(ancestor.node.parent)){item.excluded=true;break;}
                    ancestor=items.TryGetValue(ancestor.node.parent,out var parentNode)?parentNode:null;
                }
            }
            foreach(var item in items.Values.OrderBy(v=>v.node.id))Create(item);
            foreach(var item in items.Values){var n=item.node;if(n.parent>=0&&items.TryGetValue(n.parent,out var parentItem))item.go.transform.SetParent(parentItem.particle?parentItem.particle.transform:parentItem.go.transform,false);else item.go.transform.SetParent(root.transform,false);}
            foreach(var item in items.Values)
                if(item.particle && IsFlyingCoinEmitter(item)){
                    var main=item.particle.main;
                    main.startLifetime=Mathf.Max(2f,main.startLifetime.constantMax);
                }
            foreach(var item in items.Values)if(item.graphic is MatchHudArtGraphic art)art.Initialize(item.hud);
            foreach(var item in items.Values)if(item.particle&&!item.node.particleBuffer&&item.node.subEmitters!=null){var sub=item.particle.subEmitters;for(int i=0;i<item.node.subEmitters.Length;i++){int id=item.node.subEmitters[i];if(id>=0&&items.TryGetValue(id,out var emitter)&&emitter.particle)sub.SetSubEmitterSystem(i,emitter.particle);}}
            foreach(var item in items.Values)if(item.node.kind=="skinned"&&item.renderer is SkinnedMeshRenderer skin){var bones=item.node.bones??JsonUtility.FromJson<ReplayBones>(item.node.settings);skin.bones=Array.ConvertAll(bones.bones,id=>id>=0&&items.ContainsKey(id)?items[id].go.transform:null);skin.rootBone=bones.root>=0?items[bones.root].go.transform:null;}
            Suppress();
        }
        UnityEngine.Object Asset(string id){
            if(string.IsNullOrEmpty(id))return null;
            if(id.StartsWith("@texture:",StringComparison.Ordinal)){int at=int.Parse(id.Substring(9));if(at<0||at>=data.textures.Count)throw new InvalidOperationException("Missing runtime replay texture");if(!runtimeTextures.TryGetValue(at,out var texture)){texture=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!texture.LoadImage(data.textures[at]))throw new InvalidOperationException("Invalid runtime replay texture");runtimeTextures.Add(at,texture);}return texture;}
            if(id.StartsWith("@sprite:",StringComparison.Ordinal)){if(!runtimeSprites.TryGetValue(id,out var sprite)){var description=spriteAssets[id];sprite=Sprite.Create((Texture2D)Asset(description.texture),description.rect,description.pivot,description.pixelsPerUnit,0,SpriteMeshType.FullRect,description.border);runtimeSprites.Add(id,sprite);}return sprite;}
            return assets.Resolve(id);
        }
        bool IsFlyingCoinEmitter(Item item)=>item.node.kind=="particle" && item.node.name=="Root" &&
            items.TryGetValue(item.node.parent,out var parent) &&
            parent.node.name.StartsWith("CoinAni",StringComparison.Ordinal);
        void Create(Item item)
        {
            var n=item.node;bool ui=n.rectTransform||n.kind=="canvas"||n.kind=="text"||n.kind=="text-world"||n.kind=="image"||n.kind=="raw"||n.kind=="graphic"||n.kind=="elastic"||n.kind=="hud"||n.kind=="hud-art"||n.kind=="glow"||n.kind=="sparks";
            if(n.kind=="image"&&n.name=="Shot clock alarm sprite")alarmImages.Add(item);
            // A Local-scaled particle must own the recorded transform. An extra
            // identity-scale child ignores e.g. CoinAni/Root's authored 0.06 scale.
            item.go=n.kind=="particle"?UnityEngine.Object.Instantiate(assets.Particle(n.particle)):ui?new GameObject(n.name,typeof(RectTransform)):new GameObject(n.name);
            item.go.name=n.name;item.go.SetActive(false);item.go.layer=n.layer;
            // Custom Graphic subclasses do not consistently acquire inherited native
            // dependencies through AddComponent. Create the renderer before the Graphic.
            bool canvasGraphic=n.kind=="text"||n.kind=="image"||n.kind=="raw"||n.kind=="graphic"||
                n.kind=="elastic"||n.kind=="glow"||n.kind=="sparks"||n.kind=="hud"||n.kind=="hud-art";
            if(canvasGraphic && !item.go.GetComponent<CanvasRenderer>())item.go.AddComponent<CanvasRenderer>();
            if(n.sortingGroup){var group=item.go.AddComponent<SortingGroup>();group.sortingLayerID=n.sortingLayer;group.sortingOrder=n.groupOrder;}
            if(n.kind=="canvas"||n.hasCanvas){
                var settings=n.canvas??JsonUtility.FromJson<ReplayCanvasSettings>(n.settings);
                var canvas=item.go.AddComponent<Canvas>();canvas.renderMode=settings.world?RenderMode.WorldSpace:RenderMode.ScreenSpaceOverlay;canvas.overrideSorting=settings.overrideSorting;canvas.sortingOrder=n.sorting;canvas.sortingLayerID=settings.sortingLayer;canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.TexCoord2|AdditionalCanvasShaderChannels.TexCoord3;
                if(settings.root&&!settings.world){var scaler=item.go.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=settings.size;scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;}
            }
            if(n.kind=="text"||n.kind=="text-world"){
                TMP_Text text=n.kind=="text-world"?(TMP_Text)item.go.AddComponent<TextMeshPro>():item.go.AddComponent<TextMeshProUGUI>();text.font=Asset(n.asset) as TMP_FontAsset;
                var s=n.text??JsonUtility.FromJson<ReplayTextSettings>(n.settings);text.fontSize=s.textSize;text.fontStyle=(FontStyles)s.style;text.alignment=(TextAlignmentOptions)s.alignment;text.enableAutoSizing=s.auto;text.fontSizeMin=s.min;text.fontSizeMax=s.max;text.textWrappingMode=(TextWrappingModes)s.wrap;text.richText=s.rich;text.overflowMode=(TextOverflowModes)s.overflow;text.margin=s.margin;item.graphic=text;
            }
            else if(n.kind=="image"){var image=item.go.AddComponent<Image>();if(!string.IsNullOrEmpty(n.settings))JsonUtility.FromJsonOverwrite(n.settings,image);if(n.image!=null){var s=n.image;image.type=(Image.Type)s.type;image.fillMethod=(Image.FillMethod)s.fillMethod;image.fillOrigin=s.fillOrigin;image.fillClockwise=s.clockwise;image.preserveAspect=s.preserve;image.fillCenter=s.fillCenter;image.pixelsPerUnitMultiplier=s.pixelsPerUnit;}image.sprite=null;image.overrideSprite=null;image.material=null;item.graphic=image;}
            else if(n.kind=="raw"){var image=item.go.AddComponent<RawImage>();if(!string.IsNullOrEmpty(n.settings))JsonUtility.FromJsonOverwrite(n.settings,image);image.material=null;image.texture=null;item.graphic=image;}
            else if(n.kind=="graphic")item.graphic=item.go.AddComponent<RecordedMatchGraphic>();
            else if(n.kind=="elastic")item.graphic=item.go.AddComponent<ElasticControlGraphic>();
            else if(n.kind=="glow")item.graphic=item.go.AddComponent<MatchHudPortraitGlow>();
            else if(n.kind=="sparks")item.graphic=item.go.AddComponent<TechniqueSparkGraphic>();
            else if(n.kind=="hud"||n.kind=="hud-art"){
                item.hud=item.go.AddComponent<MatchHudView>();item.hud.enabled=false;
                if(n.kind=="hud"){var graphic=item.go.AddComponent<MatchHudGraphic>();graphic.Initialize(item.hud);item.graphic=graphic;}
                else item.graphic=item.go.AddComponent<MatchHudArtGraphic>();
            }
            else if(n.kind=="particle"){
                item.particle=item.go.GetComponent<ParticleSystem>();item.renderer=item.go.GetComponent<ParticleSystemRenderer>();item.particle.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var main=item.particle.main;main.playOnAwake=false;main.useUnscaledTime=false;main.stopAction=ParticleSystemStopAction.None;if(n.particleEvents||n.particleBuffer){if(n.particleEvents)main.simulationSpeed=1;main.simulationSpace=(ParticleSystemSimulationSpace)n.particleSpace;main.scalingMode=(ParticleSystemScalingMode)n.particleScaling;}var collision=item.particle.collision;collision.sendCollisionMessages=false;collision.colliderForce=0;
            }
            else if(n.kind=="sprite"){var sprite=item.go.AddComponent<SpriteRenderer>();if(n.sprite!=null){sprite.maskInteraction=(SpriteMaskInteraction)n.sprite.interaction;sprite.drawMode=(SpriteDrawMode)n.sprite.drawMode;sprite.size=n.sprite.size;sprite.sortingLayerID=n.sprite.sortingLayer;}item.renderer=sprite;}
            else if(n.kind=="sprite-mask"){var mask=item.go.AddComponent<SpriteMask>();if(n.sprite!=null){mask.isCustomRangeActive=n.sprite.customRange;mask.frontSortingLayerID=n.sprite.frontLayer;mask.frontSortingOrder=n.sprite.frontOrder;mask.backSortingLayerID=n.sprite.backLayer;mask.backSortingOrder=n.sprite.backOrder;}item.renderer=mask;}
            else if(n.kind=="line")item.renderer=item.go.AddComponent<LineRenderer>();
            else if(n.kind=="skinned"){var skin=item.go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=Asset(n.asset) as Mesh;item.renderer=skin;}
            else if(n.kind=="mesh"){item.go.AddComponent<MeshFilter>().sharedMesh=Asset(n.asset) as Mesh;item.renderer=item.go.AddComponent<MeshRenderer>();}
            if(item.renderer){item.renderer.sortingOrder=n.sorting;item.renderer.sortingLayerID=n.rendererLayer;}
            if(item.graphic){item.graphic.raycastTarget=false;if(item.graphic is MaskableGraphic safe)safe.onCullStateChanged=new MaskableGraphic.CullStateChangedEvent();if(n.mask)item.go.AddComponent<Mask>().showMaskGraphic=n.maskGraphic;if(n.rectMask)item.go.AddComponent<RectMask2D>();}
            else if(n.rectMask)item.go.AddComponent<RectMask2D>();
            item.group=item.go.AddComponent<CanvasGroup>();item.group.blocksRaycasts=false;item.group.interactable=false;
        }
        void Material(int id,ReplayMaterialState state)
        {
            if(!materials.TryGetValue(id,out var m)){var shader=assets.ResolveShader(state.shader);if(!shader)throw new InvalidOperationException("Replay shader missing: "+state.shader);m=new Material(shader);materials.Add(id,m);}
            m.shaderKeywords=state.keywords;
            for(int i=0;i<state.names.Length;i++){
                string name=state.names[i];if(!m.HasProperty(name))continue;var type=(ShaderPropertyType)state.types[i];var value=state.values[i];
                if(type==ShaderPropertyType.Texture){m.SetTexture(name,Asset(state.textureIds[i]) as Texture);m.SetTextureScale(name,new Vector2(value.x,value.y));m.SetTextureOffset(name,new Vector2(value.z,value.w));}
                else if(type==ShaderPropertyType.Color||type==ShaderPropertyType.Vector)m.SetVector(name,value);else m.SetFloat(name,value.x);
            }
        }
        void State(Item item,ReplayVisualState s,bool seeking,float time)
        {
            var t=item.go.transform;var old=item.state;item.go.SetActive(s.active&&!item.excluded);t.localPosition=s.position;t.localRotation=s.rotation;t.localScale=s.scale;
            var canvasSettings=item.node.canvas??(item.node.kind=="canvas"?JsonUtility.FromJson<ReplayCanvasSettings>(item.node.settings):null);
            bool rootCanvas=canvasSettings!=null&&canvasSettings.root&&!canvasSettings.world;
            if(t is RectTransform rect&&!rootCanvas){rect.anchorMin=s.anchorMin;rect.anchorMax=s.anchorMax;rect.pivot=s.pivot;rect.sizeDelta=s.size;rect.anchoredPosition=s.anchored;}
            if(rootCanvas){
                t.localScale=Vector3.one;
                // Inactive canvases are first discovered with Unity's temporary
                // 100x100 rect. Use the actual recorded frame dimensions instead.
                var scaler=item.go.GetComponent<CanvasScaler>();
                if(scaler && s.active && s.size.x>0 && s.size.y>0)
                    scaler.referenceResolution=s.size;
            }
            // Older archives contain an offset emitter inside the flying coin.
            // Its visible mesh must be centred on the recorded flight transform.
            if(IsFlyingCoinEmitter(item))
                t.localPosition=Vector3.zero;
            if(t.parent)t.SetSiblingIndex(Mathf.Clamp(s.sibling,0,t.parent.childCount-1));item.group.alpha=s.alpha;
            if(item.node.kind=="premium-cue"&&!string.IsNullOrEmpty(s.geometry)){var state=JsonUtility.FromJson<PremiumCueWorld.ReplayState>(Part(s.geometry));if(!item.premium)item.premium=PremiumCueWorld.CreateReplay(item.go,Asset(item.node.asset) as Texture2D,state);item.premium.ApplyReplayState(state);}
            var g=item.graphic;if(g){g.enabled=s.enabled;g.color=s.color;
                // World-space TextMeshPro uses MeshRenderer, not CanvasRenderer.
                if (!(g is TextMeshPro))
                {
                    var renderer = item.go.GetComponent<CanvasRenderer>();
                    if (!renderer) renderer = item.go.AddComponent<CanvasRenderer>();
                    renderer.SetColor(data.presentationVersion=="state-events-1"?Color.white:s.canvasTint);
                }
                if(g is TMP_Text text){
                    text.text=s.text??"";text.font=Asset(s.asset) as TMP_FontAsset;text.fontSize=s.fill;
                    if(item.node.name=="Held gauge percent" && int.TryParse(s.text,out int percent))
                        ElasticShotControls.ApplyHeldDigits(text,percent);
                }
                else if(g is Image image){image.sprite=Asset(s.asset) as Sprite;image.fillAmount=s.fill;}
                else if(g is RawImage raw){raw.texture=Asset(s.texture) as Texture;raw.uvRect=s.uv;}
                else if(g is ElasticControlGraphic elastic&&!string.IsNullOrEmpty(s.geometry)){JsonUtility.FromJsonOverwrite(Part(s.geometry),elastic);elastic.onCullStateChanged=new MaskableGraphic.CullStateChangedEvent();elastic.texture=Asset(s.texture) as Texture;elastic.raycastTarget=false;elastic.SetAllDirty();}
                else if(item.hud&&!string.IsNullOrEmpty(s.geometry)){if(!item.initialized||old.geometry!=s.geometry){item.hud.ApplyReplayVisual(Part(s.geometry));item.hudAnchor=time;}g.SetVerticesDirty();}
                else if(g is MatchHudPortraitGlow glow)glow.SetTime(s.fill);
                else if(g is TechniqueSparkGraphic sparks)sparks.SetTime(s.fill);
                else if(g is RecordedMatchGraphic recorded&&!string.IsNullOrEmpty(s.geometry)&&(!item.initialized||old.geometry!=s.geometry)){
                    var geo=JsonUtility.FromJson<ReplayLocalGeometry>(Part(s.geometry));var vertices=new UIVertex[geo.positions.Length];
                    for(int i=0;i<vertices.Length;i++){var v=UIVertex.simpleVert;v.position=geo.positions[i];if(geo.colors.Length==vertices.Length)v.color=geo.colors[i];if(geo.uv0.Length==vertices.Length)v.uv0=geo.uv0[i];if(geo.uv1.Length==vertices.Length)v.uv1=geo.uv1[i];if(geo.uv2.Length==vertices.Length)v.uv2=geo.uv2[i];if(geo.uv3.Length==vertices.Length)v.uv3=geo.uv3[i];vertices[i]=v;}
                    recorded.Set(new RecordedMatchGraphic.Geometry{vertices=vertices,triangles=geo.indices},recorded.material);
                }
            }
            if(item.renderer){item.renderer.enabled=s.enabled;
                if(item.renderer is SpriteRenderer sprite){sprite.sprite=Asset(s.asset) as Sprite;sprite.color=s.color;sprite.flipX=s.uv.x!=0;sprite.flipY=s.uv.y!=0;}
                if(item.renderer is SpriteMask mask){mask.sprite=Asset(s.asset) as Sprite;mask.alphaCutoff=s.fill;}
                if(item.renderer is LineRenderer line&&!string.IsNullOrEmpty(s.geometry)&&old.geometry!=s.geometry){var state=JsonUtility.FromJson<ReplayLine>(Part(s.geometry));line.useWorldSpace=state.world;line.positionCount=state.positions.Length;line.SetPositions(state.positions);line.widthMultiplier=state.width;line.widthCurve=state.widthCurve;line.colorGradient=state.color;}
            }
            if(item.particle&&item.node.particleEvents){
                if(!item.initialized||old.seed!=s.seed||s.particleTime<old.particleTime)item.particleEmissionEnd=float.PositiveInfinity;
                if(s.emitting)item.particleEmissionEnd=float.PositiveInfinity;
                else if(!item.initialized||old.emitting)item.particleEmissionEnd=s.particleTime;
                if(!item.initialized||old.particleTime!=s.particleTime||old.active!=s.active||old.enabled!=s.enabled||old.seed!=s.seed||old.emitting!=s.emitting){item.particleAnchor=time;item.particleRestart=seeking||!item.initialized||old.seed!=s.seed||!old.active||old.emitting!=s.emitting||s.particleTime<old.particleTime;}
            }
            else if(item.particle&&item.node.particleBuffer){var ps=item.particle;if(s.active&&s.enabled){if(!item.initialized||old.seed!=s.seed){ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);ps.useAutoRandomSeed=false;ps.randomSeed=s.seed;}var emission=ps.emission;emission.enabled=false;var sub=ps.subEmitters;sub.enabled=false;ps.Play(false);ps.Pause(false);ps.time=s.particleTime;if(!string.IsNullOrEmpty(s.particles))ReplayParticleBuffer.Apply(ps,Part(s.particles));else ps.Clear(false);}else ps.Clear(false);}
            else if(item.particle&&s.active&&s.enabled){var ps=item.particle;bool restart=!item.initialized||!old.active||!old.enabled||old.seed!=s.seed||s.particleTime<old.particleTime;
                if(restart){ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);ps.useAutoRandomSeed=false;ps.randomSeed=s.seed;}
                var emission=ps.emission;emission.enabled=s.emitting;
                ps.Simulate(restart?s.particleTime:Mathf.Max(0,s.particleTime-old.particleTime),false,restart,true);ps.Pause(false);
            }
            item.state=s;item.initialized=true;
        }
        public void Apply(int frame)
        {
            // Render frames between recorded samples only need InterpolateMotion.
            // Rebuilding materials/particles and rescanning the scene here causes
            // avoidable work at 60/120Hz while the archive itself is ~30Hz.
            if (frame == lastFrame) return;
            bool seeking=frame<lastFrame||frame>lastFrame+1;
            float previousTimeline=timelineTime;
            if(frame<lastFrame)alarmBellCursor=0;
            if(frame<lastFrame){cursor=0;foreach(var item in items.Values){item.go.SetActive(false);item.initialized=false;item.go.transform.SetParent(items.TryGetValue(item.node.parent,out var originalParent)?originalParent.go.transform:root.transform,false);}foreach(var m in materials.Values)MatchReplayDisplay.Release(m);materials.Clear();}
            while(cursor<changes.Count&&changes[cursor].frame<=frame){var change=changes[cursor++];if(change.clock){shaderTime=change.time;timelineTime=change.timeline;}else if(change.material!=null)Material(change.id,change.material);else if(items.TryGetValue(change.id,out var item)){if(change.parent!=null)item.go.transform.SetParent(items.TryGetValue(change.parent.parent,out var parentItem)?parentItem.go.transform:root.transform,false);else State(item,change.state,seeking,change.timeline);}}
            // Engine-owned clock uniforms reject material overrides. Visual
            // animations use their recorded clocks/particle state instead.
            foreach(var item in items.Values){
                if(item.node.materials==null)continue;var appearances=new List<Material>();foreach(int id in item.node.materials)if(id>=0&&materials.TryGetValue(id,out var material))appearances.Add(material);
                if(item.renderer&&item.state.material!=null&&item.state.material.StartsWith("world:",StringComparison.Ordinal)){appearances.Clear();foreach(string token in item.state.material.Substring(6).Split(','))if(int.TryParse(token,out int id)&&id>=0&&materials.TryGetValue(id,out var material))appearances.Add(material);}
                if(item.graphic&&int.TryParse(item.state.material,out int current)&&materials.TryGetValue(current,out var currentMaterial)){appearances.Clear();appearances.Add(currentMaterial);}
                // The leaf atlas uses the prefab's transparent queue and disabled depth
                // passes. Legacy material snapshots only contain shader properties.
                bool authoredLeaves=item.particle && item.node.particle.EndsWith("|deadLeaves_multi",StringComparison.Ordinal);
                if(item.renderer&&!(item.renderer is SpriteMask)&&!authoredLeaves)item.renderer.sharedMaterials=appearances.ToArray();
                if(item.graphic&&appearances.Count>0){if(item.graphic is TMP_Text text)text.fontSharedMaterial=appearances[0];else item.graphic.material=appearances[0];}
                if(item.graphic is RecordedMatchGraphic recorded)recorded.SetTexture(Asset(item.state.texture) as Texture);
            }
            foreach(var item in items.Values)if(item.hud&&item.node.proceduralHud&&item.initialized){item.hud.AdvanceReplayClock(timelineTime-item.hudAnchor);item.graphic.SetVerticesDirty();}
            foreach(var item in items.Values)if(item.particle&&item.node.particleEvents&&item.initialized){
                var ps=item.particle;var s=item.state;
                if(!s.active||!s.enabled){ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);item.particlePlayed=-1;continue;}
                var main=ps.main;float target=s.particleTime+Mathf.Max(0,timelineTime-item.particleAnchor)*item.node.particleSpeed;
                // Seek directly to visible decoration history; never resimulate minutes of looping sparks.
                float window=Mathf.Max(main.duration,main.startLifetime.constantMax)+main.duration;
                if(main.loop&&target>window)target=window+target%Mathf.Max(.01f,main.duration);
                else if(!main.loop)target=Mathf.Min(target,window);
                bool restart=seeking||item.particleRestart||item.particlePlayed<0||target<item.particlePlayed;
                // Paused systems can still contain live particles. Seed setters require
                // a full stop/clear; ordinary forward frames must retain their simulation.
                if(restart){ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);ps.useAutoRandomSeed=false;ps.randomSeed=s.seed;}
                var emission=ps.emission;emission.enabled=s.emitting;
                if(restart){
                    float emittingUntil=Mathf.Min(target,item.particleEmissionEnd);emission.enabled=true;ps.Simulate(emittingUntil,false,true,true);
                    emission.enabled=s.emitting;if(target>emittingUntil)ps.Simulate(target-emittingUntil,false,false,true);
                }else if(target>item.particlePlayed)ps.Simulate(target-item.particlePlayed,false,false,true);
                ps.Pause(false);item.particlePlayed=target;item.particleRestart=false;
            }
            if(seeking||lastFrame<0){if(alarmSound)alarmSound.Silence();while(alarmBellCursor<alarmBells.Count&&alarmBells[alarmBellCursor].time<=timelineTime)alarmBellCursor++;}
            else while(alarmBellCursor<alarmBells.Count&&alarmBells[alarmBellCursor].time<=timelineTime){
                var sound=alarmBells[alarmBellCursor++];if(sound.time<previousTimeline)continue;
                if(!alarmSound)alarmSound=root.AddComponent<ShotClockAlarmSound>();alarmSound.Bell(sound.bell.stage,sound.bell.volume);
            }
            if(alarmSound&&!alarmImages.Any(i=>i.initialized&&i.state.active&&i.state.enabled))alarmSound.Silence();
            lastFrame=frame;Suppress();
        }
        public void Suppress()
        {
            foreach(var go in root.scene.GetRootGameObjects()){
                foreach(var g in go.GetComponentsInChildren<Graphic>(true)){if((g.GetComponentInParent<UnityEngine.UI.Button>() is UnityEngine.UI.Button exitButton && exitButton.name=="BtnMatchEnd")||g.GetComponentInParent<GameplayViewport>()||g.transform.IsChildOf(root.transform)||controls&&g.transform.IsChildOf(controls)||AdditionalControls&&g.transform.IsChildOf(AdditionalControls))continue;if(!hidden.ContainsKey(g))hidden.Add(g,g.enabled);g.enabled=false;}
                foreach(var r in go.GetComponentsInChildren<Renderer>(true)){if(r.transform.IsChildOf(root.transform)||!MatchReplayVisualCapture.IsWorldEffect(r))continue;if(!hiddenRenderers.ContainsKey(r))hiddenRenderers.Add(r,r.enabled);r.enabled=false;}
            }
        }
        // Full archives contain separately recorded shadows and sometimes ball
        // child renderers. Keep them in phase with the live replay ball poses.
        public void InterpolateMotion(int frame, float blend)
        {
            blend = Mathf.Clamp01(blend);
            foreach (var pair in motionTracks)
            {
                var item = items[pair.Key]; if (!item.initialized || !item.go || !item.state.active) continue;
                var a = item.state; var t = item.go.transform;
                t.localPosition = a.position; t.localRotation = a.rotation;
                if (blend <= 0) continue;
                var track = pair.Value; int low = 0, high = track.Count;
                while (low < high) { int mid = (low+high)/2; if (track[mid].frame <= frame) low = mid+1; else high = mid; }
                if (low >= track.Count || track[low].frame != frame+1) continue;
                var b = track[low];
                if (!b.active || b.enabled != a.enabled || (b.position-a.position).sqrMagnitude > .16f) continue;
                t.localPosition = Vector3.Lerp(a.position,b.position,blend);
                t.localRotation = Quaternion.Slerp(a.rotation,b.rotation,blend);
            }
        }
        public void Dispose(){foreach(var pair in hidden)if(pair.Key)pair.Key.enabled=pair.Value;foreach(var pair in hiddenRenderers)if(pair.Key)pair.Key.enabled=pair.Value;MatchReplayDisplay.Release(root);foreach(var m in materials.Values)MatchReplayDisplay.Release(m);foreach(var s in runtimeSprites.Values)MatchReplayDisplay.Release(s);foreach(var t in runtimeTextures.Values)MatchReplayDisplay.Release(t);}
    }
}
