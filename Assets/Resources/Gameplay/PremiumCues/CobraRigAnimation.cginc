fixed4 RigOver(fixed4 under,fixed4 over)
{
    float a=over.a+under.a*(1-over.a);
    return fixed4((over.rgb*over.a+under.rgb*under.a*(1-over.a))/max(a,.00001),a);
}
fixed4 RigBlend(fixed4 a,fixed4 b,float t)
{
    float alpha=lerp(a.a,b.a,t);
    return fixed4(lerp(a.rgb*a.a,b.rgb*b.a,t)/max(alpha,.00001),alpha);
}
float PoseEase(float t){return t*t*t*(t*(t*6-15)+10);}
fixed4 ContinuousHead(float2 uv,float pose)
{
    // Test the inverse-warped source below, not the unwarped destination box.
    // The neck/hood can move outside that box while still sampling valid artwork.
    float look=clamp((pose-8)/8,-1,1);
    float bend=smoothstep(.2,.72,uv.y);
    float2 root=float2(.9,.1),local=uv-root;
    // One coherent original profile: no frame replacement, morph-map swap or crossfade.
    float angle=look*.035*bend;
    float2 source=float2(cos(angle)*local.x-sin(angle)*local.y,sin(angle)*local.x+cos(angle)*local.y);
    source.x=source.x/(1+look*.07*bend)-look*.025*bend;
    source.y-=look*.025*bend;
    source+=root;
    if(any(source<0)||any(source>1))return 0;
    return tex2D(_HeadAtlas,_HeadRect4.xy+source*_HeadRect4.zw);
}
fixed4 RigidCueLayer(float2 uv)
{
    // These coordinates never depend on animation time. The cue cannot bend with the snake.
    if(uv.x<.13||any(uv<0)||any(uv>1))return 0;
    fixed4 original=tex2D(_MainTex,uv);
    float2 rawUV=float2((21+uv.x*2130)/2172,(163+uv.y*329)/724);
    fixed4 restored=tex2D(_RigidCue,rawUV);
    return RigBlend(restored,original,smoothstep(.355,.39,uv.x));
}
float2 CoilSourcePosition(float2 p)
{
    // A separate transparent snake image moves; no cue pixels are in this texture.
    float attachment=smoothstep(.165,.205,p.x)*(1-smoothstep(.35,.39,p.x));
    float2 local=p;
    local.y-=sin(_CobraTime*1.9-p.x*28)*.0032*attachment;
    local.x-=sin(_CobraTime*1.9-p.x*25)*.0012*attachment;
    return local;
}
fixed4 CoilLayer(float2 p)
{
    float2 local=CoilSourcePosition(p);
    float2 uv=(local-float2(.13,-.045))/float2(.26,.09);
    if(any(uv<0)||any(uv>1))return 0;
    return tex2D(_CoilArt,_CoilRect.xy+uv*_CoilRect.zw);
}
fixed4 CobraRigSample(float2 uv)
{
    float aspect=_CueAspect;
    float2 p=float2(uv.x,(uv.y-.5)*aspect);
    fixed4 rigid=RigidCueLayer(uv);
    if(_RigLayer>.5&&_RigLayer<1.5)return rigid;
    fixed4 coil=CoilLayer(p);
    // Follow the diagonal rising ribbon in the SAME moving source coordinates as its texture.
    // A vertical X-only split cut straight across the visible scales at the cue crossing.
    float2 coilSource=CoilSourcePosition(p);
    float coilX=(coilSource.x-.13)/.26;
    float diagonal=coilX-(coilSource.y/.09)*.20;
    float front=smoothstep(-.025,.025,cos((diagonal-.23)*26.179939));
    if(coilX<.12)front=1;
    fixed4 rear=coil;rear.a*=1-front;
    fixed4 fore=coil;fore.a*=front;
    fixed4 result=RigOver(RigOver(rear,rigid),fore);
    // Keep one head/neck image and a fixed neck attachment throughout every turn.
    float2 headUV=(p-float2(-.003,-.038))/float2(.174,.143);
    // Show exactly one sprite at a time. Look around for 3.2 seconds, then rest for four seconds.
    float age=frac(_CobraTime/7.2)*7.2;
    float pose=8;
    if(age<3.2)
    {
        if(age<.8)pose=8*(1-PoseEase(age/.8));
        else if(age<2.4)pose=16*PoseEase((age-.8)/1.6);
        else pose=16-8*PoseEase((age-2.4)/.8);
    }
    if(_PoseOverride>=0)pose=_PoseOverride;
    fixed4 head=ContinuousHead(headUV,pose);
    if(_RigLayer>1.5&&_RigLayer<2.5)return head;
    if(_RigLayer>3.5)return fixed4(coil.aaa,1);
    if(_RigLayer>2.5)return coil;
    return RigOver(result,head);
}
