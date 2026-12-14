#ifndef MAP003_TORCH_INCLUDED
#define MAP003_TORCH_INCLUDED

#include "Assets/Scripts/MapCommon/PlayerSceneFade.hlsl"

half3 Map003RevealColor(float3 positionWS, half3 darkColor, half3 originalColor)
{
    return PlayerFlashlightTint(positionWS, darkColor, originalColor, 1.0);
}

#endif
