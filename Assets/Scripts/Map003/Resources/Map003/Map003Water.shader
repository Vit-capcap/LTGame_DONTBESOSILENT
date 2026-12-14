Shader "Map003/Water"
{
    Properties
    {
        [HideInInspector] _M3LitColor ("Flashlight Base Color", Color) = (0,0,0,0)
        _BaseColor ("Water Color", Color) = (0.035, 0.24, 0.27, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.7
        _WaveSpeed ("Wave Speed", Float) = 1
        _WaveStrength ("Wave Strength", Range(0, .5)) = .19
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _M3LitColor;
                half _Opacity;
                float _WaveSpeed;
                float _WaveStrength;
            CBUFFER_END
            #include "Map003Torch.hlsl"
            #include "Map003Vision.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                float3 w = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(w);
                output.positionWS = w;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _WaveSpeed;
                float2 p = input.positionWS.xz;
                float ripple = sin(dot(p, float2(0.27, 0.49)) + time * 0.73) *
                    sin(dot(p, float2(-0.72, 0.25)) - time * 0.63);
                float secondary = sin(dot(p,float2(1.3,-.9))-time*1.4) *
                    sin(dot(p,float2(.7,1.6))+time*.96);
                float waves = ripple*.74+secondary*.26;
                half3 color = _BaseColor.rgb * (.58+waves*_WaveStrength) +
                    smoothstep(.58,.92,waves) * (_WaveStrength*.16);
                return half4(Map003ApplyVision(input.positionWS, Map003RevealColor(input.positionWS, color, _M3LitColor.a > 0.0h ? _M3LitColor.rgb : _BaseColor.rgb)), _Opacity);
            }
            ENDHLSL
        }
    }
}
