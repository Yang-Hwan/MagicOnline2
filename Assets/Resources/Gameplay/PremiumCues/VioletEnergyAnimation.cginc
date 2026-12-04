#include "OlympianElectricity.cginc"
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
    // Keep the cue artwork fixed; fire is composited over it instead of clipped by its alpha.
    // Remove baked green fire completely; only procedural flames are composited back.
    float protectEyes=1-smoothstep(.8,1,length((uv-float2(.071,.5))/float2(.029,.14)));
    float protectGem=1-smoothstep(.95,1.15,length((uv-float2(.37,.5))/float2(.028,.22)));
    float eraseRegion=(1-smoothstep(.39,.41,uv.x))*(1-protectEyes)*(1-protectGem);
    float oldFire=eraseRegion*smoothstep(.01,.06,min(original.g-original.r,original.g-original.b));
    float solid=original.a*(1-oldFire);
    // Remove dark baked flame backing only around the flame sockets, not across the cue.
    float backing=0;
    [unroll] for(int socket=0;socket<4;socket++)
    {
        float front=fmod(socket,2),upper=socket<2?1:0;
        float2 center=float2(front>.5?.345:.105,upper>.5?.69:.25);
        float2 radius=float2(front>.5?.038:.033,.12);
        backing=max(backing,1-smoothstep(.7,1.15,length((uv-center)/radius)));
    }
    // Fully discard the dark backing inside the sockets; partial removal left a smoky rim.
    float darkness=1-step(.19,max(original.r,max(original.g,original.b)));
    float clearBacking=step(.05,backing)*darkness*(1-step(.05,protectEyes))*(1-step(.05,protectGem));
    solid*=1-clearBacking;
    // One shared ignition pool per socket; six strands keep the previous total flame count.
    float tongues=0,hot=0;
    [unroll] for(int emitter=0;emitter<4;emitter++)
    {
        float upper=emitter<2?1:-1;
        float group=fmod(emitter,2);
        float2 root=float2(group<.5?.105:.355,upper>0?.665:.25);
        // Persistent egg-shaped ignition pool: a rounded cap and a wider left-facing belly.
        float breath=.94+.06*sin(_VioletTime*2.1+emitter*2.7);
        float2 local=uv-(root-float2(.004,0));
        float radiusX=local.x>0?.010:.017;
        float egg=length(local/float2(radiusX,.088*breath));
        float baseFire=1-smoothstep(.35,1.15,egg);
        tongues+=baseFire*(.85+.12*sin(_VioletTime*3.2+emitter));
        hot+=(1-smoothstep(.12,.6,egg))*.6;
        [unroll] for(int strand=0;strand<6;strand++)
        {
            float id=emitter*19+strand*47;
            float speed=.75+OlympianHash(id+5)*.55;
            float cycle=floor(_VioletTime*speed+strand/6.0);
            float life=frac(_VioletTime*speed+strand/6.0);
            float random=OlympianHash(cycle*37+id);
            float growth=smoothstep(0,.55,life);
            float length=.045+random*.055;
            float h=root.x-uv.x;
            float u=h/max(length*growth,.001);
            float tip=1-smoothstep(.65,1,u);
            float curl=sin(u*5-life*4+id)*.045*u+sin(u*11-life*6+id)*.016*u;
            float center=root.y+upper*(.018+random*.07)*u+curl+(OlympianHash(id+83)-.5)*.05*smoothstep(0,.3,u);
            float width=(.045+random*.018)*pow(saturate(1-u),.8);
            float gap=abs(uv.y-center);
            // A second narrow tongue peels away from the main tongue near its end.
            float fork=abs(uv.y-center-sin(u*2.7)*.065*smoothstep(.3,.9,u));
            float field=max(exp(-pow(gap/max(width,.0002),2)),exp(-pow(fork/max(width*.42,.0002),2))*.65);
            float advected=.5+.5*sin(u*18-life*22+sin(uv.y*39+id+life*7));
            float breakup=lerp(1,smoothstep(.18,.65,advected),smoothstep(.65,.98,u));
            float envelope=smoothstep(0,.09,u)*(1-step(1,u))*smoothstep(0,.12,life)*(1-smoothstep(.58,1,life));
            tongues+=field*tip*breakup*envelope;
            hot+=exp(-pow(gap/max(width*.28,.0001),2))*tip*breakup*envelope;
        }
    }
    float edge= smoothstep(0,.025,uv.x)*smoothstep(0,.04,uv.y)*(1-smoothstep(.96,1,uv.y));
    // Do not multiply by (1-solid): that made opaque metal cut rectangular holes in the fire.
    float freshAlpha=saturate(tongues*.7)*edge;
    // Edge softness comes from alpha alone, never a dark-green fringe.
    float3 freshColor=lerp(float3(.08,.95,.10),float3(.65,1,.17),saturate(hot));
    float alpha=solid*(1-freshAlpha)+freshAlpha;
    float3 premul=original.rgb*solid*(1-freshAlpha)+freshColor*freshAlpha;
    return fixed4(premul/max(alpha,.00001),alpha);
}
// Animate sampled original artwork; never replace the shaft with a flat painted cylinder.
fixed4 VioletEnergySample(float2 uv)
{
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
