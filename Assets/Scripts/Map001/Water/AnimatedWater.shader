Shader "Custom/AnimatedWaterURP"
{
    Properties
    {
        [HideInInspector] _MapSpotCount ("Spot Count", Float) = 0
        [HideInInspector] _RippleCount ("Ripple Count", Float) = 0
        _DarkColor ("Dark Color", Color) = (0.015, 0.055, 0.12, 1)
        _BrightColor ("Bright Color", Color) = (0.06, 0.28, 0.42, 1)
        _SpotColor ("Color Under Lamp", Color) = (0.22, 0.68, 0.82, 1)
        _WaveHeight ("Wave Height", Range(0, 0.5)) = 0.12
        _WaveScale ("Wave Scale", Float) = 0.12
        _WaveSpeed ("Wave Speed", Float) = 0.8
        _CausticsStrength ("Caustics Strength", Range(0, 2)) = 0.35
        _Opacity ("Opacity", Range(0, 1)) = 0.92
        [HideInInspector] _LightsOn ("Bright Mode", Float) = 1
        [HideInInspector] _MapWaterTime ("Animation Time", Float) = 0
        [HideInInspector] _RippleSpeed ("Ripple Speed", Float) = 4
        [HideInInspector] _RippleLifetime ("Ripple Lifetime", Float) = 3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Lighting/SpotlightFalloff.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DarkColor;
                half4 _BrightColor;
                half4 _SpotColor;
                float _WaveHeight;
                float _WaveScale;
                float _WaveSpeed;
                float _CausticsStrength;
                float _Opacity;
                float _LightsOn;
                float _MapWaterTime;
                float _RippleSpeed;
                float _RippleLifetime;
            CBUFFER_END

            float _RippleCount;
            float4 _RippleData[16];

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            float Wave(float2 worldXZ, float time)
            {
                float2 p = worldXZ * _WaveScale;
                return 0.5 * sin(dot(p, float2(1.2, 0.8)) + time)
                     + 0.3 * cos(dot(p, float2(0.7, -1.4)) + time * 0.75)
                     + 0.2 * sin(dot(p, float2(1.8, 1.8)) - time * 0.55);
            }

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                float displacement = Wave(output.positionWS.xz, _MapWaterTime * _WaveSpeed) * _WaveHeight;
                output.positionWS += TransformObjectToWorldDir(float3(0, 1, 0)) * displacement;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Ripples(float2 worldXZ)
            {
                float strength = 0.0;
                [loop]
                for (int i = 0; i < min((int)_RippleCount, 16); ++i)
                {
                    float4 ripple = _RippleData[i];
                    float age = _MapWaterTime - ripple.z;
                    if (age < 0.0 || age >= _RippleLifetime)
                        continue;
                    float width = (distance(worldXZ, ripple.xy) - age * _RippleSpeed) / 0.75;
                    strength += exp(-width * width) * ripple.w * (1.0 - age / _RippleLifetime);
                }
                return saturate(strength);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _MapWaterTime * _WaveSpeed;
                float2 p = input.positionWS.xz;
                float wave = Wave(p, time);
                float light = MapSpotlightInfluence(input.positionWS);
                half3 baseColor = lerp(_DarkColor.rgb, _BrightColor.rgb, _LightsOn);
                half3 color = lerp(baseColor, _SpotColor.rgb, light) * (1.0 + wave * 0.16);
                float caustics = smoothstep(0.42, 0.84, Wave(p * 2.6, time * 0.65));
                color += caustics * _CausticsStrength * lerp(0.04, 0.18, light) * lerp(0.35, 1.0, _LightsOn);
                color += Ripples(p) * lerp(0.06, 0.18, _LightsOn);
                return half4(saturate(color), _Opacity);
            }
            ENDHLSL
        }
    }
}
