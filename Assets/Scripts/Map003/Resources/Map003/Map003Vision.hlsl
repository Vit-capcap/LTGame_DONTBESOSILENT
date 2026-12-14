#ifndef MAP003_VISION_INCLUDED
#define MAP003_VISION_INCLUDED

#include "Map003Torch.hlsl"
#include "Assets/Scripts/MapCommon/PlayerSceneFade.hlsl"

float _M3ScreenVision;

half Map003VisionFade(float3 worldPosition)
{
    return PlayerSceneFade(worldPosition);
}

half3 Map003ApplyVision(float3 worldPosition, half3 color)
{
    return PlayerSceneTint(worldPosition, color);
}

#endif
