Shader "MagicCushion/VioletEnergyUI"
{
 Properties
 {
  [PerRendererData] _MainTex("Texture",2D)="white"{}
  _VioletTime("Animation time",Float)=0
  _Charge("Power",Range(0,1))=0
  _StencilComp("Stencil comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil operation",Float)=0
  _StencilWriteMask("Stencil write mask",Float)=255
  _StencilReadMask("Stencil read mask",Float)=255
  _ColorMask("Color mask",Float)=15

  _PulsarReverse("Pulsar gameplay artwork direction",Float)=0
  _AbyssShortFlame("Additional short broad fire",Range(0,1))=1
  _AbyssLayer("Abyss preview: composite / artwork / fire",Float)=0
  _HandleMotion("Handle motion",Range(0,1))=1
  _EnergyKind("Palette",Float)=0
  _EnergyTint("Energy",Color)=(.58,.25,.9,1)
  _HighlightTint("Gem highlight",Color)=(.72,.55,.95,1)
  _ShaftRange("Shaft layout",Vector)=(.413,.976,.145,.047)
  _GemRegion("Gem layout",Vector)=(.055,.515,.022,.25)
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
   float _PulsarReverse;float _AbyssShortFlame;float _AbyssLayer;float _HandleMotion;float _EnergyKind;float4 _EnergyTint,_HighlightTint,_ShaftRange,_GemRegion;
   sampler2D _MainTex;
   float _VioletTime,_Charge;
   float4 _ClipRect;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;float4 world:TEXCOORD1;};
   vary vert(app v){vary o;o.world=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   #include "VioletEnergyAnimation.cginc"
   fixed4 frag(vary i):SV_Target
   {
    fixed4 color=VioletEnergySample(i.uv);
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
