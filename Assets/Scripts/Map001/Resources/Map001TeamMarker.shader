Shader "PressurePump/Map001TeamMarker"
{
    Properties { _Color ("Team Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+30" "RenderType"="Transparent" }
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
            half4 _Color;
            #include "UnityCG.cginc"
            float4 vert(float4 vertex:POSITION):SV_POSITION { return UnityObjectToClipPos(vertex); }
            fixed4 frag():SV_Target { return _Color; }
            ENDCG
        }
    }
}
