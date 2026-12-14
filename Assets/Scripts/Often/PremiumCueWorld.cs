using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Assets.Scripts.Often
{
    public sealed class PremiumCueWorld:MonoBehaviour
    {
        Transform standard;
        Bounds bounds;
        Texture2D artwork;
        PremiumCueStyle style;
        bool steam;
        bool? replayFlip;
        Mesh body,effects;
        Material bodyMaterial,effectMaterial;
        readonly CueEffectGeometry geometry=new CueEffectGeometry();
        readonly CueEffectGeometry strikeGeometry=new CueEffectGeometry();
        readonly CueEffectGeometry fallingGeometry=new CueEffectGeometry();
        [System.Serializable] public struct FallingPetal {public float started,size,phase,side;public int flower;public Vector3 origin,right,up;}
        FallingPetal[] fallingPetals;
        readonly List<Vector3> positions=new List<Vector3>(5000);
        readonly List<Color> effectColors=new List<Color>(5000);
        readonly List<int> effectIndices=new List<int>(10000);
        float charge,flash=-100;
        float recentPower,strikePower;
        Vector3 strikeOrigin,strikeAxis,strikeSide,strikeContact;
        Camera cameraView;
        float visualTime;Vector3 visualNormal;Vector3? replayNormal;
        [System.Serializable] public sealed class ReplayState {public int orientationVersion;public bool flipU;public Bounds bounds;public PremiumCueStyle style;public float time,charge,flash;public Vector3 normal;public bool steam;
            public float strikePower;public Vector3 strikeOrigin,strikeAxis,strikeSide,strikeContact;public FallingPetal[] petals;}
        public Texture2D ReplayArtwork=>artwork;
        public ReplayState CaptureReplayState()=>new ReplayState{orientationVersion=1,flipU=DailyCueArt.PreviewUV(artwork).width<0,bounds=bounds,style=style,time=visualTime,charge=charge,flash=flash,normal=visualNormal,steam=steam,
            strikePower=strikePower,strikeOrigin=strikeOrigin,strikeAxis=strikeAxis,strikeSide=strikeSide,strikeContact=strikeContact,
            petals=fallingPetals==null?null:(FallingPetal[])fallingPetals.Clone()};
        public static PremiumCueWorld CreateReplay(GameObject node,Texture2D artwork,ReplayState state)
        {
            var cue=node.AddComponent<PremiumCueWorld>();cue.enabled=false;cue.standard=node.transform.parent;cue.bounds=state.bounds;cue.style=state.style;cue.artwork=artwork;
            cue.steam=state.steam || (artwork && (artwork.name==DailyCueArt.Prefix+"SteamLegend" || artwork.name=="SteamLegend"));
            cue.replayFlip=state.orientationVersion>0?state.flipU:LegacyTipOnLeft(artwork,state.style);
            cue.CreateVisuals();return cue;
        }
        // Older embedded PNGs lost the resource name that selected their UV orientation.
        // Only conventional illustrated cues use this fallback; animated designs retain their authored UVs.
        public static bool LegacyTipOnLeft(Texture2D texture,PremiumCueStyle cueStyle)
        {
            if(cueStyle!=PremiumCueStyle.Illustrated || !texture)return false;
            if(DailyCueArt.PreviewUV(texture).width<0)return true;
            if(!texture.isReadable)return false;
            var pixels=texture.GetPixels32();long left=0,right=0;
            int width=texture.width,height=texture.height;
            for(int x=width/12;x<width/4;x++)for(int y=0;y<height;y++) {
                left+=pixels[y*width+x].a;right+=pixels[y*width+width-1-x].a;
            }
            return left<right;
        }
        public void ApplyReplayState(ReplayState state){bounds=state.bounds;style=state.style;charge=state.charge;flash=state.flash;replayNormal=state.normal;
            strikePower=state.strikePower;strikeOrigin=state.strikeOrigin;strikeAxis=state.strikeAxis;strikeSide=state.strikeSide;strikeContact=state.strikeContact;
            fallingPetals=state.petals==null?null:(FallingPetal[])state.petals.Clone();UpdateGeometry(state.time);}
        public void SetCharge(float value){charge=Mathf.Clamp01(value);if(charge>0)recentPower=charge;}
        public static Vector3 SurfaceContact(Vector3 aim,Vector3 direction,Vector3 center,float radius)
        {
            var forward=direction.normalized;
            var offset=Vector3.ProjectOnPlane(aim-center,forward);
            return center+offset-forward*Mathf.Sqrt(Mathf.Max(0,radius*radius-offset.sqrMagnitude));
        }
        public void Strike(Vector3? contact=null)
        {
            UpdateGeometry(Time.time);
            strikeOrigin=standard.TransformPoint(new Vector3(bounds.center.x,bounds.center.y,bounds.max.z));
            strikeAxis=standard.TransformVector(Vector3.back*bounds.size.z);
            strikeSide=Vector3.Cross(visualNormal,strikeAxis.normalized).normalized;
            if(strikeSide.sqrMagnitude<.5f)strikeSide=standard.right;
            strikeContact=contact??(strikeOrigin+strikeAxis);strikePower=recentPower;recentPower=0;
            flash=Time.time;charge=0;
            if(style==PremiumCueStyle.Thunder) GameAudio.Play(SoundCue.Spark,.3f);
            else if(style==PremiumCueStyle.Nebula) GameAudio.Play(SoundCue.Pulse,.3f);
            else if(style==PremiumCueStyle.Flame) GameAudio.Play(SoundCue.Flame,.3f);
        }
        public static PremiumCueWorld Equip(Transform slider,string key)
        {
            var style=PremiumCueDesign.Style(key);var standard=slider?slider.Find("Cue3D/Standard3DCue"):null;
            var image=DailyCueArt.Load(key);var shader=Resources.Load<Shader>("Gameplay/PremiumCues/PremiumCue");
            if(style==PremiumCueStyle.None || !standard || !image || !shader)return null;
            var node=new GameObject("PremiumCue");node.layer=standard.gameObject.layer;node.transform.SetParent(standard,false);
            var cue=node.AddComponent<PremiumCueWorld>();cue.standard=standard;cue.bounds=standard.GetComponent<MeshFilter>().sharedMesh.bounds;cue.artwork=image;cue.style=style;
            cue.steam=key==DailyCueArt.Prefix+"SteamLegend";
            cue.CreateVisuals();
            standard.GetComponent<MeshRenderer>().enabled=false;cue.UpdateGeometry(0);return cue;
        }
        void CreateVisuals()
        {
            var shader=Resources.Load<Shader>("Gameplay/PremiumCues/PremiumCue");
            body=new Mesh{name="Premium cue body"};effects=new Mesh{name="Premium cue animated effects"};effects.MarkDynamic();body.MarkDynamic();
            var bodyShader=steam?Resources.Load<Shader>("Gameplay/PremiumCues/SteamCueWorld"):shader;
            if(CueEnergyPalette.Supports(style)||CueEnergyPalette.UsesGemSweep(style)||style==PremiumCueStyle.Pulsar||style==PremiumCueStyle.Ion)bodyShader=Resources.Load<Shader>("Gameplay/PremiumCues/VioletEnergyWorld");
            if(style==PremiumCueStyle.CobraRig)bodyShader=Resources.Load<Shader>("Gameplay/PremiumCues/CobraRigWorld");
            if(CreatureCueProfile.Supports(style))bodyShader=Resources.Load<Shader>("Gameplay/PremiumCues/TigerCueWorld");
            if(style==PremiumCueStyle.Frost)bodyShader=Resources.Load<Shader>("Gameplay/PremiumCues/FrostCueWorld");
            if(style==PremiumCueStyle.Photon)bodyShader=Resources.Load<Shader>("Gameplay/PremiumCues/PhotonCueWorld");
            if(style==PremiumCueStyle.Blossom)bodyShader=Resources.Load<Shader>("Gameplay/PremiumCues/BlossomCueWorld");
            bodyMaterial=new Material(bodyShader?bodyShader:shader){mainTexture=artwork};effectMaterial=new Material(shader);effectMaterial.SetFloat("_DstBlend",1);// Draw after opaque balls, before the transparent gameplay UI. Artwork must not be depth-occluded by balls.
            bodyMaterial.SetFloat("_ZTest",(float)CompareFunction.Always);bodyMaterial.renderQueue=2990;
            effectMaterial.SetFloat("_ZTest",(float)CompareFunction.Always);effectMaterial.renderQueue=2991;
            if(style==PremiumCueStyle.CobraRig)CobraRigAssets.Configure(bodyMaterial);
            if(CreatureCueProfile.Supports(style))CreatureCueProfile.Configure(bodyMaterial,style);
            if(CueEnergyPalette.Supports(style)||CueEnergyPalette.UsesGemSweep(style)||style==PremiumCueStyle.Pulsar||style==PremiumCueStyle.Ion)CueEnergyPalette.Configure(bodyMaterial,style);
            if(style==PremiumCueStyle.Pulsar||style==PremiumCueStyle.Inferno)bodyMaterial.SetFloat("_PulsarReverse",1);
            if(style==PremiumCueStyle.Blossom||style==PremiumCueStyle.Sapphire)effectMaterial.SetFloat("_DstBlend",10);
            Renderer("IllustratedBody",body,bodyMaterial);Renderer("MovingEffects",effects,effectMaterial);
        }
        void Renderer(string name,Mesh mesh,Material material)
        {
            var node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));node.layer=gameObject.layer;node.transform.SetParent(transform,false);node.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        public void Remove(){gameObject.SetActive(false);if(Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);}
        static float PetalNoise(int cycle,int salt)
        {
            unchecked
            {
                uint value=(uint)cycle*747796405u+(uint)salt*2891336453u+277803737u;
                value=(value^(value>>16))*2246822519u;value^=value>>13;
                return (value&0xffffff)/16777216f;
            }
        }
        public const float BlossomPetalCycle=3.4f;
        public static float BlossomPetalStart(int cycle,int slot)
        {
            float offset=slot==0?.08f:slot==1?.52f:slot==2?1.02f:2.25f;
            float jitter=slot==0?.1f:slot==1?.15f:.2f;
            return cycle*BlossomPetalCycle+offset+PetalNoise(cycle,slot+1)*jitter;
        }
        public static int BlossomFlowerIndex(int cycle,int slot)
        {
            // Favor the handle flowers while still sampling the entire painted cue.
            float pick=PetalNoise(cycle,slot+10);
            return pick<.5f?0:pick<.8f?1:pick<.92f?2:3;
        }
        public static float FallingStart(PremiumCueStyle style,int cycle,int slot)=>
            style==PremiumCueStyle.Frost?BlossomPetalStart(cycle,slot/2)+(slot%2)*.16f:BlossomPetalStart(cycle,slot);
        public static float FallingSource(PremiumCueStyle style,int flower)=>style==PremiumCueStyle.Frost?
            (flower==0?.05f:flower==1?.375f:flower==2?.56f:.76f):
            (flower==0?.164f:flower==1?.443f:flower==2?.64f:.815f);
        public static float BlossomPetalPhase(int cycle,int slot)=>PetalNoise(cycle,slot+25)*Mathf.PI*2;
        void LateUpdate(){UpdateGeometry(Time.time);}
        public void UpdateGeometry(float time)
        {
            if(!standard || !body)return;
            // Use the supplied frame time so replay seeking and pauses reproduce the same smoke and wheel positions.
            if(steam)bodyMaterial.SetFloat("_SteamTime",time);
            if(style==PremiumCueStyle.Photon){bodyMaterial.SetFloat("_PhotonTime",time);bodyMaterial.SetFloat("_Charge",charge);}
            if(CreatureCueProfile.Supports(style))bodyMaterial.SetFloat("_TigerTime",time);
            if(style==PremiumCueStyle.CobraRig)bodyMaterial.SetFloat("_CobraTime",time);
            if(CueEnergyPalette.Supports(style)||CueEnergyPalette.UsesGemSweep(style)||style==PremiumCueStyle.Pulsar||style==PremiumCueStyle.Ion)bodyMaterial.SetFloat("_VioletTime",time);
            if(style==PremiumCueStyle.Blossom){bodyMaterial.SetFloat("_BlossomTime",time);bodyMaterial.SetFloat("_Charge",charge);}
            if(!cameraView)cameraView=Camera.main;
            else if(!cameraView.isActiveAndEnabled){var main=Camera.main;if(main)cameraView=main;}
            var axis=standard.TransformVector(Vector3.back*bounds.size.z);float length=axis.magnitude;
            visualTime=time;var normal=replayNormal??(cameraView?cameraView.transform.forward:Vector3.down);visualNormal=normal;
            var side=Vector3.Cross(normal,axis.normalized).normalized;if(side.sqrMagnitude<.5f)side=standard.right;
            var origin=standard.TransformPoint(new Vector3(bounds.center.x,bounds.center.y,bounds.max.z));
            float half=artwork.height/(float)artwork.width*.5f;
            Vector3 Map(Vector3 p)=>standard.InverseTransformPoint(origin+axis*p.x+side*(p.y*length));
            float padding=style==PremiumCueStyle.CobraRig?1.8f:CreatureCueProfile.Supports(style)?1.2f:1;half*=padding;
            float left=style==PremiumCueStyle.CobraRig?-.02f:0;
            body.vertices=new[]{Map(new Vector3(left,-half)),Map(new Vector3(1,-half)),Map(new Vector3(1,half)),Map(new Vector3(left,half))};
            float uvMin=(1-padding)*.5f,uvMax=1-uvMin;body.uv=new[]{new Vector2(left,uvMin),new Vector2(1,uvMin),new Vector2(1,uvMax),new Vector2(left,uvMax)};body.colors=new[]{Color.white,Color.white,Color.white,Color.white};body.triangles=new[]{0,1,2,0,2,3};body.RecalculateBounds();
            // Legacy shop artwork has its tip on the left; geometry runs from grip to tip.
            if(style==PremiumCueStyle.Illustrated && (replayFlip??(DailyCueArt.PreviewUV(artwork).width<0)))
                body.uv=new[]{new Vector2(1,uvMin),new Vector2(0,uvMin),new Vector2(0,uvMax),new Vector2(1,uvMax)};
            float strength=Mathf.Clamp01(.25f+charge*.45f+Mathf.Max(0,1-(time-flash)*4)*.4f);
            geometry.Build(style,time,strength,charge);positions.Clear();effectColors.Clear();effectIndices.Clear();
            void Append(CueEffectGeometry source,System.Func<Vector3,Vector3> map)
            {
                int first=positions.Count;
                foreach(var p in source.Vertices)positions.Add(map(p));
                effectColors.AddRange(source.Colors);foreach(int index in source.Indices)effectIndices.Add(first+index);
            }
            Append(geometry,Map);
            if(style==PremiumCueStyle.Blossom||style==PremiumCueStyle.Frost)
            {
                int count=style==PremiumCueStyle.Frost?8:4;
                if(!replayNormal.HasValue)
                {
                    if(fallingPetals==null||fallingPetals.Length!=count)fallingPetals=new FallingPetal[count];
                    for(int i=0;i<count;i++)
                    {
                        int cycle=Mathf.FloorToInt(time/BlossomPetalCycle);
                        float started=FallingStart(style,cycle,i);
                        if(time<started){cycle--;if(cycle<0)continue;started=FallingStart(style,cycle,i);}
                        float age=time-started;
                        if(age<0||age>=1.8f||(fallingPetals[i].size>0&&fallingPetals[i].started==started))continue;
                        int flower=BlossomFlowerIndex(cycle,i);
                        float x=FallingSource(style,flower);
                        float driftSide=(i+cycle)%2==0?1:-1;
                        fallingPetals[i]=new FallingPetal{started=started,size=length,phase=BlossomPetalPhase(cycle,i),flower=flower,side=driftSide,
                            origin=origin+axis*x+side*(length*.008f),
                            right=axis.normalized,up=-side*driftSide};
                    }
                }
                if(fallingPetals!=null)foreach(var petal in fallingPetals)
                {
                    if(petal.size<=0)continue;
                    if(style==PremiumCueStyle.Frost)fallingGeometry.BuildFallingFrost(time-petal.started,petal.phase);
                    else fallingGeometry.BuildFallingBlossom(time-petal.started,petal.phase);
                    Append(fallingGeometry,p=>standard.InverseTransformPoint(petal.origin+(petal.right*p.x+petal.up*p.y)*petal.size));
                }
            }
            if(style==PremiumCueStyle.Photon && strikeAxis.sqrMagnitude>0)
            {
                float size=strikeAxis.magnitude;
                strikeGeometry.BuildPhotonStrike(time-flash,strikePower,false);
                Append(strikeGeometry,p=>standard.InverseTransformPoint(strikeOrigin+strikeAxis*p.x+strikeSide*(p.y*size)));
                strikeGeometry.BuildPhotonStrike(time-flash,strikePower,true);
                Append(strikeGeometry,p=>standard.InverseTransformPoint(strikeContact+strikeAxis*p.x+strikeSide*(p.y*size)));
            }
            if(style==PremiumCueStyle.Ion && strikeAxis.sqrMagnitude>0)
            {
                strikeGeometry.BuildIonStrike(time-flash,strikePower);
                Append(strikeGeometry,Map);
            }
            if(style==PremiumCueStyle.Blossom && strikeAxis.sqrMagnitude>0)
            {
                float size=strikeAxis.magnitude;
                strikeGeometry.BuildBlossomStrike(time-flash,strikePower);
                Append(strikeGeometry,p=>standard.InverseTransformPoint(strikeContact+strikeAxis*p.x+strikeSide*(p.y*size)));
            }
            effects.Clear();effects.SetVertices(positions);effects.SetColors(effectColors);effects.SetTriangles(effectIndices,0);effects.RecalculateBounds();
        }
        void OnDestroy()
        {
            Release(body);Release(effects);Release(bodyMaterial);Release(effectMaterial);
        }
        static void Release(Object o){if(!o)return;if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}
    }
}
