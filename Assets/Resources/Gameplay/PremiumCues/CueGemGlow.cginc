// Shared lava-like breathing light, restricted to the selected gem and nearby material.
// The supplied time also drives replay, so seeking reproduces the same illumination.
fixed4 CueLocalGlow(float2 uv,fixed4 art,float clock,float4 region,float3 tint,float strength)
{
    if(region.z<=0 || region.w<=0)return art;
    float2 p=(uv-region.xy)/region.zw;
    float radius=length(p);
    if(radius>1.8)return art;
    float core=1-smoothstep(.55,1,radius);
    float halo=exp(-radius*radius*1.8)*(1-smoothstep(1.35,1.8,radius));
    float breath=.5+.5*sin(clock*2.475);
    float flow=.5+.5*sin(p.x*3+p.y*2-clock*2.1);
    float heat=.45+.85*breath+.30*flow;
    // A lighter core changes more than a saturated color channel; facets remain visible.
    float3 hot=lerp(tint,float3(1,1,1),.38);
    art.rgb+=(hot*core*heat+tint*halo*(.45+.75*breath)*(1-core*.45))*art.a*strength;
    return art;
}
fixed4 CueGemGlow(float2 uv,fixed4 art,float clock,float4 region,float3 tint)
{
    return CueLocalGlow(uv,art,clock,region,tint,.7);
}
