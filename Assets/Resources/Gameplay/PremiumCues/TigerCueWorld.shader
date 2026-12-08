Shader "MagicCushion/TigerCueWorld"
{
 Properties { [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test",Float)=4 _MainTex("Artwork",2D)="white"{} _TigerTime("Animation time",Float)=0 _Charge("Power",Range(0,1))=0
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
   float4 _TorsoX,_TorsoY,_HeadProfile,_HeadRoot,_FixedRegion;
   float _BreathAmount,_HeadAmount;
   float4 _GlowGem,_GlowGemTint;
   sampler2D _MainTex;float _TigerTime,_Charge;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   vary vert(app v){vary o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   #include "TigerCueAnimation.cginc"
   fixed4 frag(vary i):SV_Target { return TigerCueSample(i.uv)*i.color; }
   ENDCG
  }
 }
}
