
Shader "Custom/AnimatedWater"
{
    Properties
    {
        _WaterColor ("Base Water Color", Color) = (0.015, 0.12, 0.18, 0.88)
        _WaterBrightness ("Water Brightness", Range(0, 1)) = 0.05

        _WaveHeight ("Wave Height", Range(0, 1)) = 0.35
        _WaveSpeed ("Wave Speed", Range(0, 3)) = 1.2
        _WaveScale ("Wave Scale", Range(0.005, 0.2)) = 0.055

        _Smoothness ("Smoothness", Range(0, 1)) = 0.94
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.65

        [Header(LOCAL SPOTLIGHT COLORS)]
        _LightZoneColor1 ("Inner Light Color", Color) = (0.25, 0.85, 1, 1)
        _LightZoneColor2 ("Middle Light Color", Color) = (0.08, 0.48, 0.75, 1)
        _LightZoneColor3 ("Outer Light Color", Color) = (0.025, 0.18, 0.35, 1)

        _LightZoneStrength ("Zone Color Strength", Range(0, 2)) = 0.8
        _LightZoneSoftness ("Zone Edge Softness", Range(0.01, 0.3)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _FORWARD_PLUS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColor;
                float _WaterBrightness;

                float _WaveHeight;
                float _WaveSpeed;
                float _WaveScale;

                float _Smoothness;
                float _RippleStrength;

                float4 _LightZoneColor1;
                float4 _LightZoneColor2;
                float4 _LightZoneColor3;

                float _LightZoneStrength;
                float _LightZoneSoftness;
            CBUFFER_END

            // LightMode sẽ truyền vị trí và bán kính
            // của từng Spotlight vào các mảng này.
            #define MAX_WATER_SPOTLIGHTS 16

            int _WaterSpotCount;

            float4 _WaterSpotPositions[MAX_WATER_SPOTLIGHTS];
            float4 _WaterSpotParams[MAX_WATER_SPOTLIGHTS];

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            // =================================================
            // WAVE ANIMATION
            // =================================================

            float WaveHeightAt(float2 p)
            {
                float t = _Time.y * _WaveSpeed;

                float w1 = sin(
                    dot(p, float2(0.82, 0.57)) * _WaveScale + t
                );

                float w2 = sin(
                    dot(p, float2(-0.45, 0.89)) *
                    _WaveScale * 1.8 - t * 0.83
                );

                float w3 = sin(
                    dot(p, float2(0.92, -0.38)) *
                    _WaveScale * 2.7 + t * 0.62
                );

                float w4 = sin(
                    dot(p, float2(0.28, 0.96)) *
                    _WaveScale * 4.5 - t * 1.35
                );

                float mainWaves =
                    w1 * 0.42 +
                    w2 * 0.28 +
                    w3 * 0.18 +
                    w4 * 0.12;

                float ripple1 = sin(
                    dot(p, float2(0.8, 0.6)) *
                    _WaveScale * 12.0 + t * 2.1
                );

                float ripple2 = sin(
                    dot(p, float2(-0.6, 0.8)) *
                    _WaveScale * 9.0 - t * 1.7
                );

                float smallRipples = ripple1 * ripple2;

                return mainWaves * _WaveHeight
                    + smallRipples * _RippleStrength * 0.06;
            }

            // =================================================
            // WATER NORMAL
            // =================================================

            float3 CalculateWaterNormal(float2 p)
            {
                float e = 0.35;

                float hL = WaveHeightAt(p - float2(e, 0));
                float hR = WaveHeightAt(p + float2(e, 0));

                float hD = WaveHeightAt(p - float2(0, e));
                float hU = WaveHeightAt(p + float2(0, e));

                float dx = (hR - hL) / (2.0 * e);
                float dz = (hU - hD) / (2.0 * e);

                return normalize(float3(-dx, 1.0, -dz));
            }

            // =================================================
            // THREE-LEVEL LOCAL LIGHT ZONES
            // =================================================

            float3 CalculateLocalWaterColor(
                float3 positionWS,
                float3 baseColor
            )
            {
                float3 result = baseColor;
                float strongestInfluence = 0.0;

                float softness = max(_LightZoneSoftness, 0.001);

                int count = min(
                    _WaterSpotCount,
                    MAX_WATER_SPOTLIGHTS
                );

                for (int i = 0; i < count; i++)
                {
                    float3 lightPosition =
                        _WaterSpotPositions[i].xyz;

                    float radius = _WaterSpotParams[i].x;
                    float strength = _WaterSpotParams[i].y;

                    if (radius <= 0.001)
                        continue;

                    // Khoảng cách trên mặt phẳng XZ.
                    float2 delta =
                        positionWS.xz - lightPosition.xz;

                    float distanceXZ = length(delta);

                    float radial = distanceXZ / radius;

                    if (radial >= 1.0)
                        continue;

                    // Ba cấp màu từ tâm ra ngoài.
                    float transition1 = smoothstep(
                        0.333 - softness,
                        0.333 + softness,
                        radial
                    );

                    float transition2 = smoothstep(
                        0.666 - softness,
                        0.666 + softness,
                        radial
                    );

                    float3 zoneColor = lerp(
                        _LightZoneColor1.rgb,
                        _LightZoneColor2.rgb,
                        transition1
                    );

                    zoneColor = lerp(
                        zoneColor,
                        _LightZoneColor3.rgb,
                        transition2
                    );

                    // Làm mềm biên ngoài vùng sáng.
                    float edgeFade = 1.0 - smoothstep(
                        1.0 - softness,
                        1.0,
                        radial
                    );

                    float influence =
                        edgeFade *
                        strength *
                        _LightZoneStrength;

                    // Khi nhiều đèn chồng lấn,
                    // lấy vùng có ảnh hưởng mạnh nhất.
                    if (influence > strongestInfluence)
                    {
                        strongestInfluence = influence;

                        result = lerp(
                            baseColor,
                            zoneColor,
                            saturate(influence)
                        );
                    }
                }

                return result;
            }

            // =================================================
            // VERTEX
            // =================================================

            Varyings vert(Attributes input)
            {
                Varyings output;

                float3 positionWS =
                    TransformObjectToWorld(input.positionOS.xyz);

                positionWS.y += WaveHeightAt(positionWS.xz);

                output.positionWS = positionWS;

                output.positionCS =
                    TransformWorldToHClip(positionWS);

                return output;
            }

            // =================================================
            // ADDITIONAL SPOTLIGHT LIGHTING
            // =================================================

            float3 CalculateAdditionalLighting(
                float3 positionWS,
                float3 normal,
                float3 viewDir
            )
            {
                float3 lighting = 0.0;

                #if defined(_ADDITIONAL_LIGHTS)

                    uint lightCount = GetAdditionalLightsCount();

                    for (uint i = 0u; i < lightCount; i++)
                    {
                        Light light = GetAdditionalLight(
                            i,
                            positionWS
                        );

                        float3 lightDir =
                            normalize(light.direction);

                        float diffuse = saturate(
                            dot(normal, lightDir)
                        );

                        float3 halfDir = normalize(
                            lightDir + viewDir
                        );

                        float specularPower = lerp(
                            24.0,
                            192.0,
                            _Smoothness
                        );

                        float specular = pow(
                            saturate(dot(normal, halfDir)),
                            specularPower
                        );

                        float attenuation =
                            light.distanceAttenuation *
                            light.shadowAttenuation;

                        lighting +=
                            light.color *
                            attenuation *
                            (
                                diffuse * 0.65 +
                                specular * 1.2
                            );
                    }

                #endif

                return lighting;
            }

            // =================================================
            // FRAGMENT
            // =================================================

            half4 frag(Varyings input) : SV_Target
            {
                float3 normal =
                    CalculateWaterNormal(input.positionWS.xz);

                float3 viewDir = normalize(
                    GetWorldSpaceViewDir(input.positionWS)
                );

                // Main light.
                Light mainLight = GetMainLight();

                float3 lightDir =
                    normalize(mainLight.direction);

                float diffuse = saturate(
                    dot(normal, lightDir)
                );

                float fresnel = pow(
                    1.0 - saturate(dot(normal, viewDir)),
                    4.0
                );

                float3 halfDir = normalize(
                    lightDir + viewDir
                );

                float specularPower = lerp(
                    24.0,
                    192.0,
                    _Smoothness
                );

                float specular = pow(
                    saturate(dot(normal, halfDir)),
                    specularPower
                );

                float ripplePattern = sin(
                    input.positionWS.x * _WaveScale * 18.0 +
                    input.positionWS.z * _WaveScale * 15.0 +
                    _Time.y * _WaveSpeed * 2.0
                );

                // Màu nước nền.
                float3 baseColor = _WaterColor.rgb;

                float3 ambientColor =
                    baseColor * 0.18;

                float3 mainDiffuse =
                    baseColor *
                    diffuse *
                    mainLight.color *
                    mainLight.shadowAttenuation *
                    0.45;

                float3 mainSpecular =
                    mainLight.color *
                    specular *
                    mainLight.shadowAttenuation *
                    1.2;

                // Ánh sáng từ Spotlight.
                float3 additionalLighting =
                    CalculateAdditionalLighting(
                        input.positionWS,
                        normal,
                        viewDir
                    );

                float3 fresnelColor =
                    float3(0.12, 0.28, 0.34) * fresnel;

                float3 rippleColor =
                    baseColor *
                    ripplePattern *
                    _RippleStrength *
                    0.08;

                float3 finalColor =
                    ambientColor +
                    mainDiffuse +
                    mainSpecular +
                    additionalLighting * baseColor +
                    fresnelColor +
                    rippleColor;

                // Ba cấp màu cục bộ trên mặt nước.
                finalColor = CalculateLocalWaterColor(
                    input.positionWS,
                    finalColor
                );

                // Giữ tương thích thuộc tính cũ.
                finalColor *= _WaterBrightness;

                float finalAlpha = lerp(
                    1.0,
                    _WaterColor.a,
                    _WaterBrightness
                );

                return half4(finalColor, finalAlpha);
            }

            ENDHLSL
        }
    }
}
