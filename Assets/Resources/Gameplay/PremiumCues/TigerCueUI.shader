Shader "MagicCushion/TigerCueUI"
{
 Properties
 {
  [PerRendererData] _MainTex("Texture",2D)="white"{}
  _TigerTime("Animation time",Float)=0
  _Charge("Power",Range(0,1))=0
  _StencilComp("Stencil comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil operation",Float)=0
  _StencilWriteMask("Stencil write mask",Float)=255
  _StencilReadMask("Stencil read mask",Float)=255
  _ColorMask("Color mask",Float)=15

  _TorsoX("Torso horizontal bounds",Vector)=(.095,.135,.28,.32)
  _TorsoY("Torso vertical bounds and amplitude",Vector)=(.43,.56,.43,.05)
  _HeadProfile("Head bounds",Vector)=(.085,.135,.46,.59)
  _HeadRoot("Neck pivot, aspect, angle",Vector)=(.103,.56,.130766,.04)
  _FixedRegion("Fixed ornament",Vector)=(0,0,0,0)
  _GlowGem("Gem glow region",Vector)=(0,0,0,0)
  _GlowGemTint("Gem glow color",Color)=(1,.6,.08,1)
  _BreathAmount("Breathing",Range(0,1))=1
  _HeadAmount("Head movement",Range(0,1))=1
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
   float4 _TorsoX,_TorsoY,_HeadProfile,_HeadRoot,_FixedRegion;
   float _BreathAmount,_HeadAmount;
   float4 _GlowGem,_GlowGemTint;
   sampler2D _MainTex;
   float _TigerTime,_Charge;
   float4 _ClipRect;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;float4 world:TEXCOORD1;};
   vary vert(app v){vary o;o.world=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   #include "TigerCueAnimation.cginc"
   fixed4 frag(vary i):SV_Target
   {
    fixed4 color=TigerCueSample(i.uv);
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
