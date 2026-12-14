Shader "PressurePump/Map002/LampBeam"
{
    Properties { _BeamColor("Beam Color",Color)=(1,.8,.6,.15) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float distanceAlong:TEXCOORD2; };
            V Vert(A input)
            {
                V output;
                output.positionWS=TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS=TransformWorldToHClip(output.positionWS);
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.distanceAlong=input.uv.y;
                return output;
            }
            half4 Frag(V input):SV_Target
            {
                half angle=abs(dot(normalize(input.normalWS),SafeNormalize(GetWorldSpaceViewDir(input.positionWS))));
                half endFade=1-smoothstep(.51,1,input.distanceAlong);
                half startFade=smoothstep(0,.12,input.distanceAlong);
                return half4(_BeamColor.rgb,_BeamColor.a*angle*startFade*endFade);
            }
            ENDHLSL
        }
    }
}
