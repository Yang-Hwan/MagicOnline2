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
// Animate sampled original artwork; never replace the shaft with a flat painted cylinder.
fixed4 VioletEnergySample(float2 uv)
{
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
