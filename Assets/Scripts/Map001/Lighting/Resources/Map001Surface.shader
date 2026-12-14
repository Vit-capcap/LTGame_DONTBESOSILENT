Shader "Map001/Surface"
{
    Properties
    {
        [HideInInspector] _MapSpotCount ("Spot Count", Float) = 0
        _BaseMap ("Texture", 2D) = "white" {}
        _MapTint ("Base Color", Color) = (1, 1, 1, 1)
        _MapDarkTint ("Color Without Light", Color) = (0, 0, 0, 0)
        _MapLitColor ("Color Under Lamp", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../SpotlightFalloff.hlsl"
            #include "Assets/Scripts/MapCommon/MapConcreteLighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _MapTint;
                half4 _MapDarkTint;
                half4 _MapLitColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 dark = _MapDarkTint.a > 0.0h ? _MapDarkTint.rgb : _MapTint.rgb * .43h;
                half3 color = MapConcreteColor(input.positionWS, input.normalWS, textureColor, dark,
                    _MapTint.rgb, _MapLitColor.rgb, MapSpotlightInfluence(input.positionWS));
                return half4(PlayerSceneTint(input.positionWS, color), 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
