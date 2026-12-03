using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    public enum PremiumCueStyle { None,Thunder,Nebula,Flame,Illustrated,Photon,Blossom,Frost,VioletSpark,Scarlet,Emerald,CobraRig,Sapphire,Tiger,Azure,Phoenix }
    public static class PremiumCueDesign
    {
        public static PremiumCueStyle Style(string key)
        {
            if(key==DailyCueArt.Prefix+"VioletStorm")return PremiumCueStyle.VioletSpark;
            if(key==DailyCueArt.Prefix+"ScarletHeart")return PremiumCueStyle.Scarlet;
            if(key==DailyCueArt.Prefix+"EmeraldWyrm")return PremiumCueStyle.Emerald;
            if(key==DailyCueArt.Prefix+"CobraSovereign")return PremiumCueStyle.CobraRig;
            if(key==DailyCueArt.Prefix+"AzureDragon")return PremiumCueStyle.Azure;
            if(key==DailyCueArt.Prefix+"PhoenixRebirth")return PremiumCueStyle.Phoenix;
            if(key==DailyCueArt.Prefix+"GoldenTiger")return PremiumCueStyle.Tiger;
            if(key==DailyCueArt.Prefix+"SapphirePrism")return PremiumCueStyle.Sapphire;
            if(key==DailyCueArt.Prefix+"FrostBloom")return PremiumCueStyle.Frost;
            if(key==DailyCueArt.Prefix+"PhotonEdge")return PremiumCueStyle.Photon;
            if(key==DailyCueArt.Prefix+"BlossomEntwine")return PremiumCueStyle.Blossom;
            if(DailyCueArt.Contains(key))return PremiumCueStyle.Illustrated;
            switch(key){case "Gameplay/PremiumCues/ThunderGod":return PremiumCueStyle.Thunder;case "Gameplay/PremiumCues/Nebula":return PremiumCueStyle.Nebula;case "Gameplay/PremiumCues/CrimsonFlame":return PremiumCueStyle.Flame;default:return PremiumCueStyle.None;}
        }
        public static Color Tint(PremiumCueStyle style)=>style==PremiumCueStyle.Blossom?new Color(.55f,.85f,.25f):style==PremiumCueStyle.Photon?new Color(.12f,.88f,1):style==PremiumCueStyle.Thunder?new Color(.15f,.7f,1):style==PremiumCueStyle.Nebula?new Color(.7f,.25f,1):new Color(1,.28f,.025f);
    }

    // Canonical positions: X=0 is the butt, X=1 the tip; Y is measured in cue lengths.
    // No UnityEngine.Random calls: cosmetic animation must never alter the shot random stream.
    public sealed class CueEffectGeometry
    {
        public readonly List<Vector3> Vertices=new List<Vector3>(5000);
        public readonly List<Color> Colors=new List<Color>(5000);
        public readonly List<int> Indices=new List<int>(10000);
        static float Frac(float x)=>x-Mathf.Floor(x);
        static float Seed(int i)=>Frac(Mathf.Sin(i*127.1f+31.7f)*43758.5453f);
        void Triangle(Vector2 a,Vector2 b,Vector2 c,Color ca,Color cb,Color cc)
        {
            int n=Vertices.Count;Vertices.Add(a);Vertices.Add(b);Vertices.Add(c);Colors.Add(ca);Colors.Add(cb);Colors.Add(cc);Indices.Add(n);Indices.Add(n+1);Indices.Add(n+2);
        }
        void Strip(Vector2 a,Vector2 b,float width,Color color)
        {
            var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*width;
            // Layered low-alpha halo around a narrow bright core.
            Quad(a-n*5,b-n*5,b+n*5,a+n*5,new Color(color.r,color.g,color.b,color.a*.035f));
            Quad(a-n*2.7f,b-n*2.7f,b+n*2.7f,a+n*2.7f,new Color(color.r,color.g,color.b,color.a*.13f));
            var core=Color.Lerp(color,Color.white,.45f);core.a=color.a;Quad(a-n*.6f,b-n*.6f,b+n*.6f,a+n*.6f,core);
        }
        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color){Triangle(a,b,c,color,color,color);Triangle(a,c,d,color,color,color);}
        void Dot(Vector2 p,float radius,Color color)
        {
            var edge=new Color(color.r,color.g,color.b,0);
            for(int i=0;i<8;i++){float a=i*Mathf.PI*.25f,b=(i+1)*Mathf.PI*.25f;Triangle(p,p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,p+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,color,edge,edge);}
        }
        public void Build(PremiumCueStyle style,float time,float strength,float charge=-1)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();if(style==PremiumCueStyle.None||style==PremiumCueStyle.Illustrated||style==PremiumCueStyle.CobraRig||CreatureCueProfile.Supports(style))return;
            strength=Mathf.Clamp01(strength);var tint=PremiumCueDesign.Tint(style);tint.a=.65f+strength*.35f;
            if(CueEnergyPalette.Supports(style)){BuildVioletSpark(time,style);return;}
            if(style==PremiumCueStyle.Frost||style==PremiumCueStyle.Sapphire){BuildFrost(time,strength,style==PremiumCueStyle.Sapphire);return;}
            if(style==PremiumCueStyle.Blossom)
            {
                BuildBlossom(time,charge<0?strength:Mathf.Clamp01(charge));return;
            }
            if(style==PremiumCueStyle.Photon)
            {
                float bladePulse=.72f+.12f*Mathf.Sin(time*2.5f);
                Strip(new Vector2(.35f,0),new Vector2(.985f,0),.0018f+strength*.0015f,new Color(.1f,.8f,1,bladePulse*.55f));
                // Narrow packets travel from the emitter towards the striking tip.
                for(int i=0;i<5;i++)
                {
                    float phase=Frac(time*(.25f+strength*.75f)+i*.2f);
                    float x=Mathf.Lerp(.35f,.98f,phase),tail=Mathf.Max(.35f,x-(.035f+strength*.035f));
                    var c=new Color(.55f,1,1,Mathf.Sin(phase*Mathf.PI)*(.15f+strength*.65f));
                    Strip(new Vector2(tail,0),new Vector2(x,0),.002f+strength*.0016f,c);
                }
                return;
            }
            if(style==PremiumCueStyle.Thunder)
            {
                for(int arc=0;arc<3;arc++)
                {
                    var last=new Vector2(.04f,0);int tick=Mathf.FloorToInt(time*13);
                    for(int j=1;j<=38;j++){float u=j/38f;float wave=(Seed(j+arc*59+tick*137)-.5f)*(.04f+strength*.025f);var next=new Vector2(.04f+u*.91f,wave);Strip(last,next,.0009f+strength*.0006f,tint);last=next;}
                }
                for(int j=0;j<30;j++){float life=Frac(time*(.5f+Seed(j)*.6f)+Seed(j+33));var p=new Vector2(Seed(j+11)*.9f,Mathf.Sin(j*12.1f)*life*.065f);var c=Color.Lerp(tint,Color.white,.65f);c.a=(1-life)*.85f;Dot(p,.003f,c);}
            }
            else if(style==PremiumCueStyle.Nebula)
            {
                for(int ribbon=0;ribbon<2;ribbon++)
                {
                    var color=ribbon==0?tint:new Color(.15f,.8f,1,.8f);Vector2 last=Vector2.zero;
                    for(int j=0;j<=72;j++){float u=j/72f;float phase=u*18-time*2.7f+ribbon*Mathf.PI;var next=new Vector2(.04f+u*.89f,Mathf.Sin(phase)*.048f*(1-u*.35f));if(j>0)Strip(last,next,.0013f+strength*.0007f,color);last=next;}
                }
                for(int j=0;j<42;j++){float phase=time*(.6f+Seed(j)) + j*3.3f;var p=new Vector2(.04f+Seed(j+8)*.9f,Mathf.Sin(phase)*(.018f+Seed(j+71)*.055f));var c=Color.Lerp(tint,Color.white,Seed(j+9));c.a=.3f+.7f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(phase*2)),4);Dot(p,.002f+Seed(j)*.002f,c);}
            }
            else
            {
                for(int flame=0;flame<22;flame++)
                {
                    float x=.025f+Seed(flame+6)*.79f,side=flame%2==0?1:-1;var last=new Vector2(x,0);
                    for(int j=1;j<=10;j++){float u=j/10f;float sway=Mathf.Sin(time*5+flame*2+u*4);var next=new Vector2(x+u*(.075f+Seed(flame)*.05f),side*(u*(1-u*.4f)*(.035f+Seed(flame+31)*.035f)+sway*u*.01f));var c=Color.Lerp(new Color(1,.8f,.13f,1),new Color(1,.05f,0,0),u);Strip(last,next,.0028f*(1-u)+.0003f,c);last=next;}
                }
                for(int j=0;j<40;j++){float life=Frac(time*(.28f+Seed(j)*.45f)+Seed(j+13));var c=new Color(1,.32f+Seed(j)*.5f,.04f,(1-life)*.9f);Dot(new Vector2(.03f+Seed(j+1)*.82f+life*.08f,(j%2==0?1:-1)*life*.09f),.002f+Seed(j)*.0017f,c);}
            }
            // The core pulses independently from the body texture.
            float pulse=1+Mathf.Sin(time*3)*.15f;Dot(new Vector2(.075f,0),(.022f+strength*.01f)*pulse,new Color(tint.r,tint.g,tint.b,.42f));
        }

        public void BuildPhotonStrike(float age,float power,bool contact)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();
            if(age<0 || age>=.22f)return;
            float fade=Mathf.Pow(1-age/.22f,2);
            if(!contact)
            {
                for(int i=1;i<=3;i++)
                {
                    float offset=(.008f+i*.009f)*(1+age*2);
                    Strip(new Vector2(.35f-offset,0),new Vector2(.985f-offset,0),.002f+i*.0007f,
                        new Color(.12f,.8f,1,fade*(.25f+power*.2f)/(i+1)));
                }
                return;
            }
            float radius=.003f+age*.045f;
            for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                Strip(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,
                    .00045f,new Color(.35f,.95f,1,fade*.65f));
            }
            Dot(Vector2.zero,.009f+power*.003f,new Color(.7f,1,1,fade*.9f));
        }

        void Petal(Vector2 center,float angle,float length,float width,Color color)
        {
            var along=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));var across=new Vector2(-along.y,along.x);
            var light=Color.Lerp(color,Color.white,.25f);light.a=color.a;
            for(int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*.2f,b=(i+1)*Mathf.PI*.2f;
                Triangle(center,center+along*(Mathf.Cos(a)*length)+across*(Mathf.Sin(a)*width),
                    center+along*(Mathf.Cos(b)*length)+across*(Mathf.Sin(b)*width),light,color,color);
            }
        }
        void BuildBlossom(float time,float power)
        {
            // Original painted leaves/flowers move in the body shader. Do not draw substitute silhouettes.
            if(power>.01f)
            {
                for(int i=0;i<4;i++)
                {
                    float x=.12f+Frac(time*(.4f+power*.4f)+i*.25f)*.8f;
                    Dot(new Vector2(x,Mathf.Sin(x*25)*.004f),.0012f+power*.0009f,new Color(.69f,1,.35f,power*.4f));
                }
            }
        }
        public void BuildBlossomStrike(float age,float power)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();
            if(age<0||age>=.65f)return;
            int count=3+Mathf.RoundToInt(Mathf.Clamp01(power)*2);
            float t=age/.65f,fade=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.45f)/.55f));
            for(int i=0;i<count;i++)
            {
                float side=i%2==0?1:-1;
                var p=new Vector2((.008f+i*.003f)*t,
                    side*(.009f+i*.003f)*Mathf.Sin(t*Mathf.PI*.75f)+Mathf.Sin(t*7+i)*t*.002f);
                Petal(p,i*1.7f+age*(i%2==0?4:-3),.0045f,.0025f*(.65f+.35f*Mathf.Cos(age*6+i)),
                    new Color(1,.58f+i*.045f,.72f+i*.025f,fade*.9f));
            }
        }
        void BuildVioletSpark(float time,PremiumCueStyle style)
        {
            const float duration=.2f,interval=1.6f;
            int cycle=Mathf.FloorToInt(time/interval);float age=time-cycle*interval;
            if(age<0||age>=duration)return;
            float start=CueEnergyPalette.Start(style);
            float progress=age/duration,head=Mathf.Lerp(start,.976f,progress);
            float tail=Mathf.Max(start,head-.09f);
            int tick=Mathf.FloorToInt(age*90);
            Vector2 Point(int index)
            {
                float t=index/8f,x=Mathf.Lerp(tail,head,t);
                float bend=(Seed(index+cycle*73+tick*29)-.5f)*.008f;
                return new Vector2(x,bend*Mathf.Sin(t*Mathf.PI));
            }
            float fade=Mathf.Min(1,age/.012f)*Mathf.Min(1,(duration-age)/.012f);
            var previous=Point(0);
            for(int j=1;j<=8;j++)
            {
                var next=Point(j);
                var tint=CueEnergyPalette.Spark(style);tint.a=fade*.95f;
                Strip(previous,next,.0009f,tint);previous=next;
            }
        }
        void BuildFrost(float time,float strength,bool sapphire=false)
        {
            // Independent round ice motes flow towards the tip, with no connecting bars.
            for(int i=0;i<5;i++)
            {
                float phase=Frac(time*(.22f+Seed(i+65)*.13f)+Seed(i+81));
                float x=Mathf.Lerp(.045f,.985f,phase);
                float y=0;
                float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01(phase/.1f))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((phase-.85f)/.15f)));
                float radius=.0027f+Seed(i+101)*.0015f;
                var center=new Vector2(x,y);
                Dot(center,radius*2.4f,new Color(sapphire?.12f:.2f,sapphire?.45f:.65f,1,fade*.23f));
                Dot(center,radius,new Color(sapphire?.3f:.65f,sapphire?.7f:.94f,1,fade*(.7f+strength*.2f)));
            }
            for(int i=0;i<11;i++)
            {
                float pulse=Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*(2.1f+Seed(i)*1.5f)+Seed(i+41)*6.28f)),8);
                float x=.045f+Seed(i+8)*.91f,y=(Seed(i+21)-.5f)*.026f;
                var c=new Color(sapphire?.35f:.7f,sapphire?.72f:.94f,1,pulse*.9f);float radius=.003f+pulse*.003f;
                Strip(new Vector2(x-radius,y),new Vector2(x+radius,y),.00055f,c);
                Strip(new Vector2(x,y-radius),new Vector2(x,y+radius),.00055f,c);
                Dot(new Vector2(x,y),radius*1.8f,new Color(.3f,.8f,1,pulse*.35f));
            }
        }
        public void BuildFallingFrost(float age,float phase)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();
            if(age<0||age>=1.8f)return;
            float t=age/1.8f;
            float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.12f))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.55f)/.45f)));
            var center=new Vector2(Mathf.Sin(age*3+phase)*.009f*t,-(.018f*t+.042f*t*t));
            float radius=.0065f,angle=phase+age*.8f;
            var color=new Color(.65f,.9f,1,fade*.85f);
            // Six radial arms with paired crystalline branches, rather than a solid hexagon.
            for(int i=0;i<6;i++)
            {
                float a=angle+i*Mathf.PI/3;var arm=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                var across=new Vector2(-arm.y,arm.x);
                Strip(center,center+arm*radius,.0003f,color);
                var joint=center+arm*(radius*.57f);
                Strip(joint,joint-arm*(radius*.23f)+across*(radius*.23f),.00024f,color);
                Strip(joint,joint-arm*(radius*.23f)-across*(radius*.23f),.00024f,color);
            }
        }
        public void BuildFallingBlossom(float age,float phase)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();
            if(age<0||age>=1.8f)return;
            float t=age/1.8f;
            float alpha=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.12f))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.55f)/.45f)));
            var position=new Vector2(Mathf.Sin(age*3.4f+phase)*.007f*t,-(.018f*t+.042f*t*t));
            Petal(position,phase+age*1.8f,.0055f,.003f*(.7f+.3f*Mathf.Cos(age*4+phase)),new Color(1,.7f,.79f,alpha*.88f));
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PremiumCuePreview:MaskableGraphic
    {
        public PremiumCueStyle Style;
        public float Strength=.7f;
        public float PreviewTime=-1;
        readonly CueEffectGeometry geometry=new CueEffectGeometry();
        readonly CueEffectGeometry previewPetals=new CueEffectGeometry();
        static Material glow;
        static int glowUsers;
        bool usesGlow;
        public static PremiumCuePreview Attach(RawImage image,string key)
        {
            var style=PremiumCueDesign.Style(key);if(style==PremiumCueStyle.None || style==PremiumCueStyle.Illustrated || !image)return null;
            var node=new GameObject("AnimatedCueEffects",typeof(RectTransform),typeof(CanvasRenderer));node.transform.SetParent(image.transform,false);
            var rect=(RectTransform)node.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var effect=node.AddComponent<PremiumCuePreview>();effect.Style=style;effect.raycastTarget=false;
            if(CreatureCueProfile.Supports(style)){TigerCuePreviewAnimation.Apply(image,style);return effect;}
            if(style==PremiumCueStyle.CobraRig)CobraRigPreviewAnimation.Apply(image);
            if(CueEnergyPalette.Supports(style))VioletEnergyPreviewAnimation.Apply(image,style);
            if(style==PremiumCueStyle.Frost)FrostCuePreviewArtwork.Apply(image);
            if(style==PremiumCueStyle.Blossom){BlossomCuePreviewAnimation.Apply(image);return effect;}
            if(style==PremiumCueStyle.Sapphire)return effect;
            if(!glow){var shader=Resources.Load<Shader>("Gameplay/PremiumCues/PremiumCueUI");if(shader)glow=new Material(shader){hideFlags=HideFlags.HideAndDontSave};}
            if(glow){effect.material=glow;effect.usesGlow=true;glowUsers++;}return effect;
        }
        protected override void OnDestroy()
        {
            base.OnDestroy();if(!usesGlow)return;glowUsers--;
            if(glowUsers<=0 && glow){if(Application.isPlaying)Destroy(glow);else DestroyImmediate(glow);glow=null;glowUsers=0;}
        }
        void Update(){SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;float time=PreviewTime>=0?PreviewTime:Time.unscaledTime;
            geometry.Build(Style,time,Strength);
            void Append(CueEffectGeometry source,Vector2 offset,float side)
            {
                int first=vh.currentVertCount;var vertex=UIVertex.simpleVert;
                for(int i=0;i<source.Vertices.Count;i++)
                {
                    var p=source.Vertices[i];p=new Vector3(p.x+offset.x,p.y*side+offset.y,0);
                    vertex.position=new Vector3(r.xMin+p.x*r.width,r.center.y+p.y*r.width,0);vertex.color=source.Colors[i];vertex.uv0=new Vector2(.5f,.5f);vh.AddVert(vertex);
                }
                for(int i=0;i<source.Indices.Count;i+=3)vh.AddTriangle(first+source.Indices[i],first+source.Indices[i+1],first+source.Indices[i+2]);
            }
            Append(geometry,Vector2.zero,1);
            if(Style==PremiumCueStyle.Blossom||Style==PremiumCueStyle.Frost)for(int i=0;i<(Style==PremiumCueStyle.Frost?8:4);i++)
            {
                int cycle=Mathf.FloorToInt(time/PremiumCueWorld.BlossomPetalCycle);float started=PremiumCueWorld.FallingStart(Style,cycle,i);
                if(time<started){cycle--;if(cycle<0)continue;started=PremiumCueWorld.FallingStart(Style,cycle,i);}
                int flower=PremiumCueWorld.BlossomFlowerIndex(cycle,i);
                float x=PremiumCueWorld.FallingSource(Style,flower);
                float side=(i+cycle)%2==0?1:-1;
                if(Style==PremiumCueStyle.Frost)previewPetals.BuildFallingFrost(time-started,PremiumCueWorld.BlossomPetalPhase(cycle,i));
                else previewPetals.BuildFallingBlossom(time-started,PremiumCueWorld.BlossomPetalPhase(cycle,i));
                Append(previewPetals,new Vector2(x,.008f),-side);
            }
        }
    }
}
