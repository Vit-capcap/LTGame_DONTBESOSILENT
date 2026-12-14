Shader "PressurePump/Map001FloodSurface"
{
    Properties
    {
        _MapColor("Màu nền", Color) = (.22,.27,.30,1)
        _MapLitColor("Màu dưới đèn", Color) = (.52,.65,.62,1)
        _BaseMap("Texture", 2D) = "white" {}
        [HideInInspector] _MapSpotCount("Lamps", Float) = 0
        [HideInInspector] _MapDarkMix("Dark", Float) = 1
        [HideInInspector] _MapLampMix("Lamp", Float) = 1
        [HideInInspector] _MapFogDensity("Fog", Float) = 0
        [HideInInspector] _MapFogColor("Fog Tint", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "Map001FloodCommon.cginc"
            #include "Assets/Scripts/MapCommon/MapConcreteLighting.hlsl"
            float4 _MapColor, _MapLitColor;
            sampler2D _BaseMap;
            float4 _BaseMap_ST;
            struct V { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
            F Vert(V v)
            {
                F o; o.pos=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal); o.uv=TRANSFORM_TEX(v.uv,_BaseMap); return o;
            }
            fixed4 Frag(F i):SV_Target
            {
                float tint=FloodLight(i.world);
                float3 textureColor = tex2D(_BaseMap,i.uv).rgb;
                float3 color = MapConcreteColor(i.world, i.normal, textureColor, _MapColor.rgb * _MapDarkMix,
                    _MapColor.rgb, _MapLitColor.rgb, tint);
                return fixed4(PlayerSceneTint(i.world,lerp(color,_MapFogColor.rgb,FloodFog(i.world))),1);
            }
            ENDCG
        }
    }
}
