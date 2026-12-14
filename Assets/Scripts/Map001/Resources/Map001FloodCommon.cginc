#ifndef PRESSURE_PUMP_FLOOD_INCLUDED
#define PRESSURE_PUMP_FLOOD_INCLUDED
#include "Assets/Scripts/MapCommon/MapConcreteLighting.hlsl"
float _MapSpotCount, _MapLampMix, _MapFogDensity, _MapDarkMix;
float4 _MapSpotPosition[24], _MapSpotDirection[24], _MapFogColor;
float FloodLightCone(float3 ws, float4 origin, float4 direction)
{
    return MapConcreteLampWeight(ws, origin, direction);
}
float FloodLight(float3 ws)
{
    float value = 0;
    [loop] for(int i=0; i<(int)_MapSpotCount; i++)
        value=max(value,FloodLightCone(ws,_MapSpotPosition[i],_MapSpotDirection[i]));
    return saturate(value*_MapLampMix);
}
float FloodFog(float3 ws)
{
    return 0.0;
}
#endif
