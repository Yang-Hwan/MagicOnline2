Shader "MagicCushion/SteamCueUI"
{
 Properties
 {
  [PerRendererData] _MainTex("Texture",2D)="white"{}
  _SteamTime("Animation time",Float)=0
  _StencilComp("Stencil comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil operation",Float)=0
  _StencilWriteMask("Stencil write mask",Float)=255
  _StencilReadMask("Stencil read mask",Float)=255
  _ColorMask("Color mask",Float)=15
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"}
  Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  ColorMask [_ColorMask]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   sampler2D _MainTex;
   float _SteamTime;
   float4 _ClipRect;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;float4 world:TEXCOORD1;};
   vary vert(app v){vary o;o.world=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   // Original asset pixel coordinates after DailyCueArt's tip-centered framing (2123 x 471).
   float2 UV(float2 p){return float2((p.x-23)/2123,(625-p.y)/471);}
   fixed4 Wheel(float2 p,float2 center,float radius,fixed4 original)
   {
    float2 d=p-center;
    float mask=1-smoothstep(radius-1.5,radius,length(d));
    if(mask<=0)return original;
    float angle=_SteamTime*1.9, s=sin(angle),c=cos(angle);
    float2 rotated=float2(c*d.x+s*d.y,-s*d.x+c*d.y)+center;
    return lerp(original,tex2D(_MainTex,UV(rotated)),mask);
   }
   fixed4 frag(vary i):SV_Target
   {
    float2 p=float2(i.uv.x*2123+23,625-i.uv.y*471);
    fixed4 color=tex2D(_MainTex,i.uv);
    if(p.x<550 && p.y>415)
    {
     color=Wheel(p,float2(200,475),25,color);
     color=Wheel(p,float2(294,459),37,color);
     color=Wheel(p,float2(386,459),37,color);
     color=Wheel(p,float2(480,459),37,color);
     // Coupled cranks translate together, connecting the three driving wheels.
     float2 crank=float2(cos(_SteamTime*1.9),sin(_SteamTime*1.9))*12;
     float2 a=float2(294,459)+crank,b=float2(480,459)+crank;
     float along=saturate(dot(p-a,b-a)/dot(b-a,b-a));
     float distance=length(p-lerp(a,b,along));
     float rod=(1-smoothstep(2,3.2,distance));
     color.rgb=lerp(color.rgb,float3(.66,.61,.48),rod);
     color.a=max(color.a,rod);
    }
    if(p.x>95 && p.x<400 && p.y<254)
    {
     // Replace the painted plume with overlapping, softly fading puffs.
     float density=0,light=0;
     [unroll] for(int k=0;k<7;k++)
     {
      float age=frac(_SteamTime*.24+k/7.0);
      float2 center=float2(169+94*age+sin(age*7+k*1.3)*8*age,252-100*age);
      float radius=7+26*age;
      float2 delta=(p-center)/float2(radius*1.18,radius);
      float cloud=exp(-dot(delta,delta)*2.5);
      float fade=smoothstep(0,.1,age)*(1-smoothstep(.55,1,age));
      float alpha=cloud*fade*.55;
      density=1-(1-density)*(1-alpha);
      light+=alpha*(.58+.13*sin(k+age*5));
     }
     density*=smoothstep(154,170,p.y)*(1-smoothstep(250,254,p.y));
     color=fixed4(.67,.66,.63,density);
     color.rgb+=min(light,.15);
    }
    color*=i.color;
    #ifdef UNITY_UI_CLIP_RECT
    color.a*=UnityGet2DClipping(i.world.xy,_ClipRect);
    #endif
    return color;
   }
   ENDCG
  }
 }
}
