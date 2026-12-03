Shader "MagicCushion/PhotonCueWorld"
{
 Properties { [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test",Float)=4 _MainTex("Artwork",2D)="white"{} _PhotonTime("Animation time",Float)=0 _Charge("Power",Range(0,1))=0 }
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
   sampler2D _MainTex;
   float _PhotonTime,_Charge;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct vary {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   vary vert(app v){vary o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   fixed4 frag(vary i):SV_Target
   {
    fixed4 c=tex2D(_MainTex,i.uv)*i.color;
    float blade=smoothstep(.335,.365,i.uv.x)*(1-smoothstep(.985,1,i.uv.x));
    float core=exp(-abs(i.uv.y-.5)*65);
    float pulse=.12+.035*sin(_PhotonTime*2.5)+_Charge*.22;
    float packet=pow(saturate(sin((i.uv.x-.35)*36-_PhotonTime*(5+_Charge*12))),12);
    c.rgb+=blade*(float3(.1,.75,1)*pulse+float3(.55,1,1)*core*(.1+_Charge*.2+packet*_Charge*.25));
    return c;
   }
   ENDCG
  }
 }
}
