using System.Collections.Generic;
using UnityEngine;

// API dùng chung mà Map002 và shader nước đã tham chiếu.
public static class LightSystem
{
    public const int MaxSpotlights = 24;
}

internal sealed class MapSpotlights
{
    private static readonly int CountId = Shader.PropertyToID("_MapSpotCount");
    private static readonly int PositionsId = Shader.PropertyToID("_MapSpotPosition");
    private static readonly int DirectionsId = Shader.PropertyToID("_MapSpotDirection");
    private readonly Vector4[] positions = new Vector4[LightSystem.MaxSpotlights];
    private readonly Vector4[] directions = new Vector4[LightSystem.MaxSpotlights];
    private int count;

    public void Update(IReadOnlyList<Light> lights)
    {
        count = 0;
        if (lights == null)
            return;

        for (int i = 0; i < lights.Count && count < positions.Length; i++)
        {
            Light light = lights[i];
            if (light == null || !light.isActiveAndEnabled || light.type != LightType.Spot)
                continue;

            Vector3 p = light.transform.position;
            Vector3 dir = light.transform.forward;
            positions[count] = new Vector4(p.x, p.y, p.z, light.range);
            directions[count] = new Vector4(dir.x, dir.y, dir.z,
                Mathf.Cos(light.spotAngle * 0.5f * Mathf.Deg2Rad));
            count++;
        }
    }

    public void WriteTo(MaterialPropertyBlock block)
    {
        block.SetFloat(CountId, count);
        block.SetVectorArray(PositionsId, positions);
        block.SetVectorArray(DirectionsId, directions);
    }

    public void WriteTo(Material material)
    {
        material.SetFloat(CountId, count);
        material.SetVectorArray(PositionsId, positions);
        material.SetVectorArray(DirectionsId, directions);
    }

    // Cùng công thức với SpotlightFalloff.hlsl.
    public float Influence(Vector3 point)
    {
        float result = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector4 p = positions[i];
            Vector4 dir = directions[i];
            Vector3 offset = point - (Vector3)p;
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared >= p.w * p.w)
                continue;

            float distance = Mathf.Sqrt(distanceSquared);
            float cosine = distance < 0.0001f ? 1f : Vector3.Dot(offset, (Vector3)dir) / distance;
            float cone = Mathf.InverseLerp(dir.w, Mathf.Min(dir.w + 0.22f, 1f), cosine);
            float radial = Mathf.InverseLerp(0.55f, 1f, distance / p.w);
            result = Mathf.Max(result, Smooth(cone) * (1f - Smooth(radial)));
        }
        return result;
    }

    private static float Smooth(float value) => value * value * (3f - 2f * value);
}
