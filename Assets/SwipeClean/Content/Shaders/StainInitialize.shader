Shader "Hidden/SwipeClean/StainInitialize"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            int _StainKind;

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

            float DustGrain(uint2 cell)
            {
                // Hash the grid as integers so mobile floating-point precision cannot erase the grains.
                uint bits = cell.x * 0x9e3779b9u + cell.y * 0x85ebca6bu;
                bits ^= bits >> 16;
                bits *= 0x7feb352du;
                bits ^= bits >> 15;
                bits *= 0x846ca68bu;
                bits ^= bits >> 16;
                return float(bits & 255u) / 255.0;
            }

            float4 frag(v2f_img input) : SV_Target
            {
                if (_StainKind == 1)
                {
                    float2 edgeDistance = min(input.uv, 1.0 - input.uv);
                    float rim = 1.0 - smoothstep(0.0, 0.18, min(edgeDistance.x, edgeDistance.y));
                    float cloud = FilmNoise(input.uv * float2(8.0, 13.0));
                    uint2 grainCell = (uint2)floor(saturate(input.uv) * 315.0);
                    float grains = smoothstep(0.58, 0.98, DustGrain(grainCell));
                    return float4(0.07 + 0.14 * cloud + 0.09 * rim + grains * 0.13, 0.0, 0.0, 0.0);
                }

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
                return float4(saturate(oilMass), 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}

