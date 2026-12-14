#ifndef PRESSURE_PUMP_PLAYER_SCENE_FADE_INCLUDED
#define PRESSURE_PUMP_PLAYER_SCENE_FADE_INCLUDED

float4 _PlayerSceneFadeRange;
float4 _PlayerTorchFadeRange;
float4 _PlayerVisionOrigin;
float4 _PlayerVisionForward;
float4 _PlayerTorchPosition;
float4 _PlayerTorchDirection;
float4 _PlayerTorchColor;
half4 _PlayerVisionEndColor;
float _PlayerRoomOpacityByMeter[26];

float PlayerSceneDepth(float3 worldPosition)
{
    return max(0.0,dot(worldPosition - _PlayerVisionOrigin.xyz,_PlayerVisionForward.xyz));
}

float PlayerVisionFadeAt(float meters,float4 range)
{
    if (range.z < .5 || range.y <= 0.0) return 0.0;
    return range.w > 0.0 ? step(range.y, meters) : saturate(meters / range.y);
}

float PlayerSceneFade(float3 worldPosition)
{
    return PlayerVisionFadeAt(PlayerSceneDepth(worldPosition),_PlayerSceneFadeRange);
}

float PlayerTorchMask(float3 worldPosition)
{
    if(_PlayerTorchFadeRange.z < .5) return 0.0;
    float3 delta=worldPosition-_PlayerTorchPosition.xyz;
    float distanceToLamp=length(delta);
    if(distanceToLamp <= .001 || distanceToLamp >= _PlayerTorchFadeRange.y) return 0.0;
    float cosine=dot(delta/distanceToLamp,_PlayerTorchDirection.xyz);
    return smoothstep(_PlayerTorchDirection.w, min(1.0, _PlayerTorchDirection.w + .016), cosine);
}

// Map001's cone and distance falloff, used by the three maps' custom surfaces.
half3 PlayerFlashlightTint(float3 worldPosition, half3 unlit, half3 lit, float visibility)
{
    if (_PlayerTorchFadeRange.z < .5 || _PlayerTorchFadeRange.y <= 0.0 || visibility <= 0.0) return unlit;
    float3 delta = worldPosition - _PlayerTorchPosition.xyz;
    float meters = length(delta);
    if (meters <= .001 || meters >= _PlayerTorchFadeRange.y) return unlit;
    float cosine = dot(delta / meters, _PlayerTorchDirection.xyz);
    float cone = smoothstep(_PlayerTorchDirection.w, min(1.0, _PlayerTorchDirection.w + .18), cosine);
    float falloff = 1.0 - smoothstep(.5, 1.0, meters / _PlayerTorchFadeRange.y);
    float strength = saturate(cone * falloff * visibility);
    return lerp(unlit, max(unlit, lit * _PlayerTorchColor.rgb * _PlayerTorchColor.a), strength);
}

half3 PlayerSceneTintWithOcclusion(float3 worldPosition, half3 source, float torchVisibility)
{
    if (_PlayerSceneFadeRange.z < .5 || _PlayerSceneFadeRange.y <= 0.0) return source;

    float meters = PlayerSceneDepth(worldPosition);
    float range = _PlayerSceneFadeRange.y;
    float bandMeters = _PlayerSceneFadeRange.w;
    float opacity = saturate(meters / range);
    if (bandMeters > 0.0)
    {
        int meter = (int)clamp(floor(meters / bandMeters), 0.0, 25.0);
        opacity = meters >= range ? 1.0 : _PlayerRoomOpacityByMeter[meter];
    }
    float torchWeight = PlayerTorchMask(worldPosition) * saturate(torchVisibility);
    if (torchWeight > 0.0)
    {
        float torchMeters = max(meters, distance(worldPosition, _PlayerTorchPosition.xyz));
        float torchOpacity = saturate(torchMeters / _PlayerTorchFadeRange.y);
        opacity = lerp(opacity, min(opacity, torchOpacity), torchWeight);
    }

    return lerp(source, _PlayerVisionEndColor.rgb, opacity);
}

half3 PlayerSceneTint(float3 worldPosition,half3 source)
{
    return PlayerSceneTintWithOcclusion(worldPosition,source,1.0);
}

#endif
