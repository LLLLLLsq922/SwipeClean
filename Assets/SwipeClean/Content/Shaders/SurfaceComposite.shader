Shader "Hidden/SwipeClean/SurfaceComposite"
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
            int _StainKind;

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float mass = tex2D(_MainTex, uv).r;
                float2 centered = uv - 0.5;
                float vignette = 1.0 - 0.30 * dot(centered, centered);
                float3 glass = lerp(float3(0.055, 0.14, 0.20), float3(0.25, 0.49, 0.57), uv.y) * vignette;

                // The oil scatters the light across a wider band than the clean glass.
                float lightDistance = abs(uv.x + uv.y * 0.51 - 0.74);
                float windowReflection = (1.0 - smoothstep(0.03, 0.30, lightDistance)) * 0.09;
                float reflectionEdge = (1.0 - smoothstep(0.003, 0.014, abs(lightDistance - 0.055))) * 0.045;
                glass += (windowReflection + reflectionEdge) * float3(0.75, 0.92, 1.0);

                if (_StainKind == 1)
                {
                    float opacity = saturate(mass * 2.65);
                    float3 dust = lerp(float3(0.47, 0.42, 0.33), float3(0.76, 0.69, 0.55), saturate(mass * 2.0));
                    return fixed4(lerp(glass, dust, opacity), 1.0);
                }

                float sheen = 1.0 - smoothstep(0.04, 0.32, lightDistance);
                float3 oilHaze = lerp(float3(0.38, 0.41, 0.45), float3(0.74, 0.66, 0.53), sheen);
                float oilOpacity = smoothstep(0.0, 0.70, mass);
                float3 color = lerp(glass, oilHaze, oilOpacity * 0.84);
                return fixed4(saturate(color), 1.0);
            }
            ENDHLSL
        }
    }
}

