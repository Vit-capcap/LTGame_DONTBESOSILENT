Shader "Map003/Surface"
{
    Properties
    {
        [HideInInspector] _M3ConcreteDark ("Concrete shadow", Color) = (0,0,0,0)
        [HideInInspector] _M3ConcreteBase ("Concrete base", Color) = (0,0,0,0)
        [HideInInspector] _M3LitColor ("Flashlight Base Color", Color) = (0,0,0,0)
        _BaseColor ("Base Color", Color) = (0.25, 0.30, 0.33, 1)
        _Glow ("Glow", Range(0, 2)) = 0
        _Ambient ("Ambient", Range(0, 1)) = 0.35
        _LampResponse ("Lamp Response", Range(0, 1)) = 1
        [HideInInspector] _M3LampCount ("Nearby Lights", Float) = 0
        [HideInInspector] _M3VisibilityFloor ("Nearby visibility", Vector) = (0,5,13,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _M3LitColor;
                half4 _M3ConcreteDark;
                half4 _M3ConcreteBase;
                half _Glow;
                half _Ambient;
                half _LampResponse;
                float4 _M3VisibilityFloor;
            CBUFFER_END

            float _M3LampCount;
            float4 _M3LampPositions[8];
            float4 _M3LampDirections[8];
            float4 _M3LampColors[8];
            #include "Map003Torch.hlsl"
            #include "Map003Vision.hlsl"
            #include "Assets/Scripts/MapCommon/MapConcreteLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                if (_M3ConcreteDark.a > 0.0h)
                {
                    float lampWeight = 0.0;
                    [loop]
                    for (int lamp = 0; lamp < min((int)_M3LampCount, 8); lamp++)
                        lampWeight = max(lampWeight, MapConcreteLampWeight(input.positionWS,
                            _M3LampPositions[lamp], _M3LampDirections[lamp]));
                    half3 concrete = MapConcreteColor(input.positionWS, normal, half3(1, 1, 1),
                        _M3ConcreteDark.rgb, _M3ConcreteBase.rgb, _M3LitColor.rgb, lampWeight);
                    return half4(Map003ApplyVision(input.positionWS, concrete), 1.0h);
                }

                half3 localLight = 0.0h;
                [loop]
                for (int i = 0; i < min((int)_M3LampCount, 8); i++)
                {
                    float3 offset = input.positionWS - _M3LampPositions[i].xyz;
                    float radius = _M3LampPositions[i].w;
                    float d2 = dot(offset, offset);
                    if (d2 >= radius * radius)
                        continue;
                    float distanceToLight = max(sqrt(d2), 0.001);
                    float3 fromLight = offset / distanceToLight;
                    float outer = _M3LampDirections[i].w;
                    float angle = dot(fromLight, _M3LampDirections[i].xyz);
                    float cone = smoothstep(outer, min(1.0, outer + 0.20), angle);
                    float distanceFade = 1.0 - smoothstep(0.25, 1.0, distanceToLight / radius);
                    half facing = saturate(dot(normal, -fromLight));
                    localLight = max(localLight, _M3LampColors[i].rgb * (cone * distanceFade * facing));
                }
                half form = lerp(0.68h, 1.0h, saturate(dot(normal, half3(0.36h, 0.8h, 0.25h))));
                half3 color = _BaseColor.rgb * (_Ambient * form + _Glow + localLight * _LampResponse);
                half3 original = _M3LitColor.a > 0.0h ? _M3LitColor.rgb : _BaseColor.rgb;
                color = lerp(color, original, saturate(max(localLight.r, max(localLight.g, localLight.b))));
                float distanceToEye = distance(_WorldSpaceCameraPos.xyz, input.positionWS);
                float nearby = 1.0 - smoothstep(_M3VisibilityFloor.y, _M3VisibilityFloor.z, distanceToEye);
                color = max(color, original * (_M3VisibilityFloor.x * nearby * form));
                color = Map003RevealColor(input.positionWS, color, original);
                color = Map003ApplyVision(input.positionWS, color);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            Cull Off
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 DepthFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
