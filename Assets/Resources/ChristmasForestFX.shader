Shader "MagicCushion/ChristmasForest"
{
    Properties
    {
        [PerRendererData] _MainTex ("Forest", 2D) = "white" {}
        _Flicker ("Light movement", Float) = 1
        _Narrow ("Narrow gutter correction", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half _Flicker;
            float _Narrow;
            float4 _ForestEdges;
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }

            // Source pixel positions stay attached to the painting across crops and canvases.
            float glow(float2 p,float2 center,float radius,float t,float phase)
            {
                float2 d=(p-center)/radius;
                float weight=saturate(1-dot(d,d));
                return weight*weight*(.55+.29*sin(t*1.91+phase)+.16*sin(t*3.37+phase*2.3));
            }

            half4 frag(Varyings i):SV_Target
            {
                float2 uv=i.uv;
                float cover=1;
                bool wing=uv.x<0;
                if(wing)
                {
                    float x=-uv.x*1920;
                    float y=(1-uv.y)*1080;
                    float edge=min(x,1920-x)-_ForestEdges.w;
                    // Signed distance to the outer rail. The feather stays outside the cloth.
                    float2 q=float2(49-edge,max(170-y,y-1075)+49);
                    float distanceToRail=length(max(q,0))+min(max(q.x,q.y),0)-49;
                    cover=smoothstep(-1.2,1.2,distanceToRail)*(1-smoothstep(145,250,edge));
                    // Continue the same atlas edge under the slanted portraits, with
                    // a slight vertical shift so the branches don't repeat symmetrically.
                    float du=edge*(1-.002*edge)*_ForestEdges.z;
                    uv.x=x<960 ? _ForestEdges.x-du : _ForestEdges.y+du;
                    uv.y+=sin(edge*.028)*.018*sin(uv.y*3.14159);
                }
                // Keep the moon round and the roof low on 16:9 screens. Blend into the
                // unmodified sky and path to avoid a hard change in scale.
                float dy=(1-uv.y)-.214;
                uv.y-=_Narrow*dy*(uv.x>.5?.60:.36)*(1-smoothstep(.045,.21,abs(dy)));
                half4 c=tex2D(_MainTex,uv);
                float2 p=float2(uv.x,1-uv.y)*float2(1024,1536);
                float t=_Time.y;
                if(p.x<512)
                {
                    if(!wing && p.y<246 && p.x>258)
                    {
                        float h=(245-p.y)/208;
                        float a=h*12-t*1.15;
                        float center=365-39*h+(3+14*h)*sin(a)+7*h*sin(2.4*a+t*.31);
                        float width=6+29*h+4*h*sin(a*2.3);
                        float dx=(p.x-center)/width;
                        float density=exp2(-1.8*dx*dx)*(.78+.22*sin(a*2.7+dx));
                        density*=smoothstep(0,.06,h)*(1-smoothstep(.22,1,h));
                        c.rgb=lerp(c.rgb,half3(.68,.78,.91),.46*density);
                    }
                    if(_Flicker>0 && p.y>295 && p.y<1130)
                    {
                        float light=0;
                        if(p.y<580)
                        {
                            light=glow(p,float2(290,370),65,t,0)
                                +glow(p,float2(216,467),67,t,2)
                                +glow(p,float2(286,466),55,t,4)
                                +glow(p,float2(357,470),66,t,1)
                                +glow(p,float2(440,480),53,t,3);
                        }
                        else if(p.y<860) light=glow(p,float2(462,731),74,t,5);
                        else light=glow(p,float2(460,1034),88,t,7);
                        c.rgb+=half3(.42,.24,.075)*light;
                    }
                }
                if(wing)
                {
                    c.rgb=lerp(c.rgb,half3(.018,.05,.105),.10);
                    c.a*=cover;
                }
                return c*i.tint;
            }
            ENDCG
        }
    }
}
