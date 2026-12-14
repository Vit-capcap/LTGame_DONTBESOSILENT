#ifndef MAP001_SPOTLIGHT_FALLOFF
#define MAP001_SPOTLIGHT_FALLOFF

#include "Assets/Scripts/MapCommon/MapConcreteLighting.hlsl"

#define MAP001_MAX_SPOTLIGHTS 16

float _MapSpotCount;
float4 _MapSpotPosition[MAP001_MAX_SPOTLIGHTS];
float4 _MapSpotDirection[MAP001_MAX_SPOTLIGHTS];

float MapSpotlightInfluence(float3 positionWS)
{
    float strongest = 0.0;
    [loop]
    for (int i = 0; i < min((int)_MapSpotCount, MAP001_MAX_SPOTLIGHTS); ++i)
    {
        strongest = max(strongest, MapConcreteLampWeight(positionWS, _MapSpotPosition[i], _MapSpotDirection[i]));
    }
    return strongest;
}

#endif
