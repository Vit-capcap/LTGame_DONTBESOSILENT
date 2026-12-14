#ifndef PRESSURE_PUMP_MAP_CONCRETE_LIGHTING_INCLUDED
#define PRESSURE_PUMP_MAP_CONCRETE_LIGHTING_INCLUDED

#include "PlayerSceneFade.hlsl"

float MapConcreteLampWeight(float3 positionWS, float4 lamp, float4 direction)
{
    if (lamp.w <= .001) return 0.0;
    float3 delta = positionWS - lamp.xyz;
    float meters = length(delta);
    if (meters >= lamp.w) return 0.0;
    float cosine = meters <= .001 ? 1.0 : dot(delta / meters, direction.xyz);
    float cone = smoothstep(direction.w, min(1.0, direction.w + .18), cosine);
    return cone * (1.0 - smoothstep(.5, 1.0, meters / lamp.w));
}

float MapConcretePattern(float3 positionWS, float3 normalWS)
{
    float grain = .90 + .10 * sin(positionWS.x * 9.1 + positionWS.z * 3.4)
        * sin(positionWS.y * 8.3 + positionWS.z * 7.5);
    float facing = .76 + .24 * saturate(dot(normalize(normalWS), normalize(float3(.33, .76, .55))));
    return grain * facing;
}

half3 MapConcreteColor(float3 positionWS, float3 normalWS, half3 textureColor,
    half3 darkColor, half3 baseColor, half3 litColor, float lampWeight)
{
    half3 surface = textureColor * MapConcretePattern(positionWS, normalWS);
    half3 color = lerp(darkColor, baseColor, saturate(2.0 * lampWeight));
    color = lerp(color, litColor, saturate(2.0 * lampWeight - 1.0));
    return PlayerFlashlightTint(positionWS, color * surface, litColor * surface, 1.0);
}

#endif
