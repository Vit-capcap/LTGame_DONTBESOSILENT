using System.Collections.Generic;
using UnityEngine;

public partial class Map002
{
    private static readonly Color WarmLight = new Color32(228, 197, 139, 255);

    [System.Serializable]
    private sealed class ConcretePalette
    {
        public Color dark;
        public Color baseColor;
        public Color lit;

        internal ConcretePalette(Color32 dark, Color32 baseColor, Color32 lit)
        {
            this.dark = dark;
            this.baseColor = baseColor;
            this.lit = lit;
        }
    }

    [SerializeField] private ConcretePalette concreteWalls =
        new ConcretePalette(new Color32(9, 23, 15, 255), new Color32(34, 62, 44, 255), new Color32(110, 155, 103, 255));
    [SerializeField] private ConcretePalette concreteFloor =
        new ConcretePalette(new Color32(4, 10, 8, 255), new Color32(15, 37, 30, 255), new Color32(62, 110, 94, 255));
    [SerializeField] private ConcretePalette concreteCeiling =
        new ConcretePalette(new Color32(7, 15, 10, 255), new Color32(22, 41, 29, 255), new Color32(81, 118, 78, 255));

    private ConcretePalette BuiltConcretePalette(string name) => name switch
    {
        "Concrete partition" => concreteWalls,
        "Raised walkway" or "Flooded floor" => concreteFloor,
        "Ceiling" => concreteCeiling,
        _ => null
    };

    private readonly Dictionary<Material, Material> runtimeMaterials = new Dictionary<Material, Material>();
    private readonly MapSpotlights lightField = new MapSpotlights();
    private readonly MapSpotlights surfaceLights = new MapSpotlights();
    private readonly Light[] nearbyLights = new Light[LightSystem.MaxSpotlights];
    private readonly float[] nearbyDistances = new float[LightSystem.MaxSpotlights];
    private readonly List<Renderer> litSurfaces = new List<Renderer>();
    private MaterialPropertyBlock lightProperties;
    private Camera lightingCamera;
    private float nextLightUpdate;
    private Vector3 lastLightCenter;
    [SerializeField, HideInInspector] private Renderer stationAVisual;
    [SerializeField, HideInInspector] private Renderer stationBVisual;
    [SerializeField, HideInInspector] private Light[] lamps;
    [SerializeField, HideInInspector] private Renderer[] fixtures;
    private bool stationAActive;
    private bool stationBActive;
    private Material stationOff;
    private Material stationOn;
    private Material fixtureOff;
    private Material fixtureOn;

    private List<Vector2Int> GetLampCells()
    {
        var cells = new List<Vector2Int>(ObjectiveLamps);
        var placed = new HashSet<Vector2Int>(ObjectiveLamps);
        AddCorridorLamps(false, cells, placed);
        AddCorridorLamps(true, cells, placed);
        return cells;
    }

    private void AddCorridorLamps(bool vertical, List<Vector2Int> cells, HashSet<Vector2Int> placed)
    {
        int lines = vertical ? Layout[0].Length : Layout.Length;
        int length = vertical ? Layout.Length : Layout[0].Length;
        int spacing = Mathf.Max(1, lampSpacingCells);

        for (int line = 0; line < lines; line++)
        {
            int position = 0;
            while (position < length)
            {
                int first = position;
                while (position < length && (vertical ? Layout[position][line] : Layout[line][position]) != '#')
                    position++;

                int run = position - first;
                if (run >= spacing)
                {
                    for (int offset = spacing / 2; offset < run; offset += spacing)
                    {
                        Vector2Int cell = vertical ? Cell(line, first + offset) : Cell(first + offset, line);
                        if (placed.Add(cell))
                            cells.Add(cell);
                    }
                }

                position++;
            }
        }
    }

    private void PrepareLightingMaterials()
    {
        if (concreteFloor != null && ((Color32)concreteFloor.dark).Equals(new Color32(8, 17, 12, 255)) &&
            ((Color32)concreteFloor.baseColor).Equals(new Color32(26, 48, 34, 255)) &&
            ((Color32)concreteFloor.lit).Equals(new Color32(88, 129, 86, 255)))
        {
            concreteFloor = new ConcretePalette(new Color32(4, 10, 8, 255),
                new Color32(15, 37, 30, 255), new Color32(62, 110, 94, 255));
        }

        stationOff = LoadRuntimeMaterial("StationOff");
        stationOn = LoadRuntimeMaterial("StationOn");
        fixtureOff = LoadRuntimeMaterial("LampOff");
        fixtureOn = LoadRuntimeMaterial("LampOn");

        var lampFixtures = new HashSet<Renderer>(fixtures);
        var sharedSurface = Resources.Load<Shader>("Map001Surface");
        var walls = Asset("Walls");
        var floor = Asset("Floor");
        var cover = Asset("Cover");
        foreach (Renderer renderer in layoutRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || renderer.gameObject == waterPreview || lampFixtures.Contains(renderer)) continue;

            Material original = renderer.sharedMaterial;
            bool commonSurface = sharedSurface != null && original != null &&
                (BuiltConcretePalette(renderer.gameObject.name) != null ||
                    original == walls || original == floor || original == cover);
            if (commonSurface)
                renderer.sharedMaterial = SharedSurfaceMaterial(original, sharedSurface);
            else if (SupportsSurfaceLighting(original))
                renderer.sharedMaterial = RuntimeMaterial(original);
            else
                continue;

            litSurfaces.Add(renderer);
        }
    }

    private Material SharedSurfaceMaterial(Material original, Shader shader)
    {
        if (runtimeMaterials.TryGetValue(original, out var material)) return material;
        if (original.shader == shader) return RuntimeMaterial(original);

        material = new Material(shader);
        if (original.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
            material.SetTextureOffset("_BaseMap", original.GetTextureOffset("_BaseMap"));
            material.SetTextureScale("_BaseMap", original.GetTextureScale("_BaseMap"));
        }
        Color baseColor = original.HasProperty("_MapTint") ? original.GetColor("_MapTint")
            : original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : Color.gray;
        Color litColor = original.HasProperty("_MapLitColor") ? original.GetColor("_MapLitColor")
            : Color.Lerp(baseColor, Color.white, .35f);
        material.SetColor("_MapTint", baseColor);
        material.SetColor("_MapLitColor", litColor);
        runtimeMaterials.Add(original, material);
        return material;
    }

    private static bool SupportsSurfaceLighting(Material material)
    {
        var shader = material != null ? material.shader : null;
        return shader != null && shader.FindPropertyIndex("_MapSpotCount") >= 0 &&
            shader.FindPropertyIndex("_MapTint") >= 0 && shader.FindPropertyIndex("_MapLitColor") >= 0;
    }

    private Material LoadRuntimeMaterial(string name)
    {
        var original = Asset(name);
        if (original == null)
            Debug.LogWarning($"Map002: Không tìm thấy {Map002MaterialCatalog.Folder}/{name}.mat.", this);
        return RuntimeMaterial(original);
    }

    private Material RuntimeMaterial(Material original)
    {
        if (original == null) return null;
        if (!runtimeMaterials.TryGetValue(original, out var instance))
        {
            instance = new Material(original);
            runtimeMaterials.Add(original, instance);
        }
        return instance;
    }

    private void BuildLamp(int index, Vector3 center)
    {
        var size = new Vector3(Mathf.Max(0.01f, lampFixtureSize.x),
            Mathf.Max(0.01f, lampFixtureSize.y), Mathf.Max(0.01f, lampFixtureSize.z));
        float y = ceilingHeight - 0.14f - size.y * 0.5f;
        Transform lamp = Marker($"Lamp {index + 1}", center + Vector3.up * y, layoutRoot);
        var fixture = Box("Fixture", Vector3.zero,
            size, Asset(index == 0 ? "LampOff" : "LampOn"),
            hasCollider: false, parent: lamp);
        var socket = Marker("Spotlight", Vector3.down * (size.y * 0.5f + 0.04f), lamp);
        socket.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var spot = socket.gameObject.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.range = Mathf.Max(ceilingHeight + 8f, CellSize * 1.5f);
        spot.spotAngle = 112f;
        spot.intensity = Mathf.Max(0f, lampBrightness);
        spot.color = WarmLight;
        spot.enabled = index != 0;
        lamps[index] = spot;
        fixtures[index] = fixture;
    }

    internal void RefreshLighting(bool stationA, bool stationB)
    {
        stationAActive = stationA;
        stationBActive = stationB;
        // Mỗi trạm tắt đèn tại nhánh đó. Cả hai trạm bật đèn trước cửa thoát.
        for (int i = 0; i < lamps.Length; i++)
        {
            bool on = roundLightsOn && (usesSharedGameplay ? i != 0 || roundGateOpen :
                i == 0 ? stationA && stationB : i == 1 ? !stationA : i == 2 ? !stationB : true);
            if (lamps[i] != null)
                lamps[i].enabled = on;
            if (fixtures[i] != null)
            {
                var material = on ? fixtureOn : fixtureOff;
                if (material != null) fixtures[i].sharedMaterial = material;
                if (on && HasMapTint(fixtureOff) && HasMapTint(fixtureOn))
                {
                    Color glow = Color.LerpUnclamped(fixtureOff.GetColor("_MapTint"),
                        fixtureOn.GetColor("_MapTint"), lampBrightness / 2f);
                    fixtures[i].GetPropertyBlock(lightProperties);
                    lightProperties.SetColor("_MapTint", glow);
                    fixtures[i].SetPropertyBlock(lightProperties);
                }
                else
                    fixtures[i].SetPropertyBlock(null);
            }
        }

        ApplyStationMaterial(stationAVisual, stationA ? stationOn : stationOff);
        ApplyStationMaterial(stationBVisual, stationB ? stationOn : stationOff);
        if (!usesSharedGameplay) door.gameObject.SetActive(!AllMissionItemsCollected || !stationA || !stationB);

        var walls = overrideWallColors ? new HashSet<Renderer>(GetWalls()) : null;
        foreach (Renderer surface in litSurfaces)
        {
            if (surface == null)
                continue;

            var material = surface.sharedMaterial;
            if (!SupportsSurfaceLighting(material))
                continue;

            SelectNearbyLights(surface.bounds);
            surfaceLights.Update(nearbyLights);
            surface.GetPropertyBlock(lightProperties);
            bool useWallColors = walls != null && walls.Contains(surface);
            var palette = BuiltConcretePalette(surface.gameObject.name);
            Color baseColor = useWallColors ? wallBaseColor : palette?.baseColor ?? material.GetColor("_MapTint");
            Color litColor = useWallColors ? wallLitColor : palette?.lit ?? material.GetColor("_MapLitColor");
            if (useWallColors || palette != null)
                lightProperties.SetColor("_MapTint", baseColor);
            if (palette != null && material.HasProperty("_MapDarkTint"))
                lightProperties.SetColor("_MapDarkTint", palette.dark);
            lightProperties.SetColor("_MapLitColor", palette != null ? litColor :
                Color.LerpUnclamped(baseColor, litColor, lampBrightness / 2f));
            surfaceLights.WriteTo(lightProperties);
            surface.SetPropertyBlock(lightProperties);
        }

        nextBeamSelection=0;
        UpdateLightBeams();
        UpdateNearbyWaterAndVision();
        visibility.Bind(sightBlockers, lightField);
    }

    private static bool HasMapTint(Material material)
    {
        var shader = material != null ? material.shader : null;
        return shader != null && shader.FindPropertyIndex("_MapTint") >= 0;
    }

    private static void ApplyStationMaterial(Renderer renderer, Material material)
    {
        if (renderer != null && material != null)
            renderer.sharedMaterial = material;
    }

    private void LateUpdate()
    {
        UpdateLightBeams();
        if (water == null || Time.time < nextLightUpdate)
            return;
        if (roundLightViewChanged || (LightingCenter() - lastLightCenter).sqrMagnitude >= 4f)
        {
            roundLightViewChanged = false;
            UpdateNearbyWaterAndVision();
        }
    }

    private Vector3 LightingCenter()
    {
        if (lightingCamera == null)
            lightingCamera = Camera.main;
        return lightingCamera != null ? lightingCamera.transform.position : playerSpawn.position;
    }

    private void UpdateNearbyWaterAndVision()
    {
        lastLightCenter = LightingCenter();
        nextLightUpdate = Time.time + 0.15f;
        SelectNearbyLights(new Bounds(lastLightCenter, Vector3.zero), true);
        var waterMaterial = waterRenderer != null ? waterRenderer.sharedMaterial : null;
        bool usesRuntimeWater = waterMaterial != null && waterMaterial == water.RuntimeMaterial;
        bool usesSharedFlashlight = usesRuntimeWater && waterMaterial.shader.name == "PressurePump/Map002/DetailedWater";
        if (usesSharedFlashlight) water.SetSpotLights(nearbyLights);
        if (roundTorch != null && roundTorch.isActiveAndEnabled)
            nearbyLights[nearbyLights.Length - 1] = roundTorch;
        if (usesRuntimeWater && !usesSharedFlashlight) water.SetSpotLights(nearbyLights);
        lightField.Update(nearbyLights);
    }

    private void SelectNearbyLights(Bounds area, bool includeDistant = false)
    {
        System.Array.Clear(nearbyLights, 0, nearbyLights.Length);
        int count = 0;
        foreach (Light lamp in lamps)
        {
            if (lamp == null || !lamp.isActiveAndEnabled || lamp.intensity <= 0f)
                continue;

            float distance = area.SqrDistance(lamp.transform.position);
            if (!includeDistant && distance > lamp.range * lamp.range)
                continue;

            int index = Mathf.Min(count, nearbyLights.Length - 1);
            if (count == nearbyLights.Length && distance >= nearbyDistances[index])
                continue;
            while (index > 0 && distance < nearbyDistances[index - 1])
            {
                nearbyDistances[index] = nearbyDistances[index - 1];
                nearbyLights[index] = nearbyLights[index - 1];
                index--;
            }
            nearbyDistances[index] = distance;
            nearbyLights[index] = lamp;
            count = Mathf.Min(count + 1, nearbyLights.Length);
        }
    }
}

