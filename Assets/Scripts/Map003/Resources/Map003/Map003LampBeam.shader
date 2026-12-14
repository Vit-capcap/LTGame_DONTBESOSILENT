Shader "Map003/LampBeam"
{
    Properties { _BeamColor("Beam Color",Color)=(1,.8,.6,.15) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Map003Vision.hlsl"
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
                half luma = dot(_BeamColor.rgb, half3(.2126h,.7152h,.0722h));
                half3 tint = lerp(luma.xxx, _BeamColor.rgb, .25h);
                half3 distant = Map003ApplyVision(input.positionWS, tint);
                return half4(distant,_BeamColor.a*angle*startFade*endFade*(1.0-Map003VisionFade(input.positionWS)));
            }
            ENDHLSL
        }
    }
}
