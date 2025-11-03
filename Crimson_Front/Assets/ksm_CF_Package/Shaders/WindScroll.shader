Shader "CrimsonFront/Unlit/WindScroll"
{
    Properties{
        _MainTex ("Sprite", 2D) = "white" {}
        _Color   ("Tint", Color) = (1,1,1,1)
        _Opacity ("Opacity", Range(0,1)) = 1
        _Tiling  ("Tiling (x,y)", Vector) = (1,1,0,0)
        _Offset  ("Offset (x,y)", Vector) = (0,0,0,0)
    }
    SubShader{
        Tags{ "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off

        Pass{
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Opacity;
            float4 _Tiling; // xy만 사용
            float4 _Offset; // xy만 사용

            struct appdata {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                fixed4 color  : COLOR;
            };
            struct v2f {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                fixed4 col : COLOR;
            };

            v2f vert (appdata v){
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float2 uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uv = uv * _Tiling.xy + _Offset.xy;
                o.col = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target{
                fixed4 c = tex2D(_MainTex, i.uv) * i.col;
                c.a *= _Opacity;
                return c;
            }
            ENDCG
        }
    }
}
