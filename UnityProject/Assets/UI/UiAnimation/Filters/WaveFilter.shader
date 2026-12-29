// A UI Toolkit custom filter: ripples the element's rendered image.
// _Amplitude: offset as a fraction of the element size. _Phase: wave phase in radians.
Shader "UI/WaveFilter"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Blend One Zero
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _UIE_OUTPUT_LINEAR

            #include "UnityCG.cginc"
            #include "UnityUIEFilter.cginc"

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                uint rectIndex : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Amplitude;
            float _Phase;

            v2f vert (FilterVertexInput v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.rectIndex = GetFilterRectIndex(v);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // The element's image sits in a rect of the filter atlas: work in 0-1 inside that rect.
                float4 rect = GetFilterUVRect(i.rectIndex);
                float2 local = (i.uv - rect.xy) / rect.zw;
                local.x += sin(local.y * 18.0 + _Phase) * _Amplitude;
                local.y += sin(local.x * 11.0 + _Phase * 0.7) * _Amplitude * 0.5;

                half4 col = half4(0, 0, 0, 0);
                if (all(local >= 0.0) && all(local <= 1.0))
                    col = tex2D(_MainTex, local * rect.zw + rect.xy);

                #if _UIE_OUTPUT_LINEAR
                col.rgb = GammaToLinearSpace(col.rgb);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
