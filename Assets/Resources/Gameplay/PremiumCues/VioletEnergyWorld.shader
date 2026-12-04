Shader "MagicCushion/VioletEnergyWorld"
{
 Properties { [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test",Float)=4 _MainTex("Artwork",2D)="white"{} _VioletTime("Animation time",Float)=0 _Charge("Power",Range(0,1))=0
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
   float _PulsarReverse;float _AbyssShortFlame;float _AbyssLayer;float _HandleMotion;float _EnergyKind;float4 _EnergyTint,_HighlightTint,_ShaftRange,_GemRegion;
   sampler2D _MainTex;float _VioletTime,_Charge;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   vary vert(app v){vary o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   #include "VioletEnergyAnimation.cginc"
   fixed4 frag(vary i):SV_Target { return VioletEnergySample(i.uv)*i.color; }
   ENDCG
  }
 }
}
