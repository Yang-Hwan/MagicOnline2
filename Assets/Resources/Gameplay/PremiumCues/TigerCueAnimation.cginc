#include "CueGemGlow.cginc"
fixed4 TigerCueSample(float2 uv)
{
    float2 source=uv;
    float breath=sin(_TigerTime*1.7453293)*_BreathAmount; // 3.6-second breathing cycle.
    float fixedPart=0;
    if(_FixedRegion.z>0)fixedPart=1-smoothstep(.8,1.05,length((uv-_FixedRegion.xy)/_FixedRegion.zw));
    float torso=smoothstep(_TorsoX.x,_TorsoX.y,uv.x)*(1-smoothstep(_TorsoX.z,_TorsoX.w,uv.x))*smoothstep(_TorsoY.x,_TorsoY.y,uv.y)*(1-fixedPart);
    // Per-artwork masks keep the shaft and fixed ornament anchored while the chest expands.
    source.y=_TorsoY.z+(uv.y-_TorsoY.z)/(1+breath*_TorsoY.w*torso);
    float head=(1-smoothstep(_HeadProfile.x,_HeadProfile.y,uv.x))*smoothstep(_HeadProfile.z,_HeadProfile.w,uv.y)*(1-fixedPart);
    float age=frac(_TigerTime/7.2)*7.2;
    float look=0;
    if(age<3.2)
    {
        float t=age/3.2;
        look=sin(t*6.2831853)*pow(sin(t*3.14159265),2)*_HeadAmount;
    }
    float aspect=_HeadRoot.z;
    float2 root=_HeadRoot.xy;
    float2 local=(uv-root)*float2(1,aspect);
    float angle=look*_HeadRoot.w;
    float2 turned=float2(cos(angle)*local.x-sin(angle)*local.y,sin(angle)*local.x+cos(angle)*local.y);
    float2 headUV=root+turned/float2(1,aspect);
    headUV.y-=breath*.005;
    source=lerp(source,headUV,head);
    if(any(source<0)||any(source>1))return 0;
    return CueGemGlow(source,tex2D(_MainTex,source),_TigerTime,_GlowGem,_GlowGemTint.rgb);
}
