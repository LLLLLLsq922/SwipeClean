Shader "Hidden/SwipeClean/CoverageReduce"
{
    Properties
    {
        _MainTex ("State", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            int _InputIsPacked;

            float DecodeMass(float2 packed)
            {
                return dot(packed, float2(65280.0, 255.0)) / 65535.0;
            }

            float4 frag(v2f_img input) : SV_Target
            {
                float2 offset = _MainTex_TexelSize.xy * 0.5;
                float2 sum = tex2D(_MainTex, input.uv + float2(-offset.x, -offset.y)).rg;
                sum += tex2D(_MainTex, input.uv + float2(offset.x, -offset.y)).rg;
                sum += tex2D(_MainTex, input.uv + float2(-offset.x, offset.y)).rg;
                sum += tex2D(_MainTex, input.uv + float2(offset.x, offset.y)).rg;
                float2 average = sum * 0.25;
                float mean = _InputIsPacked == 0 ? average.r : DecodeMass(average);

                // Preserve small amounts of oil with two bytes on the same RGBA8 target.
                float mass16 = floor(saturate(mean) * 65535.0 + 0.5);
                float highByte = floor(mass16 / 256.0);
                return float4(highByte, mass16 - highByte * 256.0, 0.0, 255.0) / 255.0;
            }
            ENDHLSL
        }
    }
}

