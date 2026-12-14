Shader "PressurePump/Map001Mist"
{
    Properties
    {
        _MapColor("Màu sương trong tối", Color)=(.53,.65,.69,1)
        _CloudLitColor("Màu sương dưới đèn", Color)=(.91,.99,1,1)
        [HideInInspector] _MapSpotCount("Lamps", Float)=0
        [HideInInspector] _MapLampMix("Lamp", Float)=1
        [HideInInspector] _Preview("Preview", Float)=0
        [HideInInspector] _CloudRange("Fade band", Vector)=(0,20,55,78)
        [HideInInspector] _CloudShape("Opacity, softness, type, speed", Vector)=(.38,.68,1,.6)
        [HideInInspector] _CloudSeed("Variation", Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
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
            float4 _MapColor,_CloudLitColor,_CloudRange,_CloudShape;
            float _Preview,_CloudSeed;
            struct V { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 scene:TEXCOORD1; };

            F Vert(V v)
            {
                F o;
                float3 center=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
                float3 right=UNITY_MATRIX_V[0].xyz;
                float3 up=UNITY_MATRIX_V[1].xyz;
                float sx=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                float sy=length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
                float3 world=center+right*v.vertex.x*sx+up*v.vertex.y*sy;
                o.pos=UnityWorldToClipPos(world);
                o.uv=v.uv;
                o.scene=float2(length(_WorldSpaceCameraPos-world),FloodLight(world));
                return o;
            }

            float Hash(float2 p)
            {
                p=frac(p*float2(.1031,.11369));
                p+=dot(p,p.yx+19.19);
                return frac((p.x+p.y)*p.x);
            }
            float Noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                    lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            fixed4 Frag(F i):SV_Target
            {
                float2 p=i.uv*2-1;
                float t=_Time.y*_CloudShape.w*.10;
                float2 q=i.uv*float2(5,3)*lerp(1.15,.76,saturate((_CloudShape.z-1)*.5))
                    +float2(_CloudSeed,.57*_CloudSeed);
                float broad=Noise(q+float2(t,-.31*t));
                float fine=Noise(2.3*q+float2(-.72*t,.39*t));
                float veil=.72*broad+.28*fine;
                float shape=saturate(1-dot(p,p)+(.5-broad)*.38);
                float edge=pow(shape,lerp(1.3,3.4,_CloudShape.y))*smoothstep(0,.24,1-max(abs(p.x),abs(p.y)));
                float distanceFade=smoothstep(_CloudRange.x,_CloudRange.y,i.scene.x)*
                    (1-smoothstep(_CloudRange.z,_CloudRange.w,i.scene.x));
                float visible=lerp(distanceFade,.91,_Preview);
                float light=saturate(i.scene.y+_Preview*.13);
                float4 tint=lerp(_MapColor,_CloudLitColor,light);
                float wisps=smoothstep(.13,.81,veil)*lerp(.89,1,.5+.5*sin(5.3*p.y+t+6*broad));
                return fixed4(tint.rgb,tint.a*_CloudShape.x*edge*wisps*visible);
            }
            ENDCG
        }
    }
}
