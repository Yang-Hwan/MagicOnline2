Shader "MagicCushion/CobraRigUI"
{
 Properties
 {
  [PerRendererData] _MainTex("Texture",2D)="white"{}
  _CobraTime("Animation time",Float)=0
  _Charge("Power",Range(0,1))=0
  _StencilComp("Stencil comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil operation",Float)=0
  _StencilWriteMask("Stencil write mask",Float)=255
  _StencilReadMask("Stencil read mask",Float)=255
  _ColorMask("Color mask",Float)=15

  _HeadAtlas("Nine head and neck views",2D)="white"{}
  _RigidCue("Restored rigid cue",2D)="white"{}
  _CoilArt("Isolated coils",2D)="white"{}
  _CueAspect("Artwork aspect",Float)=.15446
  _PoseOverride("Pose preview (-1: animate)",Float)=-1
  _RigLayer("Layer preview",Float)=0
  _CoilRect("Coil bounds",Vector)=(0,0,1,1)

  _HeadRect4("Frame 4",Vector)=(0,0,1,1)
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
   sampler2D _HeadAtlas,_RigidCue,_CoilArt;float _RigLayer,_CueAspect,_PoseOverride;float4 _CoilRect;
   float4 _HeadRect4;
   sampler2D _MainTex;
   float _CobraTime,_Charge;
   float4 _ClipRect;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;float4 world:TEXCOORD1;};
   vary vert(app v){vary o;o.world=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   #include "CobraRigAnimation.cginc"
   fixed4 frag(vary i):SV_Target
   {
    fixed4 color=CobraRigSample(i.uv);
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
