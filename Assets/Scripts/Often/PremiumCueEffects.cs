using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    public enum PremiumCueStyle { None,Thunder,Nebula,Flame,Illustrated,Photon,Blossom,Frost,VioletSpark,Scarlet,Emerald,CobraRig,Sapphire,Tiger,Azure,Phoenix,Olympian,Ocean,Infernal,Silver,Dark,Abyss,Pulsar,Ion,Inferno,Lunar,Celestial }
    public static class PremiumCueDesign
    {
        public static PremiumCueStyle Style(string key)
        {
            if(key==DailyCueArt.Prefix+"LunarMystique")return PremiumCueStyle.Lunar;
            if(key==DailyCueArt.Prefix+"CelestialGoddess")return PremiumCueStyle.Celestial;
            if(key==DailyCueArt.Prefix+"IonStriker")return PremiumCueStyle.Ion;
            if(key=="Gameplay/ShopCues/Inferno")return PremiumCueStyle.Inferno;
            if(key=="Gameplay/ShopCues/Pulsar")return PremiumCueStyle.Pulsar;
            if(key!=null&&key.StartsWith("Gameplay/ShopCues/",StringComparison.Ordinal))return PremiumCueStyle.Illustrated;
            if(key==DailyCueArt.Prefix+"AbyssalSoul")return PremiumCueStyle.Abyss;
            if(key==DailyCueArt.Prefix+"SilverCyborg")return PremiumCueStyle.Silver;
            if(key==DailyCueArt.Prefix+"DarkKnight")return PremiumCueStyle.Dark;
            if(key==DailyCueArt.Prefix+"OlympianThunder")return PremiumCueStyle.Olympian;
            if(key==DailyCueArt.Prefix+"OceanSovereign")return PremiumCueStyle.Ocean;
            if(key==DailyCueArt.Prefix+"InfernalDemon")return PremiumCueStyle.Infernal;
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
        public void Build(PremiumCueStyle style,float time,float strength,float charge=-1,bool includeTipFlow=true)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();if(style==PremiumCueStyle.None||style==PremiumCueStyle.Illustrated||style==PremiumCueStyle.Ion||style==PremiumCueStyle.CobraRig||CreatureCueProfile.Supports(style))return;
            strength=Mathf.Clamp01(strength);var tint=PremiumCueDesign.Tint(style);tint.a=.65f+strength*.35f;
            if(style==PremiumCueStyle.Abyss)
            {
                for(int i=0;i<6;i++)
                {
                    float period=2.6f+Seed(i+103)*1.8f;
                    float age=Frac((time+Seed(i+23)*period)/period)*period;
                    if(age>1.35f)continue;
                    float life=age/1.35f;
                    float x=(i<3?.04f:.30f)+Seed(i+71)*.055f;
                    float side=i%2==0?1:-1;
                    var p=new Vector2(x-life*.025f+Mathf.Sin(age*2.1f+i)*life*.004f,side*.038f-life*life*.027f);
                    float alpha=Mathf.Sin(life*Mathf.PI)*.35f;
                    Dot(p,.0027f*(1-life*.6f),new Color(.12f,1,.08f,alpha));
                    Dot(p,.0008f*(1-life*.6f),new Color(.7f,1,.38f,alpha));
                }
                return;
            }
            if(style==PremiumCueStyle.Inferno||style==PremiumCueStyle.Lunar||style==PremiumCueStyle.Celestial)return; // Lava glow is sampled from the original cracks by the body shader.
            if(style==PremiumCueStyle.Pulsar)
            {
                // Match Ocean's tip-directed flow, starting just ahead of Pulsar's glass grip.
                if(includeTipFlow)
                {
                    BuildVioletSpark(time,style);
                    BuildPhotonPackets(time,strength,CueEnergyPalette.Start(style),CueEnergyPalette.Spark(style),.25f);
                }
                return;
            }
            if(CueEnergyPalette.IsDischarge(style))
            {
                BuildOlympianDischarges(time);
                if(style!=PremiumCueStyle.Olympian)
                {
                    bool ocean=style==PremiumCueStyle.Ocean;
                    float center=CueEnergyPalette.DischargeGem(style).x;
                    float radiusScale=ocean?.72f:CueEnergyPalette.IsMetalDischarge(style)?.6f:.62f;
                    for(int i=0;i<Vertices.Count;i++)
                    {
                        var p=Vertices[i];
                        p.x=p.x<.3f?center+(p.x-.3f)*(center/.3f):center+(p.x-.3f)*((1-center)/.7f);
                        p.y=p.y*radiusScale+(ocean?-.000236f:style==PremiumCueStyle.Silver?0:style==PremiumCueStyle.Dark?.0004773f:-.000712f);Vertices[i]=p;
                        var c=Colors[i];bool core=c.r>.5f;
                        var tintColor=core?CueEnergyPalette.DischargeHighlight(style):CueEnergyPalette.DischargeTint(style);
                        tintColor.a=c.a;Colors[i]=tintColor;
                    }
                }
                if(includeTipFlow)
                {
                    BuildVioletSpark(time,style);
                    BuildPhotonPackets(time,strength,CueEnergyPalette.Start(style),CueEnergyPalette.Spark(style),(style==PremiumCueStyle.Ocean||CueEnergyPalette.IsMetalDischarge(style))?.25f:.5f);
                }
                return;
            }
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
            if(style==PremiumCueStyle.Thunder)return;
            if(style==PremiumCueStyle.Nebula)
            {
                for(int j=0;j<42;j++){float phase=time*(.6f+Seed(j)) + j*3.3f;var p=new Vector2(.04f+Seed(j+8)*.9f,Mathf.Sin(phase)*(.018f+Seed(j+71)*.055f));var c=Color.Lerp(tint,Color.white,Seed(j+9));c.a=.3f+.7f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(phase*2)),4);Dot(p,.002f+Seed(j)*.002f,c);}
            }
            else
            {
                for(int flame=0;flame<44;flame++)
                {
                    float x=.40f+Seed(flame+6)*.41f,side=flame%2==0?1:-1;var last=new Vector2(x,0);
                    for(int j=1;j<=10;j++){float u=j/10f;float sway=Mathf.Sin(time*5+flame*2+u*4);var next=new Vector2(x+u*(.0375f+Seed(flame)*.025f),side*(u*(1-u*.4f)*(.0175f+Seed(flame+31)*.0175f)+sway*u*.005f));var c=Color.Lerp(new Color(1,.8f,.13f,1),new Color(1,.05f,0,0),u);Strip(last,next,.0014f*(1-u)+.00015f,c);last=next;}
                }
                for(int j=0;j<40;j++){float life=Frac(time*(.28f+Seed(j)*.45f)+Seed(j+13));var c=new Color(1,.32f+Seed(j)*.5f,.04f,(1-life)*.9f);Dot(new Vector2(.40f+Seed(j+1)*.42f+life*.08f,(j%2==0?1:-1)*life*.09f),.002f+Seed(j)*.0017f,c);}
            }
            if(style==PremiumCueStyle.Flame)
            {
                // Small independent four-point glints around the gem; no handle flames.
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI*.25f;
                    float glintPulse=Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*(1.7f+Seed(i)*.7f)+i*2.3f)),7);
                    var p=new Vector2(.071f+Mathf.Cos(angle)*.041f,Mathf.Sin(angle)*.041f);
                    float size=.0015f+.004f*glintPulse;var c=new Color(1,.85f,.5f,glintPulse*.9f);
                    Strip(p-Vector2.right*size,p+Vector2.right*size,.00045f,c);
                    Strip(p-Vector2.up*size,p+Vector2.up*size,.00045f,c);
                    Dot(p,size*.25f,new Color(1,1,.9f,glintPulse));
                }
                return;
            }
            // The core pulses independently from the body texture.
            float pulse=1+Mathf.Sin(time*3)*.15f;Dot(new Vector2(.075f,0),(.022f+strength*.01f)*pulse,new Color(tint.r,tint.g,tint.b,.42f));
        }

        public void BuildIonStrike(float age,float power)
        {
            Vertices.Clear();Colors.Clear();Indices.Clear();
            if(age<0||age>=.14f)return;
            float fade=1-age/.14f;float size=(.004f+Mathf.Clamp01(power)*.003f)*(1+age*3);
            var tip=new Vector2(.984f,0);var color=new Color(.65f,.94f,1,fade*.9f);
            Dot(tip,size*.6f,color);
            Strip(tip-Vector2.right*size,tip+Vector2.right*size,.0007f*fade,color);
            Strip(tip-Vector2.up*size,tip+Vector2.up*size,.0007f*fade,color);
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
        public static int OlympianBurstCount(int window)=>1+Mathf.Min(3,Mathf.FloorToInt(Seed(window*239+1103)*4));
        public static float OlympianBurstStart(int window,int burst)
        {
            int count=OlympianBurstCount(window);
            // Random position within separated slots: each event fits inside its 2-second window.
            return window*2+(burst+.12f+Seed(window*349+burst*97+1709)*.43f)*(2f/count);
        }
        void BuildOlympianDischarges(float time)
        {
            int window=Mathf.FloorToInt(time/2);
            // One to four irregularly timed events per window, each with a small branching cluster.
            for(int burst=0;burst<OlympianBurstCount(window);burst++)
            {
                float age=time-OlympianBurstStart(window,burst);
                if(age<0||age>=.2f)continue;
                int seed=window*1543+burst*199;
                int trunks=OlympianTrunkCount(seed);
                for(int trunk=0;trunk<trunks;trunk++)
                    BuildOlympianWrap(age,seed+trunk*313,true,trunks==3&&trunk==2?.3f:-1);
            }
        }
        public static bool OlympianHasWrap(int window,int burst)=>true;
        public static int OlympianTrunkCount(int seed)=>1+Mathf.Min(2,Mathf.FloorToInt(Seed(seed+1201)*3));
        public static float OlympianWrapTurns(int seed)=>.5f+Seed(seed+941);
        public static Vector2 OlympianWrapRange(int seed)=>Seed(seed+5)<.5f?new Vector2(.27f,.035f):new Vector2(.33f,.635f);
        public static float OlympianWrapPhase(float t,float age,int seed)=>
            t*Mathf.PI*2*OlympianWrapTurns(seed)*(Seed(seed+977)<.5f?-1:1)+(Seed(seed+911)-.5f)*1.2f;
        // Radius of the illustrated cue in cue-length coordinates, from casing to narrow tip.
        public static float OlympianSurfaceRadius(float x)
        {
            if(x<.32f)return .045f;
            if(x<.46f)return Mathf.Lerp(.045f,.018f,(x-.32f)/.14f);
            return Mathf.Lerp(.018f,.006f,Mathf.Clamp01((x-.46f)/.51f));
        }
        public void BuildOlympianWrap(float age,int seed,bool includeBranches=true,float turnsOverride=-1)
        {
            if(age<0||age>=.2f)return;
            float fade=Mathf.Clamp01(age/.008f)*Mathf.Clamp01((.2f-age)/.025f);
            float growth=Mathf.Clamp01(age/.15f);
            var range=OlympianWrapRange(seed);
            float turns=turnsOverride>0?turnsOverride:OlympianWrapTurns(seed);
            if(turnsOverride>0)range.y=Mathf.Lerp(range.x,range.y,.42f);
            float Phase(float t)=>OlympianWrapPhase(t*turns/OlympianWrapTurns(seed),0,seed);
            float Noise(float t,int salt,int cells)
            {
                float u=t*cells;int i=Mathf.FloorToInt(u);
                return Mathf.Lerp(Seed(seed+salt+i*73),Seed(seed+salt+(i+1)*73),u-i)-.5f;
            }
            // Unevenly spaced, independently directed kinks avoid a repeating sawtooth pattern.
            int corners=Mathf.Max(12,Mathf.CeilToInt(Mathf.Abs(range.y-range.x)*145));
            var cornerTimes=new float[corners+1];
            for(int i=1;i<=corners;i++)cornerTimes[i]=cornerTimes[i-1]+.35f+Seed(seed+i*157+607)*1.65f;
            float totalSpacing=cornerTimes[corners];
            for(int i=1;i<=corners;i++)cornerTimes[i]/=totalSpacing;
            Vector2 Corner(int i)
            {
                float t=cornerTimes[i],x=Mathf.Lerp(range.x,range.y,t);
                float radius=OlympianSurfaceRadius(x)+.001f;
                float kink=(Seed(seed+i*113+419)<.5f?-1:1)*(.0007f+Seed(seed+i*71+503)*.0043f);
                return new Vector2(x,Mathf.Sin(Phase(t))*radius+kink*Mathf.Clamp01(t*20));
            }
            Vector2 Point(float t)
            {
                // Straight edges between fixed corners; never interpolate a smooth helix curve.
                int i=0;while(i<corners-1&&t>cornerTimes[i+1])i++;
                return Vector2.Lerp(Corner(i),Corner(i+1),Mathf.InverseLerp(cornerTimes[i],cornerTimes[i+1],t));
            }
            void DrawPath(Func<float,Vector2> point,Func<float,float> phase,int segments,float extent,float scale,int salt,float[] knots=null)
            {
                Vector2 Normal(float t)
                {
                    var tangent=(point(Mathf.Min(1,t+1f/segments))-point(Mathf.Max(0,t-1f/segments))).normalized;
                    return new Vector2(-tangent.y,tangent.x);
                }
                for(int i=0;i<segments;i++)
                {
                    float a=knots==null?i/(float)segments:knots[i];
                    float b=Mathf.Min(knots==null?(i+1)/(float)segments:knots[i+1],extent);
                    if(a>=extent)break;
                    float za=Mathf.Cos(phase(a)),zb=Mathf.Cos(phase(b));
                    if(za<=0&&zb<=0)continue;
                    if(za*zb<0)
                    {
                        float lo=a,hi=b;
                        for(int n=0;n<12;n++){float mid=(lo+hi)*.5f;if(Mathf.Cos(phase(mid))*za>0)lo=mid;else hi=mid;}
                        if(za<0)a=(lo+hi)*.5f;else b=(lo+hi)*.5f;
                    }
                    Color Glow(float t)
                    {
                        // Fade both the white core and blue halo towards each branch tip.
                        float tipFade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,1,t));
                        float growingTipFade=Mathf.Clamp01((extent-t)/.06f);
                        return new Color(.12f,.42f,1,fade*.65f*tipFade*growingTipFade
                            *(.65f+.3f*(Noise(t,salt,23)+.5f)));
                    }
                    // Broad, irregular swells remain visible between narrow necks.
                    // Keep the reduced maximum thickness; taper only at the very end.
                    float Width(float t)
                    {
                        float cell=t*12;int index=Mathf.FloorToInt(cell);
                        float Knot(int k)=>k%2==0?.7f+.3f*Seed(seed+salt+k*137):.12f+.16f*Seed(seed+salt+k*137);
                        float variation=Mathf.Lerp(Knot(index),Knot(index+1),cell-index);
                        float root=Mathf.Lerp(1,variation,Mathf.Clamp01(t*24));
                        return .0018f*root*Mathf.Lerp(1,.12f,Mathf.Clamp01((t-.84f)/.16f))*scale;
                    }
                    ElectricRibbon(point(a),point(b),Normal(a),Normal(b),Width(a),Width(b),Glow(a),Glow(b));
                }
            }
            DrawPath(Point,Phase,corners,growth,1,701,cornerTimes);
            if(!includeBranches)return;
            int count=OlympianSideBranches(seed);
            for(int fork=0;fork<count;fork++)
            {
                float attach=.12f+(fork+.25f+Seed(seed+fork*83+109)*.4f)*.65f/count;
                // Attach to a visible face so every trunk actually shows its smaller forks.
                if(Mathf.Cos(Phase(attach))<.45f)
                {
                    float desired=attach,best=10;
                    for(int n=1;n<80;n++)
                    {
                        float candidate=n/100f,distance=Mathf.Abs(candidate-desired);
                        if(Mathf.Cos(Phase(candidate))>.65f&&distance<best){attach=candidate;best=distance;}
                    }
                }
                if(growth<=attach)continue;
                float extent=Mathf.Clamp01((growth-attach)/.18f);
                var root=Point(attach);float phaseRoot=Phase(attach);
                // Half the previous branch length: 0.025–0.15 of the local circumference.
                float length=(.025f+.125f*Seed(seed+fork*97+173))*2*Mathf.PI*OlympianSurfaceRadius(root.x);
                float angle=Seed(seed+fork*113+41)*Mathf.PI*2;
                var branchCorners=new Vector2[4];branchCorners[0]=root;
                for(int corner=1;corner<4;corner++)
                {
                    float heading=angle+(Seed(seed+fork*181+corner*67)-.5f)*1.3f;
                    branchCorners[corner]=branchCorners[corner-1]+new Vector2(Mathf.Cos(heading),Mathf.Sin(heading))*(length/3);
                }
                // Forks spread outward on the visible face; they do not inherit the helix direction.
                float BranchPhase(float u)=>phaseRoot;
                Vector2 BranchPoint(float u)
                {
                    float v=Mathf.Clamp01(u)*3;int i=Mathf.Min(2,Mathf.FloorToInt(v));
                    return Vector2.Lerp(branchCorners[i],branchCorners[i+1],v-i);
                }
                DrawPath(BranchPoint,BranchPhase,3,extent,.5f,701);
            }
        }
        // Tapered white-hot core, blue sheath, and soft broad halo, independent of post-processing bloom.
        void ElectricStrip(Vector2 a,Vector2 b,float startWidth,float endWidth,Color tint)
        {
            var direction=(b-a).normalized;var normal=new Vector2(-direction.y,direction.x);
            ElectricRibbon(a,b,normal,normal,startWidth,endWidth,tint,tint);
        }
        void ElectricRibbon(Vector2 a,Vector2 b,Vector2 normalA,Vector2 normalB,float startWidth,float endWidth,Color tintA,Color tintB)
        {
            // Interpolated vertex alpha fades all the way to zero at the halo edge.
            // Flat stacked quads would leave visible polygon bands around the bolt.
            float Offset(int i)=>i==0?-6:i==1?-2:i==2?-.45f:i==3?.45f:i==4?2:6;
            Color Shade(int i,Color tint)
            {
                if(i==2||i==3)return new Color(.8f,.95f,1,tint.a);
                var c=tint;c.a*=i==0||i==5?0:.16f;return c;
            }
            for(int band=0;band<5;band++)
            {
                var al=a+normalA*startWidth*Offset(band);var ar=a+normalA*startWidth*Offset(band+1);
                var bl=b+normalB*endWidth*Offset(band);var br=b+normalB*endWidth*Offset(band+1);
                var lowA=Shade(band,tintA);var highA=Shade(band+1,tintA);
                var lowB=Shade(band,tintB);var highB=Shade(band+1,tintB);
                Triangle(al,bl,br,lowA,lowB,highB);Triangle(al,br,ar,lowA,highB,highA);
            }
        }
        // Also used by the editor regression check to verify the exact 0.2-second lifetime.
        public void BuildOlympianBolt(float age,int seed)
        {
            if(age<0||age>=.2f)return;
            float sign=Seed(seed+5)<.5f?-1:1,side=Seed(seed+29)<.5f?-1:1;
            var origin=new Vector2(.2944f+sign*.012f,side*.021f);
            var elbow=origin+new Vector2(sign*(.025f+Seed(seed+31)*.035f),side*(.022f+Seed(seed+37)*.025f));
            var end=new Vector2(origin.x+sign*(sign>0?.18f+Seed(seed+19)*.36f:.12f+Seed(seed+19)*.12f),elbow.y);
            float extension=Mathf.Clamp01(age/.035f);
            float fade=Mathf.Clamp01(age/.006f)*Mathf.Clamp01((.2f-age)/.055f);
            var tint=new Color(.12f,.42f,1,fade*(.85f+.15f*Mathf.Sin(age*97+seed)));
            int tick=Mathf.FloorToInt(age*45);
            int segments=28+Mathf.FloorToInt(Seed(seed+211)*12);
            var points=new Vector2[segments+1];
            float Noise(float t,int salt,int cells)
            {
                float u=t*cells;int n=Mathf.FloorToInt(u);
                return Mathf.Lerp(Seed(seed+salt+n*73+tick*137),Seed(seed+salt+(n+1)*73+tick*137),u-n)-.5f;
            }
            float Width(float t,int index)
            {
                // Local constrictions and bright knots: only the final few percent taper away.
                float irregular=.00065f+Seed(seed+index*97+tick*41)*.0011f;
                return irregular*Mathf.Lerp(1.2f,1,Mathf.Clamp01(t*5))*(.12f+.88f*Mathf.Clamp01((1-t)/.07f));
            }
            for(int i=0;i<=segments;i++)
            {
                float t=i/(float)segments*extension;
                // A broad outward excursion gradually turns into travel along the cue.
                float outward=1-Mathf.Pow(1-t,5);
                float x=Mathf.Lerp(origin.x,end.x,t);
                var center=new Vector2(x,Mathf.Lerp(origin.y,side*(OlympianSurfaceRadius(x)+.002f),outward));
                float envelope=Mathf.Sin(Mathf.Clamp01(t*5)*Mathf.PI*.5f);
                float coarse=Noise(t,401,7)*.007f;
                float fine=(Seed(seed+i*59+tick*109)-.5f)*(.002f+Seed(seed+i*17)*.003f);
                points[i]=center+new Vector2(sign*Noise(t,503,13)*.006f,coarse+fine)*envelope;
            }
            Vector2 Normal(int i)
            {
                var tangent=(points[Mathf.Min(segments,i+1)]-points[Mathf.Max(0,i-1)]).normalized;
                return new Vector2(-tangent.y,tangent.x);
            }
            Color Glow(int i){var c=tint;c.a*=.55f+.45f*Seed(seed+i*43+tick*89);return c;}
            for(int i=1;i<=segments;i++)
            {
                float t=i/(float)segments*extension;
                // Adjacent segments share edge positions and colors: no cracks or striped seams.
                ElectricRibbon(points[i-1],points[i],Normal(i-1),Normal(i),
                    Width((i-1)/(float)segments*extension,i-1),Width(t,i),Glow(i-1),Glow(i));
            }
            int branchCount=OlympianSideBranches(seed);
            for(int fork=0;fork<branchCount;fork++)
            {
                float attach=.13f+(fork+.15f+Seed(seed+fork*83+109)*.65f)*.72f/branchCount;
                if(attach>extension)continue;
                float sample=attach/extension*segments;int index=Mathf.Min(segments-1,Mathf.FloorToInt(sample));
                var root=Vector2.Lerp(points[index],points[index+1],sample-index);
                // Project away from the local cue surface so branches do not disappear
                // into the bright main bolt or the gold artwork.
                float branchSide=root.y>=0?1:-1;
                float length=.021f+Seed(seed+fork*97+173)*.0245f;
                var delta=new Vector2(sign*length*(.3f+Seed(seed+fork*13)),branchSide*length*.65f);
                var branchPoints=new Vector2[7];branchPoints[0]=root;
                for(int k=1;k<=6;k++)
                {
                    float u=k/6f;
                    branchPoints[k]=root+delta*u+new Vector2(Noise(u,601+fork*37,6)*.009f,Noise(u,701+fork*41,5)*.007f)*Mathf.Sin(u*Mathf.PI);
                }
                Vector2 BranchNormal(int k)
                {
                    var tangent=(branchPoints[Mathf.Min(6,k+1)]-branchPoints[Mathf.Max(0,k-1)]).normalized;
                    return new Vector2(-tangent.y,tangent.x);
                }
                float BranchWidth(int k)=>k==6?.00013f:.00055f+Seed(seed+k*71+fork*19)*.000325f;
                var branchTint=tint;branchTint.a*=.82f+.1f*Seed(seed+fork*83+tick*67);
                for(int k=1;k<=6;k++)
                    ElectricRibbon(branchPoints[k-1],branchPoints[k],BranchNormal(k-1),BranchNormal(k),
                        BranchWidth(k-1),BranchWidth(k),branchTint,branchTint);
            }
        }

        public static int OlympianMainBends(int seed)=>1;
        public static int OlympianSideBranches(int seed)=>1+Mathf.Min(2,Mathf.FloorToInt(Seed(seed+223)*3));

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
        void BuildPhotonPackets(float time,float strength,float start,Color tint,float opacity)
        {
            for(int i=0;i<5;i++)
            {
                float phase=Frac(time*(.25f+strength*.75f)+i*.2f);
                float x=Mathf.Lerp(start,.98f,phase),tail=Mathf.Max(start,x-(.035f+strength*.035f));
                tint.a=Mathf.Sin(phase*Mathf.PI)*(.15f+strength*.65f)*opacity;
                Strip(new Vector2(tail,0),new Vector2(x,0),.002f+strength*.0016f,tint);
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
        RawImage sourceImage;
        public static PremiumCuePreview Attach(RawImage image,string key)
        {
            var style=PremiumCueDesign.Style(key);if(style==PremiumCueStyle.None || style==PremiumCueStyle.Illustrated || !image)return null;
            var node=new GameObject("AnimatedCueEffects",typeof(RectTransform),typeof(CanvasRenderer));node.transform.SetParent(image.transform,false);
            var rect=(RectTransform)node.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var effect=node.AddComponent<PremiumCuePreview>();effect.Style=style;effect.raycastTarget=false;effect.sourceImage=image;
            if(CreatureCueProfile.Supports(style)){TigerCuePreviewAnimation.Apply(image,style);return effect;}
            if(style==PremiumCueStyle.CobraRig)CobraRigPreviewAnimation.Apply(image);
            if(CueEnergyPalette.Supports(style)||CueEnergyPalette.UsesGemSweep(style)||style==PremiumCueStyle.Pulsar||style==PremiumCueStyle.Ion)VioletEnergyPreviewAnimation.Apply(image,style);
            if(style==PremiumCueStyle.Ion)return effect;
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
            if(!sourceImage)sourceImage=GetComponentInParent<RawImage>();
            var artworkUV=sourceImage?sourceImage.uvRect:new Rect(0,0,1,1);
            geometry.Build(Style,time,Strength);
            void Append(CueEffectGeometry source,Vector2 offset,float side)
            {
                int first=vh.currentVertCount;var vertex=UIVertex.simpleVert;
                for(int i=0;i<source.Vertices.Count;i++)
                {
                    var p=source.Vertices[i];p=new Vector3(p.x+offset.x,p.y*side+offset.y,0);
                    // Pulsar's source texture points left, but catalog previews mirror its UVs.
                    // Map texture coordinates back into the displayed image (also handles unmirrored menus).
                    float x=Style==PremiumCueStyle.Pulsar&&Mathf.Abs(artworkUV.width)>.0001f
                        ? (1-p.x-artworkUV.x)/artworkUV.width : p.x;
                    vertex.position=new Vector3(r.xMin+x*r.width,r.center.y+p.y*r.width,0);vertex.color=source.Colors[i];vertex.uv0=new Vector2(.5f,.5f);vh.AddVert(vertex);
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
