Shader "PressurePump/Map002/MonsterGlow"
{
    Properties { _GlowColor("Glow color", Color) = (1, .08, .045, .7) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                output.uv=input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half distanceToCenter=length(input.uv*2-1);
                half soft=1-smoothstep(.1,1,distanceToCenter);
                half ring=(1-smoothstep(.025,.095,abs(distanceToCenter-.71)))*.23;
                return half4(_GlowColor.rgb,_GlowColor.a*saturate(.77*soft+ring));
            }
            ENDHLSL
        }
    }
}
