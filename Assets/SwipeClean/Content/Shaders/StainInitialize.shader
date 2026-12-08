Shader "Hidden/SwipeClean/StainInitialize"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float FilmNoise(float2 coordinate)
            {
                float2 cell = floor(coordinate);
                float2 blend = frac(coordinate);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float bottom = lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x);
                float top = lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), blend.x);
                return lerp(bottom, top, blend.y);
            }

            fixed4 frag(v2f_img input) : SV_Target
            {
                // A slanted fingertip impression with an offset ridge core.
                float2 local = input.uv - float2(0.50, 0.51);
                float2 finger = float2(dot(local, float2(0.94, 0.342)),
                    dot(local, float2(-0.342, 0.94))) / float2(0.30, 0.36);
                float patchiness = FilmNoise(finger * 7.0);
                float2 outline = finger;
                outline.x += 0.12 * finger.y * finger.y;
                float film = 1.0 - smoothstep(0.72, 1.03, length(outline) + (patchiness - 0.5) * 0.12);

                float2 core = finger - float2(-0.14, 0.20);
                core.x += 0.29 * core.y * core.y;
                core.y *= 0.72;
                float ridgePhase = length(core) * 16.0 + (patchiness - 0.5) * 0.32;
                float ridge = smoothstep(-0.22, 0.77, cos(ridgePhase * 6.2831853));
                float brokenContact = smoothstep(0.20, 0.64, FilmNoise(finger * float2(18.0, 25.0)));
                float pressure = lerp(0.60, 1.0, smoothstep(-0.95, 0.42, finger.y));

                float oilMass = film * pressure * (0.15 + 0.15 * patchiness +
                    ridge * lerp(0.10, 0.52, brokenContact));
                return fixed4(saturate(oilMass), 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}

