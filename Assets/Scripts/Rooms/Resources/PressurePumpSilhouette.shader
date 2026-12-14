Shader "PressurePump/Map Silhouette"
{
    Properties { _Color ("Silhouette", Color) = (1,1,1,0.76) }
    SubShader
    {
        Tags { "Queue"="Transparent+150" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Vertex { float4 position : POSITION; };
            struct Raster { float4 position : SV_POSITION; };
            Raster vert(Vertex input)
            {
                Raster output;
                output.position = UnityObjectToClipPos(input.position);
                return output;
            }
            fixed4 frag(Raster input) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
