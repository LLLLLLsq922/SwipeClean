Shader "Hidden/SwipeClean/StainUpdate"
{
    Properties
    {
        _MainTex ("State", 2D) = "black" {}
        _BrushStateTex ("Explicit brush state", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma multi_compile_local _ SWIPECLEAN_EXPLICIT_BRUSH_STATE
            #include "UnityCG.cginc"

            #ifdef SWIPECLEAN_EXPLICIT_BRUSH_STATE
            #define BRUSH_STATE_TEXTURE _BrushStateTex
            #else
            #define BRUSH_STATE_TEXTURE _MainTex
            #endif
            sampler2D BRUSH_STATE_TEXTURE;
            float4 _Stamp0[16];
            float4 _Stamp1[16];
            int _StampCount;

            fixed4 frag(v2f_img input) : SV_Target
            {
                float4 state = tex2D(BRUSH_STATE_TEXTURE, input.uv);

                [loop]
                for (int index = 0; index < _StampCount; index++)
                {
                    float2 center = _Stamp0[index].xy;
                    float radius = max(_Stamp0[index].z, 0.0001);
                    float hardness = saturate(_Stamp0[index].w);
                    float distanceToStamp = distance(input.uv, center);
                    float innerRadius = radius * lerp(0.15, 0.9, hardness);
                    float influence = 1.0 - smoothstep(innerRadius, radius, distanceToStamp);
                    float strength = max(0.0, _Stamp1[index].z);
                    float deltaTime = clamp(_Stamp1[index].w, 0.0, 0.0666667);
                    state.r = max(0.0, state.r - strength * influence * deltaTime);
                }

                return saturate(state);
            }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma multi_compile_local _ SWIPECLEAN_EXPLICIT_BRUSH_STATE
            #include "UnityCG.cginc"

            #ifdef SWIPECLEAN_EXPLICIT_BRUSH_STATE
            #define BRUSH_STATE_TEXTURE _BrushStateTex
            #else
            #define BRUSH_STATE_TEXTURE _MainTex
            #endif
            sampler2D BRUSH_STATE_TEXTURE;
            float4 _AirBrush;
            float4 _AirStep;

            bool OnGlass(float2 uv)
            {
                return all(uv >= 0.0) && all(uv <= 1.0);
            }

            float Transfer(float2 source, float mass, float targetMass)
            {
                float cone = 1.0 - smoothstep(_AirBrush.z * _AirStep.z, _AirBrush.z, distance(source, _AirBrush.xy));
                return min(mass * cone * _AirBrush.w, 1.0 - targetMass);
            }

            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float4 state = tex2D(BRUSH_STATE_TEXTURE, uv);
                float2 next = uv + _AirStep.xy;
                float2 previous = uv - _AirStep.xy;
                float target = OnGlass(next) ? tex2D(BRUSH_STATE_TEXTURE, next).r : 0.0;
                float arriving = OnGlass(previous) ? Transfer(previous, tex2D(BRUSH_STATE_TEXTURE, previous).r, state.r) : 0.0;
                state.r = saturate(state.r - Transfer(uv, state.r, target) + arriving);
                return state;
            }
            ENDHLSL
        }
    }
}

