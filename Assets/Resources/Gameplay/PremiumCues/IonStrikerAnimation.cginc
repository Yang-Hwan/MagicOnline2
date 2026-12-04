// Only light the existing cyan/orange pixels; metal, silhouette and original details stay fixed.
fixed4 IonStrikerSample(float2 uv)
{
    fixed4 art=tex2D(_MainTex,uv);
    float cyan=smoothstep(.025,.16,max(art.g,art.b)-art.r)*smoothstep(.08,.30,min(art.g,art.b))*art.a;
    float age=fmod(_VioletTime,3.2);
    float charge=smoothstep(0,.45,age)*(1-smoothstep(.68,.92,age));
    float tube=smoothstep(.119,.126,uv.x)*(1-smoothstep(.178,.185,uv.x))*(1-smoothstep(.065,.115,abs(uv.y-.5)))*cyan;
    // A moving narrow hot zone makes the plasma compress and release inside its casing.
    float compression=exp(-pow((uv.x-(.15+sin(_VioletTime*5)*.017))/.009,2));
    float3 color=art.rgb*(1+tube*(charge*.45-.10));
    color+=float3(.1,.75,1)*tube*compression*(.12+.4*charge);
    float orange=smoothstep(.10,.3,art.r-art.b)*smoothstep(.035,.18,art.g-art.b);
    float leds=smoothstep(.06,.067,uv.x)*(1-smoothstep(.087,.095,uv.x))*smoothstep(.20,.24,abs(uv.y-.5))*(1-smoothstep(.31,.37,abs(uv.y-.5)))*orange*art.a;
    float ledIndex=floor(saturate((uv.x-.067)/.022)*3);
    float led=pow(saturate(.5+.5*sin(_VioletTime*5-ledIndex*1.2)),4);
    color+=float3(1,.45,.08)*leds*led*.6;
    [unroll] for(int ring=0;ring<2;ring++)
    {
        float2 center=float2(ring==0?.3383:.619,.5);
        float2 p=(uv-center)/float2(.0145,.169);
        float radius=length(p),angle=atan2(p.y,p.x);
        float ringMask=smoothstep(.62,.76,radius)*(1-smoothstep(1.12,1.23,radius))*cyan;
        float spin=_VioletTime*(ring==0?2.8:-2.1);
        float rotation=pow(saturate(.5+.5*cos(angle-spin)),16);
        rotation+=pow(saturate(.5+.5*cos(angle-spin+3.14159265)),20)*.45;
        float arrival=exp(-pow((age-(ring==0?.87:1.26))/.10,2));
        color+=float3(.24,.83,1)*ringMask*(rotation*.7+arrival*.5);
    }
    float travel=saturate((age-.65)/1.1);
    float head=lerp(.18,.98,travel);
    float gate=smoothstep(.60,.69,age)*(1-smoothstep(1.70,1.84,age));
    float rails=smoothstep(.18,.20,uv.x)*cyan;
    float packet=exp(-pow((uv.x-head)/.013,2))*gate*rails;
    color+=float3(.38,.92,1)*packet*.85;
    // Tip receives the final pulse; the tiny physical shot glint is a separate shared mesh.
    float tip=exp(-pow((uv.x-.984)/.004,2)-pow((uv.y-.5)/.045,2))*exp(-pow((age-1.75)/.055,2));
    color+=float3(.35,.75,1)*tip*art.a*.6;
    return fixed4(color,art.a);
}
