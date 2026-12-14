Shader "PressurePump/Map001SpotBeam"
{
    Properties { _BeamColor("Màu và độ đậm",Color)=(.65,1,.92,.15) }
    SubShader
    {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float4 _BeamColor;
            struct V { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float along:TEXCOORD2; };
            F Vert(V v)
            {
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.along=v.uv.y;
                return o;
            }
            fixed4 Frag(F i):SV_Target
            {
                float facing=abs(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.world)));
                float fade=smoothstep(0,.12,i.along)*(1-smoothstep(.48,1,i.along));
                return fixed4(_BeamColor.rgb,_BeamColor.a*fade*smoothstep(.04,.65,facing));
            }
            ENDCG
        }
    }
}
