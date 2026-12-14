Shader "PressurePump/Lobby/LightBeam"
{
    Properties { _Color ("Color and Opacity", Color) = (1, 0.85, 0.7, 0.22) }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Pass
        {
            ZWrite Off
            Cull Back
            Blend SrcAlpha One

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float3 worldPosition : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float distanceAlongBeam : TEXCOORD2;
            };

            half4 _Color;

            Interpolators vert(Attributes input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.worldNormal = UnityObjectToWorldNormal(input.normal);
                output.distanceAlongBeam = input.vertex.z;
                return output;
            }

            half4 frag(Interpolators input) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.worldPosition);
                float facing = saturate(dot(normalize(input.worldNormal), view));
                float distanceAlong = input.distanceAlongBeam;
                float ends = smoothstep(0.0, 0.10, distanceAlong)
                    * (1.0 - smoothstep(0.44, 1.0, distanceAlong));
                float concentration = lerp(1.0, 0.32, distanceAlong);
                float opacity = _Color.a * facing * facing * ends * concentration;
                return half4(_Color.rgb, opacity);
            }
            ENDCG
        }
    }
}
