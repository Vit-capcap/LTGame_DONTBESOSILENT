using UnityEngine;

public partial class Map003
{
    private const int SurfaceLightLimit = 8;
    private Light playerLamp;
    internal void SetPlayerLamp(Light lamp) => playerLamp=lamp;

    private Camera beamCamera;
    internal Camera MapView => beamCamera != null && beamCamera.isActiveAndEnabled ? beamCamera : Camera.main;
    internal void SetMapCamera(Camera camera) => beamCamera=camera;

    private void LateUpdate()
    {
        UpdateVisionCameras();
        if (LightingSettings == null) return;
        UpdateLampBeams(MapView);
        RefreshRoomProps();
    }

    private void RefreshSceneLighting()
    {
        Physics.SyncTransforms();
        Light[] lights = generatedRoot.GetComponentsInChildren<Light>(true);
        var positions = new Vector4[SurfaceLightLimit];
        var directions = new Vector4[SurfaceLightLimit];
        var colors = new Vector4[SurfaceLightLimit];
        var distances = new float[SurfaceLightLimit];
        var block = new MaterialPropertyBlock();

        foreach (Renderer surface in generatedRoot.GetComponentsInChildren<Renderer>(true))
        {
            Material material = surface.sharedMaterial;
            if (material == null)
                continue;

            surface.GetPropertyBlock(block);
            string materialName = material.name;
            bool darkRoom = materialName == "Dark" || materialName == "DarkFloor";
            var concrete = material.HasProperty("_M3ConcreteDark") ? ConcreteFor(surface, materialName) : null;
            if (material.HasProperty("_M3ConcreteDark"))
            {
                var dark = concrete != null ? concrete.dark : Color.clear;
                if (concrete != null)
                {
                    // Dark rooms keep their own near-black tint and have no installed lamp contribution.
                    Color baseColor = concrete.baseColor;
                    Color litColor = concrete.lit;
                    if (darkRoom)
                    {
                        dark = darkRoomBackground;
                        float gray = concrete.lit.grayscale;
                        baseColor = Color.LerpUnclamped(dark, Color.white, gray * .25f);
                        litColor = Color.LerpUnclamped(dark, Color.white, gray * .75f);
                    }
                    dark.a = 1f;
                    block.SetColor("_M3ConcreteBase", baseColor);
                    block.SetColor("_M3LitColor", litColor);
                }
                block.SetColor("_M3ConcreteDark", dark);
            }
            if (concrete == null && material.HasProperty("_BaseColor") &&
                TryGetSurfaceColor(surface, materialName, CurrentPalette, out Color color))
            {
                block.SetColor("_BaseColor", color);
                if (TryGetSurfaceColor(surface, material.name, colorsWithLights ??= MapPalette.LightsOn(), out Color lit))
                    block.SetColor("_M3LitColor", lit);
            }

            if (material.HasProperty("_M3VisibilityFloor"))
            {
                bool litCorridor = !darkRoom && PaletteLightsOn;
                float strength = litCorridor ? LightingSettings.litCorridorVisibility : LightingSettings.nearbyDarkVisibility;
                block.SetVector("_M3VisibilityFloor", new Vector4(strength, litCorridor ? 24f : 5f, litCorridor ? 42f : 13f, 0f));
            }
            if (material.HasProperty("_Ambient"))
            {
                float fill = PaletteLightsOn ? LightingSettings.poweredCorridorFill : 0f;
                block.SetFloat("_Ambient", darkRoom ? LightingSettings.darkRoomAmbient :
                    Mathf.Clamp01(LightingSettings.corridorAmbient + fill));
            }

            if (!material.HasProperty("_M3LampCount"))
            {
                surface.SetPropertyBlock(block);
                continue;
            }

            int count = 0;
            Bounds bounds = surface.bounds;
            foreach (Light light in lights)
            {
                if (darkRoom || light == null || !light.isActiveAndEnabled || light.intensity <= 0f ||
                    light.type != LightType.Spot)
                    continue;
                Vector3 p = light.transform.position;
                float distance = bounds.SqrDistance(p);
                if (distance > light.range * light.range ||
                    (count == SurfaceLightLimit && distance >= distances[SurfaceLightLimit - 1]))
                    continue;

                // Lấy mẫu ngay trước mặt bề mặt để collider của chính bề mặt không chặn đèn.
                Vector3 sample = bounds.ClosestPoint(p);
                Vector3 toLight = p - sample;
                if (toLight.sqrMagnitude > .0025f &&
                    Physics.Linecast(p, sample + toLight.normalized * .05f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                int index = Mathf.Min(count, SurfaceLightLimit - 1);
                while (index > 0 && distance < distances[index - 1])
                {
                    distances[index] = distances[index - 1];
                    positions[index] = positions[index - 1];
                    directions[index] = directions[index - 1];
                    colors[index] = colors[index - 1];
                    index--;
                }

                Vector3 facing = light.transform.forward;
                float outer = Mathf.Cos(light.spotAngle * Mathf.Deg2Rad * 0.5f);
                distances[index] = distance;
                positions[index] = new Vector4(p.x, p.y, p.z, light.range);
                directions[index] = new Vector4(facing.x, facing.y, facing.z, outer);
                colors[index] = light.color * Mathf.Clamp01(light.intensity / 10f);
                count = Mathf.Min(count + 1, SurfaceLightLimit);
            }

            block.SetFloat("_M3LampCount", count);
            block.SetVectorArray("_M3LampPositions", positions);
            block.SetVectorArray("_M3LampDirections", directions);
            block.SetVectorArray("_M3LampColors", colors);
            surface.SetPropertyBlock(block);
        }
    }
}
