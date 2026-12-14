#ifndef MAP002_SPOTLIGHT_FALLOFF
#define MAP002_SPOTLIGHT_FALLOFF

#define MAP002_MAX_SPOTLIGHTS 16

float _MapSpotCount;
float4 _MapSpotPosition[MAP002_MAX_SPOTLIGHTS];
float4 _MapSpotDirection[MAP002_MAX_SPOTLIGHTS];

float MapSpotlightInfluence(float3 positionWS)
{
    float strongest = 0.0;
    [loop]
    for (int i = 0; i < min((int)_MapSpotCount, MAP002_MAX_SPOTLIGHTS); ++i)
    {
        float4 lamp = _MapSpotPosition[i];
        float4 direction = _MapSpotDirection[i];
        float3 offset = positionWS - lamp.xyz;
        float distanceSquared = dot(offset, offset);
        if (distanceSquared >= lamp.w * lamp.w)
            continue;

        float distanceToLamp = sqrt(distanceSquared);
        float cosine = distanceToLamp < 0.0001 ? 1.0 : dot(offset, direction.xyz) / distanceToLamp;
        float cone = smoothstep(direction.w, min(direction.w + 0.22, 1.0), cosine);
        float radial = 1.0 - smoothstep(0.55, 1.0, distanceToLamp / lamp.w);
        strongest = max(strongest, cone * radial);
    }
    return strongest;
}

#endif
