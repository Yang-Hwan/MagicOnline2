Shader "MagicCushion/CobraRigWorld"
{
 Properties { [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test",Float)=4 _MainTex("Artwork",2D)="white"{} _CobraTime("Animation time",Float)=0 _Charge("Power",Range(0,1))=0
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
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Blend SrcAlpha OneMinusSrcAlpha
  ZWrite Off
  ZTest [_ZTest]
  Cull Off
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _HeadAtlas,_RigidCue,_CoilArt;float _RigLayer,_CueAspect,_PoseOverride;float4 _CoilRect;
   float4 _HeadRect4;
   sampler2D _MainTex;float _CobraTime,_Charge;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   vary vert(app v){vary o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   #include "CobraRigAnimation.cginc"
   fixed4 frag(vary i):SV_Target { return CobraRigSample(i.uv)*i.color; }
   ENDCG
  }
 }
}
