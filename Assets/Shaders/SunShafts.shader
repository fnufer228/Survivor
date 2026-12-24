Shader "Survivor/SunShafts"
{
    Properties
    {
        _Length ("Length", Range(0, 1)) = 0.75
        _Power ("Power", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SunShafts"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Length;
            float _Power;
            float4 _ShaftDirection;
            float4 _ShaftColor;

            #define SAMPLES 20

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_ProjectionParams.z < 100 || dot(_ShaftColor.rgb, 1) < 0.001) return 0;

                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float facing = dot(forward, _ShaftDirection.xyz);
                if (facing < 0.05) return 0;

                float4 clip = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + _ShaftDirection.xyz * 500, 1));
                float2 sun = clip.xy / clip.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                sun.y = _ProjectionParams.x < 0 ? 1 - sun.y : sun.y;
                #endif

                float2 uv = input.texcoord;
                float2 way = (sun - uv) * _Length / SAMPLES;
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                float light = 0;
                float weight = 1;
                float total = 0;
                float2 at = uv + way * jitter;
                for (int i = 0; i < SAMPLES; i++)
                {
                    float2 inside = step(0, at) * step(at, 1);
                    float sky = step(620, LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams));
                    float2 gap = (at - sun) * float2(_ScreenParams.x / _ScreenParams.y, 1);
                    light += sky * inside.x * inside.y * weight * exp(-dot(gap, gap) * 7);
                    total += weight;
                    weight *= 0.95;
                    at += way;
                }

                float glow = light / total * smoothstep(0.05, 0.5, facing) * _Power;
                return half4(_ShaftColor.rgb * glow * 0.5, 0);
            }
            ENDHLSL
        }
    }
}
