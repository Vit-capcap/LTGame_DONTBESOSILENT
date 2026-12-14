using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003Water : MonoBehaviour
{
    [HideInInspector] public float waterDepth = .9f;
    [Range(0f, 1f)] public float waterOpacity = .72f;
    [Min(0f)] public float waveSpeed = 1f;
    [Range(0f, .5f)] public float waveStrength = .19f;
    [Range(.1f, 1f)] public float wadingSpeed = .76f;
    [HideInInspector] public Color waterColor = new Color32(13, 68, 71, 255);
}

public partial class Map003
{
    internal Map003Water WaterSettings => GetComponent<Map003Water>();

    private void EnsureWater()
    {
        EnsureSystem<Map003Water>(settings =>
        {
            settings.waterDepth = waterDepth;
            settings.waterOpacity = waterOpacity;
            settings.waveSpeed = waveSpeed;
            settings.waveStrength = waveStrength;
            settings.wadingSpeed = wadingSpeed;
            settings.waterColor = waterColor;
        });
    }
}
