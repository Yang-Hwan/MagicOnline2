// Deterministic electrical noise: playback uses the recorded clock, never gameplay RNG.
float OlympianHash(float n){return frac(sin(n*127.1+311.7)*43758.5453);}
float OlympianBlue(float3 c){return smoothstep(.012,.065,c.b-c.r)*smoothstep(-.012,.045,c.b-c.g);}
float OlympianGoldPacket(float2 uv,float side)
{
    float window=floor(_VioletTime/2);
    float seed=window*197+side*631;
    float count=1+floor(OlympianHash(seed+17)*3);
    float light=0;
    [unroll] for(int i=0;i<3;i++)
    {
        float slot=2/count;
        float duration=slot*(.55+.18*OlympianHash(seed+i*73+51));
        float start=window*2+i*slot+slot*(.04+.15*OlympianHash(seed+i*47+93));
        float age=(_VioletTime-start)/duration;
        float gate=step(i+.5,count)*step(0,age)*(1-step(1,age));
        float head=lerp(.015,.285,saturate(age));
        float ripple=sin(uv.y*29+age*8+side*4.3)*.006;
        float wave=exp(-pow((uv.x+ripple-head)/.018,2));
        light+=wave*gate*sin(saturate(age)*3.14159265);
    }
    return light;
}
fixed4 OlympianGoldFlow(float2 uv,fixed4 color,fixed4 art)
{
    // Follow only the gold pixels of the two outer lightning ornaments.
    float gold=smoothstep(.04,.2,art.r-art.b)*smoothstep(.015,.13,art.g-art.b);
    float ornament=smoothstep(.025,.045,uv.x)*(1-smoothstep(.235,.265,uv.x))
        *smoothstep(.16,.27,abs(uv.y-.5))*gold*art.a;
    float side=step(.5,uv.y);
    if(_EnergyKind<3.5)color.rgb+=float3(1,.72,.19)*OlympianGoldPacket(uv,side)*ornament*.65;
    // Tip-directed packets are rendered by shared geometry, with no slow spiral.
    return color;
}
fixed4 OlympianQuiet(float2 uv,fixed4 art,float2 p,float blue)
{
    float gold=smoothstep(.03,.14,art.r-art.b);
    float inside=1-smoothstep(.82,1.04,length(p));
    float nearbyBlue=blue;
    // Include the white-hot center of baked bolts, which is not itself blue.
    [unroll] for(int i=0;i<8;i++)
    {
        float a=i*.78539816;
        float2 offset=float2(cos(a)*.0015,sin(a)*.0112);
        nearbyBlue=max(nearbyBlue,OlympianBlue(tex2D(_MainTex,uv+offset).rgb));
    }
    float neutral=smoothstep(-.025,.015,art.b-art.r);
    float erase=max(blue,nearbyBlue*neutral)*(1-gold);
    float count=0;
    // Borrow adjacent non-electrical metal for places where the painted bolt crosses
    // the casing; isolated bolts have no surrounding material and become transparent.
    [unroll] for(int j=0;j<8;j++)
    {
        float a=j*.78539816;
        fixed4 sample=tex2D(_MainTex,uv+float2(cos(a)*.005,sin(a)*.0374));
        float valid=step(.9,sample.a)*(1-step(.1,OlympianBlue(sample.rgb)))*step(.015,sample.r-sample.b);
        count+=valid;
    }
    // Preserve solid casing rather than filling it with averaged neighboring pixels.
    // Blue reflections on metal become neutral reflections; detached bolt pixels vanish.
    float housing=1-smoothstep(.94,1.04,length((uv-float2(.315,.5))/float2(.032,.34)));
    float shaft=step(.34,uv.x)*(1-smoothstep(.16,.22,abs(uv.y-.5)));
    float material=max(step(2,count),max(housing,shaft));
    float luminance=dot(art.rgb,float3(.2126,.7152,.0722));
    float3 neutralMetal=luminance*float3(.85,.83,.77);
    fixed4 quiet=fixed4(lerp(art.rgb,neutralMetal,erase),art.a*lerp(1,material,erase));
    // A dark polished core covers every baked interior arc, including white sparks.
    float coreMask=inside*(1-gold);
    float3 dark=float3(.012,.025,.045)*(1+.3*saturate(1-length(p)));
    quiet.rgb=lerp(quiet.rgb,dark,coreMask);quiet.a=lerp(quiet.a,art.a,coreMask);
    return quiet;
}
float OlympianZig(float angle,float tick,float seed)
{
    float cell=frac(angle/6.2831853)*48;
    float index=floor(cell);
    return lerp(OlympianHash(index+tick*59+seed),OlympianHash(fmod(index+1,48)+tick*59+seed),frac(cell))-.5;
}
fixed4 OlympianElectricity(float2 uv)
{
    fixed4 art=tex2D(_MainTex,uv);
    if(uv.x<.16||uv.x>.44)return OlympianGoldFlow(uv,art,art);
    // Select the existing blue discharge; gold, silver, wings and silhouette stay intact.
    float blue=OlympianBlue(art.rgb);
    float2 p=(uv-_GemRegion.xy)/_GemRegion.zw;
    float r=length(p),angle=atan2(p.y,p.x);
    float clock=_VioletTime,tick=floor(clock*24);
    float interior=1-smoothstep(.88,1.08,r);
    bool variant=_EnergyKind>3.5;
    // Remove the baked blue arcs outside the housing when off; inside, replace them
    // with a quiet dark core instead of punching transparent holes through the cue.
    fixed4 quiet=art;
    if(!variant)quiet=OlympianQuiet(uv,art,p,blue);
    float packet=pow(.5+.5*cos(angle-clock*15.7-r*3),7);
    float jitter=OlympianHash(tick+floor(uv.x*160)*13);
    float current=.45+packet*1.05+jitter*.35;
    float3 color=art.rgb*lerp(1,current,blue);
    float core=0,halo=0;
    [unroll] for(int arc=0;arc<3;arc++)
    {
        float radius=.38+arc*.23+OlympianZig(angle,tick,arc*137)*.22;
        float distance=abs(r-radius);
        float travel=pow(.5+.5*cos(angle-clock*(13+arc*3)+arc*2.1),5);
        float gate=.15+.85*travel;
        core+=exp(-distance*distance/ .00055)*gate;
        halo+=exp(-distance*distance/ .009)*gate;
    }
    // Short forked radial leaders re-strike in new directions every ~42 ms.
    [unroll] for(int branch=0;branch<3;branch++)
    {
        float direction=OlympianHash(tick*7+branch*83)*6.2831853;
        float bend=OlympianZig(r*6.2831853,tick,branch*29)*.20;
        float gap=abs(sin(angle-direction-bend))*max(r,.15);
        float gate=smoothstep(.18,.3,r)*(1-smoothstep(.8,1.03,r));
        core+=exp(-gap*gap/.00035)*gate*.65;
        halo+=exp(-gap*gap/.005)*gate*.2;
    }
    float mask=(variant?1:blue)*interior;
    if(variant)color=lerp(art.rgb,art.rgb*.22+_EnergyTint.rgb*.035,interior);
    color+=(variant?_EnergyTint.rgb:float3(.05,.28,1))*halo*mask*.5;
    color+=(variant?_HighlightTint.rgb:float3(.65,.9,1))*core*mask*.85;
    // The core runs continuously. Exterior artwork stays cleaned; independent
    // short-lived branching geometry emits from the ring in UI and match rendering.
    float blend=1-smoothstep(.95,1.12,r);
    float alpha=lerp(quiet.a,art.a,blend);
    float3 premultiplied=lerp(quiet.rgb*quiet.a,color*art.a,blend);
    return OlympianGoldFlow(uv,fixed4(premultiplied/max(alpha,.00001),alpha),art);
}
