Shader "PressurePump/Map001GoldPickup"
{
    Properties
    {
        _Color ("Gold", Color) = (1,.72,.19,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; };
            struct Output { float4 position:SV_POSITION; half tone:TEXCOORD0; };
            Output vert(Input input)
            {
                Output output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.tone = saturate(dot(UnityObjectToWorldNormal(input.normal), normalize(float3(.3,.8,-.5))));
                return output;
            }
            fixed4 frag(Output input):SV_Target
            {
                return fixed4(_Color.rgb * (.65 + .35 * input.tone), 1);
            }
            ENDCG
        }
    }
}
