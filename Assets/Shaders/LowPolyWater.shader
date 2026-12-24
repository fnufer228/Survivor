Shader "Survivor/LowPolyWater"
{
    Properties
    {
        _Shallow ("Shallow Color", Color) = (0.35, 0.75, 0.78, 1)
        _Deep ("Deep Color", Color) = (0.08, 0.36, 0.5, 1)
        _Foam ("Foam Color", Color) = (0.9, 0.97, 1, 1)
        _AlphaShallow ("Shallow Alpha", Range(0, 1)) = 0.55
        _AlphaDeep ("Deep Alpha", Range(0, 1)) = 0.88
        _FoamWidth ("Shore Foam", Range(0, 1)) = 0.16
        _Streaks ("Flow Streaks", Range(0, 1)) = 0.5
        _FlowSpeed ("Flow Speed", Float) = 1.1
        _WaveHeight ("Wave Height", Range(0, 0.2)) = 0.035
        _WaveSpeed ("Wave Speed", Float) = 1.3
        _Swell ("Sea Swell", Range(0, 2)) = 0
        _Shine ("Shine", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _Foam;
                half _AlphaShallow;
                half _AlphaDeep;
                half _FoamWidth;
                half _Streaks;
                float _FlowSpeed;
                float _WaveHeight;
                float _WaveSpeed;
                float _Swell;
                half _Shine;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half2 depth : TEXCOORD2;
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float time = _Time.y * _WaveSpeed;
                float wave = sin(time + world.x * 0.9 + world.z * 0.5) + sin(time * 1.37 + world.z * 1.3 - world.x * 0.6);
                world.y += wave * 0.5 * _WaveHeight * input.color.r;
                float reach = saturate(1 - (distance(world.xz, _WorldSpaceCameraPos.xz) - 250) / 450);
                float swell = sin(_Time.y * 0.9 + world.x * 0.11 + world.z * 0.06) * 0.6 + sin(_Time.y * 0.63 - world.x * 0.05 + world.z * 0.13) * 0.4;
                world.y += swell * _Swell * (0.12 + 0.88 * input.color.r) * reach;
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.uv;
                o.depth = half2(input.color.r, 0);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 normal = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                normal = normal.y < 0 ? -normal : normal;
                normal = normalize(lerp(float3(0, 1, 0), normal, 0.85));

                half depth = saturate(i.depth.x);
                half4 color = lerp(_Shallow, _Deep, depth);
                half alpha = lerp(_AlphaShallow, _AlphaDeep, depth);

                float2 stream = float2(i.uv.x, i.uv.y - _Time.y * _FlowSpeed);
                half patch = Noise(stream * float2(0.55, 0.3)) * 0.6 + Noise(stream * float2(1.3, 0.7) + 17) * 0.4;
                half close = saturate(1.15 - distance(i.positionWS, _WorldSpaceCameraPos) / 320);
                color.rgb *= lerp(1, lerp(0.86, 1.2, floor(patch * 5) / 5), close);

                float2 bent = float2(i.uv.x * 1.1 + (Noise(stream * 0.45) - 0.5) * 1.6, stream.y * 0.24);
                float2 cell = floor(bent);
                float2 local = frac(bent) - 0.5;
                local.x += (Hash(cell + 3.7) - 0.5) * 0.6;
                half taper = saturate(1 - pow(abs(local.y) * lerp(2.2, 4.5, Hash(cell + 9.1)), 2));
                half streak = step(0.72, Hash(cell)) * step(abs(local.x), 0.045 * taper) * step(0.2, depth);
                half ripple = 0.5 + 0.5 * sin(_Time.y * 1.4 + i.uv.y * 0.8 + i.uv.x * 0.5);
                half foam = step(depth, _FoamWidth * (0.55 + 0.45 * ripple));
                half surf = step(0.9, sin(depth * 70 + _Time.y * 0.9 + (Noise(i.uv * 0.12) - 0.5) * 5)) * step(depth, 0.2) * step(0.42, Noise(i.uv * 0.35 + 9)) * step(0.001, _Swell);
                foam = max(foam, surf * 0.8);
                half white = saturate(streak * _Streaks + foam * 0.65);
                color.rgb = lerp(color.rgb, _Foam.rgb, white);
                alpha = lerp(alpha, 0.9, white);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = lerp(0.45, 1, light.shadowAttenuation);
                half3 lighting = light.color * (saturate(dot(normal, light.direction)) * shadow) + SampleSH(normal);

                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 halfway = normalize(view + light.direction);
                half shine = pow(saturate(dot(normal, halfway)), 90) * _Shine * shadow;
                half edge = pow(1 - saturate(dot(normal, view)), 4);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = normal;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light extra = GetAdditionalLight(lightIndex, i.positionWS);
                    lighting += extra.color * (extra.distanceAttenuation * saturate(dot(normal, extra.direction)));
                LIGHT_LOOP_END
                #endif

                half3 result = color.rgb * lighting + light.color * shine;
                result = lerp(result, SampleSH(reflect(-view, normal)) + color.rgb * lighting * 0.4, edge * 0.35);
                result = MixFog(result, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                return half4(result, saturate(alpha + edge * 0.1));
            }
            ENDHLSL
        }
    }

    FallBack Off
}