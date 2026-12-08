#include "CueGemGlow.cginc"
#include "OlympianElectricity.cginc"
#include "PulsarElectricity.cginc"
#include "IonStrikerAnimation.cginc"
float EnergyAffinity(float3 color)
{
    if(_EnergyKind>1.5)return saturate((color.g-color.r)*5)*saturate((color.g-color.b)*4);
    if(_EnergyKind>.5)return saturate((color.r-color.g)*4)*saturate((color.r-color.b)*4)*(1-smoothstep(.48,.75,color.g/max(color.r,.01)));
    return saturate((color.b-color.g)*3)*saturate((color.r-color.g)*4);
}
// Local artwork deformation: attached leaf roots and the dragon's grip attachment stay fixed.
float2 EnergyHandleUV(float2 uv)
{
    float2 sampleUV=uv;
    if(_EnergyKind>.5 && _EnergyKind<1.5)
    {
        float upper=smoothstep(.53,.65,uv.y)*(1-smoothstep(.044,.061,uv.x));
        float lower=(1-smoothstep(.37,.48,uv.y))*(1-smoothstep(.044,.061,uv.x));
        float topAngle=sin(_VioletTime*2.1)*.045+sin(_VioletTime*3.7)*.014;
        float bottomAngle=sin(_VioletTime*1.85+1.2)*.043+sin(_VioletTime*3.1)*.012;
        float angle=upper*topAngle+lower*bottomAngle;
        float aspect=.108218;
        float2 local=(uv-float2(.054,.5))*float2(1,aspect);
        float2 rotated=float2(cos(angle)*local.x-sin(angle)*local.y,sin(angle)*local.x+cos(angle)*local.y);
        sampleUV=float2(.054,.5)+rotated/float2(1,aspect);
    }
    else if(_EnergyKind>1.5)
    {
        float breath=sin(_VioletTime*1.7952); // About 3.5 seconds for one breath.
        float attachment=smoothstep(.032,.05,uv.x)*(1-smoothstep(.15,.19,uv.x));
        float chest=exp(-pow((uv.x-.095)/.052,2))*attachment;
        float throat=exp(-pow((uv.x-.073)/.032,2))*smoothstep(.5,.7,uv.y)*attachment;
        sampleUV.y=.5+(uv.y-.5)/(1+breath*.05*chest);
        sampleUV.x-=breath*.0024*chest;
        sampleUV.y-=breath*.028*throat;
    }
    return lerp(uv,sampleUV,_HandleMotion);
}
// Change only illumination over the existing gem facets and gold pixels.
fixed4 VioletHandleSample(fixed4 original,float2 uv)
{
    if(uv.x>=_ShaftRange.x-.01)return original;
    float2 gem=(uv-_GemRegion.xy)/_GemRegion.zw;
    float interior=1-smoothstep(.72,1,length(gem));
    float violet=EnergyAffinity(original.rgb);
    float gemMask=interior*violet;
    // Slow directional refraction: retain the original bright/dark facets, with no smoke or swirl.
    float angle=_VioletTime*.85;
    float lighting=sin(gem.x*2.5+sin(angle)*1.2)*cos(gem.y*2-cos(angle*.7))*.14;
    float3 result=original.rgb*(1+lighting*gemMask);
    float sweep=frac(_VioletTime/4.8);
    float gate=(1-smoothstep(.19,.25,sweep))*smoothstep(0,.035,sweep);
    float glintX=lerp(-1.4,1.4,saturate(sweep/.25));
    float glint=exp(-pow((gem.x+gem.y*.28-glintX)/.095,2))*gate;
    result+=_HighlightTint.rgb*glint*gemMask*.24;
    // Warm narrow reflection follows existing gold, leaving dark grip material intact.
    float gold=saturate((original.r-original.b)*5)*saturate((original.g-original.b)*6);
    float metalPhase=frac((_VioletTime+1.1)/5.4);
    float metalGate=(1-smoothstep(.18,.24,metalPhase))*smoothstep(0,.025,metalPhase);
    float metalX=lerp(-.025,_ShaftRange.x+.017,saturate(metalPhase/.24));
    float reflection=exp(-pow((uv.x+(uv.y-.5)*.018-metalX)/.0035,2))*metalGate;
    result+=float3(.9,.65,.28)*reflection*gold*.4;
    return fixed4(result,original.a);
}
float SoulGreen(float3 c)
{
    return smoothstep(.025,.13,c.g-c.r)*smoothstep(.025,.15,c.g-c.b);
}
fixed4 AbyssSoulSample(float2 uv)
{
    fixed4 original=tex2D(_MainTex,uv);
    // Cut out the baked fire and the negative spaces, keeping the actual gem,
    // eyes and bone/metal silhouette. These coordinates use DailyCueArt's framed UVs.
    float2 gem=abs((uv-float2(.369,.5))/float2(.026,.103));
    float protectGem=1-smoothstep(.92,1.08,gem.x+gem.y);
    float protectEyes=0;
    protectEyes=max(protectEyes,1-smoothstep(.75,1.1,length((uv-float2(.062,.514))/float2(.009,.035))));
    protectEyes=max(protectEyes,1-smoothstep(.75,1.1,length((uv-float2(.083,.514))/float2(.01,.035))));
    float protectedArt=max(protectEyes,protectGem);
    float green=min(original.g-original.r,original.g-original.b);
    float eraseRegion=1-smoothstep(.405,.42,uv.x);
    // Bone rims pick up green reflections too; retain their warm red channel.
    float reflectedBone=smoothstep(.12,.26,original.r)*(1-smoothstep(1.5,2,original.g/max(original.r,.001)));
    float oldFire=eraseRegion*smoothstep(.035,.12,green)*(1-protectedArt)*(1-reflectedBone);
    float solid=original.a*(1-oldFire);
    // Holes between the skeletal fingers and around the pommel are not black material.
    // Keep their bright bone rims and the burgundy grip/wings; clear only dark backing.
    float sockets=0;
    sockets=max(sockets,1-smoothstep(.85,1.05,length((uv-float2(.35,.64))/float2(.052,.17))));
    sockets=max(sockets,1-smoothstep(.85,1.05,length((uv-float2(.35,.32))/float2(.052,.17))));
    sockets=max(sockets,1-smoothstep(.85,1.05,length((uv-float2(.025,.52))/float2(.024,.25))));
    float brightness=max(original.r,max(original.g,original.b));
    float burgundy=smoothstep(.008,.03,original.r-original.g);
    float clearBacking=sockets*(1-smoothstep(.07,.20,brightness))*(1-burgundy)*(1-protectedArt);
    solid*=1-clearBacking;
    // Two broad ignition sources sit on the cue centreline: eyes and green gem.
    // X=1 is the tip. Every tongue travels towards decreasing X (the handle).
    float tongues=0,hot=0;
    [unroll] for(int emitter=0;emitter<2;emitter++)
    {
        float2 root=float2(emitter==0?.073:.369,.5);
        float breath=.94+.06*sin(_VioletTime*2.1+emitter*2.7);
        float2 local=uv-root;
        // A complete rounded ignition cap extends to BOTH sides of the root.
        // Avoid step(0,u): it cut every tongue off on one common vertical line.
        float egg=length(local/float2(.014,.185*breath));
        float baseFire=1-smoothstep(.2,1.05,egg);
        tongues+=baseFire*.55;
        hot+=(1-smoothstep(.1,.65,egg))*.25;
        [unroll] for(int strand=0;strand<3;strand++)
        {
            float id=emitter*137+strand*47;
            float side=strand-1.0;
            float activity=strand==1?1:smoothstep(-.25,.55,sin(_VioletTime*(.95+strand*.19)+emitter*2.7+strand*2.2));
            float flameLength=(emitter==0?.06:.095)+.025*(.5+.5*sin(_VioletTime*1.3+id));
            float u=(root.x-uv.x)/flameLength;
            float along=saturate(u);
            float taper=pow(saturate(1-along),.85);
            // Three separate curved spines keep dark gaps between their narrowing tips.
            float fan=side*.105*(1-.35*along);
            float curl=(sin(along*7-_VioletTime*3.1+id)*.044+sin(along*14-_VioletTime*4.2+id)*.012)*sin(along*3.14159265);
            float center=root.y+fan+curl;
            float cap=sqrt(saturate(1-pow(min(u,0)/.17,2)));
            float width=(.045+.008*sin(_VioletTime*2.3+id+along*10))*taper*cap;
            float gap=abs(uv.y-center);
            float field=exp(-pow(gap/max(width,.0002),2));
            float advected=.5+.5*sin(along*19-_VioletTime*7+id);
            float breakup=lerp(1,lerp(.4,1,advected),smoothstep(.4,.95,along));
            float envelope=smoothstep(-.17,-.03,u)*(1-smoothstep(.65,1,u))*activity;
            // max keeps overlapping roots from becoming one saturated triangular mass.
            tongues=max(tongues,field*breakup*envelope);
            hot=max(hot,exp(-pow(gap/max(width*.28,.0001),2))*breakup*envelope*.65);
        }
        // A second, short and broad flame layer shares the same rounded ignition.
        // It stays near the source, leaving the existing long tongues untouched downstream.
        [unroll] for(int shortBranch=0;shortBranch<2;shortBranch++)
        {
            float side=shortBranch==0?-1:1;
            float phase=_VioletTime*(2.6+shortBranch*.4)+emitter*2.3+shortBranch*2.1;
            // Measure both axes in cue-length units: UV Y is compressed by the artwork aspect.
            // Rounded, gently breathing lobes replace the short layer's flat tapered wedges.
            float radius=.025+.0025*sin(phase*.7);
            float2 center=root+float2(-.013+.002*sin(phase*.6),side*(.035+.008*sin(phase)));
            float2 localRound=(uv-center)*float2(1,.139877);
            float angle=atan2(localRound.y,localRound.x);
            float ripple=1+.065*sin(angle*3-phase)+.035*sin(angle*5+phase*1.3);
            float distance=length(localRound)/max(radius*ripple,.001);
            float shortFire=(1-smoothstep(.35,1.08,distance))*(.8+.08*sin(phase))*_AbyssShortFlame;
            tongues=max(tongues,shortFire);
            hot=max(hot,shortFire*.4);
        }
    }
    float edge= smoothstep(0,.025,uv.x)*smoothstep(0,.04,uv.y)*(1-smoothstep(.96,1,uv.y));
    // Fire is the rear layer. Opaque bone, metal, eyes and gem always cover it.
    float freshAlpha=saturate(tongues*.7)*edge;
    // Edge softness comes from alpha alone, never a dark-green fringe.
    float3 freshColor=lerp(float3(.08,.95,.10),float3(.65,1,.17),saturate(hot));
    float alpha=solid+freshAlpha*(1-solid);
    float3 premul=original.rgb*solid+freshColor*freshAlpha*(1-solid);
    if(_AbyssLayer>.5 && _AbyssLayer<1.5)return fixed4(original.rgb,solid);
    if(_AbyssLayer>1.5)return fixed4(freshColor,freshAlpha);
    return fixed4(premul/max(alpha,.00001),alpha);
}
// Shared handle-gem sweep: preserve each gem's facets, silhouette and surrounding metal.
fixed4 CrimsonGemSample(float2 uv)
{
    fixed4 art=tex2D(_MainTex,uv);
    float2 gem=(uv-_GemRegion.xy)/_GemRegion.zw;
    float mask=(1-smoothstep(.77,1,length(gem)))*art.a;
    float phase=frac(_VioletTime/3.4);
    float gate=smoothstep(0,.07,phase)*(1-smoothstep(.36,.46,phase));
    float sweep=lerp(-1.5,1.5,saturate(phase/.46));
    float reflection=exp(-pow((gem.x+gem.y*.42-sweep)/.13,2))*gate*mask;
    art.rgb+=_HighlightTint.rgb*reflection*.65;
    return art;
}
float InfernoCrackMask(float2 uv)
{
    fixed4 sample=tex2D(_MainTex,uv);
    float handle=smoothstep(.645,.665,uv.x)*(1-smoothstep(.935,.955,uv.x));
    return smoothstep(.10,.34,sample.r-max(sample.g,sample.b))
        *smoothstep(.25,.65,sample.r)*sample.a*handle;
}
fixed4 InfernoLavaSample(float2 uv)
{
    // Shop UVs handle catalog mirroring; gameplay/replay use the canonical tip-right axis.
    if(_PulsarReverse>.5)uv.x=1-uv.x;
    fixed4 art=tex2D(_MainTex,uv);
    float crack=InfernoCrackMask(uv);
    float halo=0,wideHalo=0;
    [unroll] for(int i=0;i<8;i++)
    {
        float angle=i*.78539816;
        halo+=InfernoCrackMask(uv+float2(cos(angle)*.0025,sin(angle)*.018));
        wideHalo+=InfernoCrackMask(uv+float2(cos(angle)*.007,sin(angle)*.050));
    }
    halo*=.125;
    wideHalo*=.125;
    float breath=.5+.5*sin(_VioletTime*2.475);
    float flow=.5+.5*sin(uv.x*62+uv.y*9-_VioletTime*2.1);
    float heat=.45+.85*breath+.30*flow;
    // Red is already saturated in the artwork. A hot orange core makes emission visible
    // even without camera bloom, while two glow widths illuminate nearby dark rock.
    art.rgb+=float3(1,.62,.12)*crack*heat;
    float spill=halo*.85+wideHalo*.55;
    art.rgb+=float3(1,.24,.025)*spill*(.45+.75*breath)*(1-crack*.45)*art.a;
    return art;
}
// Animate sampled original artwork; never replace the shaft with a flat painted cylinder.
fixed4 VioletEnergyBaseSample(float2 uv)
{
    if(_EnergyKind>14.5)return tex2D(_MainTex,uv);
    if(_EnergyKind>13.5)return InfernoLavaSample(uv);
    if(_EnergyKind>11.5)return CrimsonGemSample(uv);
    if(_EnergyKind>10.5)return IonStrikerSample(uv);
    if(_EnergyKind>9.5)return PulsarElectricity(uv);
    if(_EnergyKind>8.5)return CrimsonGemSample(uv);
    if(_EnergyKind>7.5)return AbyssSoulSample(uv);
    if(_EnergyKind>2.5)return OlympianElectricity(uv);
    fixed4 original=tex2D(_MainTex,EnergyHandleUV(uv));
    float shaft=smoothstep(_ShaftRange.x-.01,_ShaftRange.x+.006,uv.x)*(1-smoothstep(_ShaftRange.y-.011,_ShaftRange.y+.006,uv.x));
    if(shaft<=0)return VioletHandleSample(original,uv);
    float along=saturate((uv.x-_ShaftRange.x)/(_ShaftRange.y-_ShaftRange.x));
    float rotation=_VioletTime*2.0943951; // Three seconds per revolution.
    float phase=along*18-rotation;
    float halfWidth=lerp(_ShaftRange.z,_ShaftRange.w,along);
    float surface=1-smoothstep(halfWidth*.75,halfWidth,abs(uv.y-.5));
    float purple=EnergyAffinity(original.rgb);
    // Small vertical displacement moves the existing energy texture without touching its silhouette.
    float2 movingUV=uv;movingUV.y+=sin(phase)*.034*shaft*surface*purple;
    fixed4 moving=tex2D(_MainTex,movingUV);
    float mask=shaft*surface*purple*smoothstep(.1,.8,moving.a);
    float3 color=lerp(original.rgb,moving.rgb,mask*.8);
    float glow=0;
    for(int i=0;i<2;i++)
    {
        float p=phase+i*3.14159265;
        float y=.5+sin(p)*halfWidth*.72;
        float gap=abs(uv.y-y);
        // Front arc is bright; the far arc fades as it rotates behind the cue.
        float facing=smoothstep(-.3,.75,cos(p));
        float packet=pow(.5+.5*cos(along*12-_VioletTime*3),5);
        glow+=(exp(-gap*gap/0.00005)*.38+exp(-gap*gap/0.0005)*.08)*facing*(.45+.55*packet);
    }
    float age=frac(_VioletTime/1.6)*1.6;
    float head=saturate(age/.2);
    float reaction=age<.2?exp(-pow((along-head)/.1,2))*.35:0;
    color+=_EnergyTint.rgb*(glow+reaction*glow*3)*shaft*surface;
    return fixed4(color,original.a);
}

// Apply localized emission after the existing body effect; do not change other cues.
fixed4 VioletEnergySample(float2 uv)
{
    fixed4 art=VioletEnergyBaseSample(uv);
    if(_EnergyKind<.5 || (_EnergyKind>.5 && _EnergyKind<1.5))
        return CueGemGlow(uv,art,_VioletTime,_GemRegion,_EnergyTint.rgb);
    if(_EnergyKind>7.5 && _EnergyKind<8.5)
    {
        // Match the protected gem and both eye sockets in AbyssSoulSample.
        // Its separated back-fire pass must stay behind the skull and gem.
        if(_AbyssLayer>1.5)return art;
        float3 green=float3(.08,1,.12);
        art=CueGemGlow(uv,art,_VioletTime,float4(.369,.5,.026,.103),green);
        art=CueLocalGlow(uv,art,_VioletTime,float4(.062,.514,.009,.035),green,1);
        return CueLocalGlow(uv,art,_VioletTime,float4(.083,.514,.010,.035),green,1);
    }
    if((_EnergyKind>8.5 && _EnergyKind<9.5) || (_EnergyKind>11.5 && _EnergyKind<13.5))
        return CueGemGlow(uv,art,_VioletTime,_GemRegion,_HighlightTint.rgb);
    if(_EnergyKind>14.5 && _EnergyKind<15.5)
        return CueGemGlow(uv,art,_VioletTime,float4(.163,.5,.027,.13),float3(.28,.75,1));
    if(_EnergyKind>15.5)
    {
        float3 blue=float3(.12,.46,1);
        art=CueGemGlow(uv,art,_VioletTime,float4(.060,.5,.015,.13),blue);
        art=CueGemGlow(uv,art,_VioletTime,float4(.093,.5,.006,.045),blue);
        art=CueGemGlow(uv,art,_VioletTime,float4(.245,.5,.005,.055),blue);
        art=CueGemGlow(uv,art,_VioletTime,float4(.349,.5,.007,.055),blue);
        art=CueGemGlow(uv,art,_VioletTime,float4(.405,.5,.007,.055),blue);
        art=CueGemGlow(uv,art,_VioletTime,float4(.503,.5,.007,.055),blue);
        art=CueGemGlow(uv,art,_VioletTime,float4(.597,.5,.014,.10),blue);
        return CueGemGlow(uv,art,_VioletTime,float4(.692,.5,.007,.055),blue);
    }
    return art;
}
