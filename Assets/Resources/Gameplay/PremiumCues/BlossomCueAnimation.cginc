#ifndef MAGIC_BLOSSOM_ANIMATION
#define MAGIC_BLOSSOM_ANIMATION
   float2 FlowerUV(float2 uv,float2 center,float2 radius,float phase)
   {
    float2 d=uv-center;
    float falloff=1-smoothstep(.35,1,dot(d/radius,d/radius));
    float breathe=smoothstep(0,1,.5+.5*sin(_BlossomTime*1.8+phase));
    float charged=smoothstep(0,1,saturate((_Charge-phase*.09)/.3));
    float scale=.96+.08*lerp(breathe,1,charged);
    return uv+d*(1/scale-1)*falloff;
   }
   fixed4 BlossomCueSample(float2 inputUV)
   {
    fixed4 original=tex2D(_MainTex,inputUV);
    float leaf=saturate((original.g-original.r)*7)*saturate((original.g-original.b)*6)*smoothstep(.10,.35,abs(inputUV.y-.5));
    float2 uv=inputUV+leaf*float2(sin(_BlossomTime*1.8+inputUV.x*23)*.001,sin(_BlossomTime*1.8+inputUV.x*29)*.022);
    // Pivots refer to flowers already painted in the tightly framed BlossomEntwine artwork.
    uv=FlowerUV(uv,float2(.086,.439),float2(.020,.16),0);
    uv=FlowerUV(uv,float2(.106,.588),float2(.025,.18),.4);
    uv=FlowerUV(uv,float2(.164,.597),float2(.034,.24),.9);
    uv=FlowerUV(uv,float2(.266,.502),float2(.030,.20),1.5);
    uv=FlowerUV(uv,float2(.443,.543),float2(.023,.17),2.2);
    uv=FlowerUV(uv,float2(.640,.543),float2(.017,.12),2.9);
    uv=FlowerUV(uv,float2(.815,.520),float2(.014,.10),3.6);
    fixed4 c=tex2D(_MainTex,uv);
    float vine=saturate((c.g-c.r)*6)*saturate((c.g-c.b)*4);
    float flow=pow(saturate(sin(inputUV.x*26-_BlossomTime*(4+_Charge*5))),10);
    c.rgb+=vine*flow*_Charge*float3(.06,.13,.015);
    return c;
   }
#endif
