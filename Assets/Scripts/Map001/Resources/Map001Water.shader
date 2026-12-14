Shader "PressurePump/Map001Water"
{
    Properties
    {
        _MapColor("Nước tối", Color) = (.035,.12,.18,.70)
        _MapLitColor("Nước dưới đèn", Color) = (.19,.57,.60,.63)
        [HideInInspector] _MapSpotCount("Lamps", Float) = 0
        [HideInInspector] _MapLampMix("Lamp", Float) = 1
        [HideInInspector] _MapDarkMix("Dark", Float) = 1
        [HideInInspector] _MapFogDensity("Fog", Float) = 0
        [HideInInspector] _MapFogColor("Fog Tint", Color) = (0,0,0,1)
        [HideInInspector] _WaterMotion("Waves", Vector) = (.08,.83,.45,.38)
        [HideInInspector] _RippleMotion("Ripples", Vector) = (2.8,2.7,0,0)
        [HideInInspector] _MapFxTime("Game clock", Float) = 0
        [HideInInspector] _WaveAlive("Ripple", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "Map001FloodCommon.cginc"
            float4 _MapColor, _MapLitColor, _WaterMotion, _RippleMotion, _Ripples[16];
            float _WaveAlive, _MapFxTime;
            struct V { float4 vertex:POSITION; };
            struct F { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            float Wave(float2 p)
            {
                p *= _WaterMotion.z;
                float t=_Time.y*_WaterMotion.y;
                return sin(p.x*.47+p.y*.48+t)*cos(p.y*.81-p.x*.38+t*.71);
            }
            F Vert(V v)
            {
                F o;
                float3 ws=mul(unity_ObjectToWorld,v.vertex).xyz;
                v.vertex.y += Wave(ws.xz)*_WaterMotion.x;
                o.pos=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            fixed4 Frag(F i):SV_Target
            {
                float glow=FloodLight(i.world);
                float wave=Wave(i.world.xz*5.8);
                float rip=0;
                if(_WaveAlive>.5)
                {
                    [loop] for(int n=0;n<16;n++)
                    {
                        float4 eventData=_Ripples[n];
                        float time=_MapFxTime-eventData.w;
                        if(time<0||time>=_RippleMotion.y) continue;
                        float d=distance(i.world.xz,eventData.xy)-time*_RippleMotion.x;
                        rip+=sin(d*21)*exp2(-8*abs(d))*eventData.z*(1-time/_RippleMotion.y);
                    }
                }
                float4 tint=lerp(float4(_MapColor.rgb*_MapDarkMix,_MapColor.a),_MapLitColor,glow);
                tint.rgb *= .87+wave*.13;
                tint.rgb += (pow(saturate(wave),6)*_WaterMotion.w*.27+abs(rip)*.20)*(.3+.7*glow);
                tint.rgb = PlayerFlashlightTint(i.world, tint.rgb, _MapLitColor.rgb * (.87 + wave * .13), 1.0);
                tint.rgb = PlayerSceneTint(i.world,lerp(tint.rgb,_MapFogColor.rgb,FloodFog(i.world)));
                return tint;
            }
            ENDCG
        }
    }
}
