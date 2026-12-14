Shader "PressurePump/Lobby/FloorPool"
{
    Properties { _Color ("Color and Strength", Color) = (1, 1, 1, 0.2) }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Interpolators { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            fixed4 _Color;

            Interpolators vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(vertex);
                output.uv = uv;
                return output;
            }

            fixed4 frag(Interpolators input) : SV_Target
            {
                float radius = length(input.uv * 2.0 - 1.0);
                float falloff = 1.0 - smoothstep(0.05, 1.0, radius);
                return fixed4(_Color.rgb, _Color.a * falloff * falloff);
            }
            ENDCG
        }
    }
}
