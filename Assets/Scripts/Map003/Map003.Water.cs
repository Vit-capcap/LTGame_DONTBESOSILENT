using UnityEngine;

public partial class Map003
{
    [SerializeField, HideInInspector] private float waterDepth = .9f;
    [SerializeField, HideInInspector] private float waterOpacity = .72f;
    [SerializeField, HideInInspector] private float waveSpeed = 1f;
    [SerializeField, HideInInspector] private float waveStrength = .19f;
    [SerializeField, HideInInspector] private float wadingSpeed = .76f;

    private float waterLevel;
    internal float WadingSpeed => WaterSettings.wadingSpeed;
    private const float HighWater = 6.6f;
    private const float LowWater = -.26f;

    private const float PoolBeforeGate = 6f;
    private const float PoolBeyondGate = 2f;
    private const float CorridorClearance = 6.6f;

    [SerializeField, HideInInspector] private BoxCollider exitPoolBarrier;
    [SerializeField, HideInInspector] private Transform exitWaterFace;

    private void BuildWater()
    {
        Vector3 door = gate.localPosition;
        door.y = 0f;
        float length = PoolBeforeGate + PoolBeyondGate;
        var surface = GameObject.CreatePrimitive(PrimitiveType.Plane);
        surface.name = "Nước · lối vào cửa thoát tầng 1";
        surface.transform.SetParent(generatedRoot, false);
        surface.transform.localPosition = door + Vector3.right * ((PoolBeyondGate - PoolBeforeGate) * .5f);
        surface.transform.localScale = new Vector3(length / 10f, 1f, Cell / 10f);
        surface.GetComponent<Renderer>().sharedMaterial = Mat("Water");
        surface.GetComponent<Collider>().enabled = false;
        var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
        face.name = "Mặt nước đứng · cửa thoát";
        exitWaterFace = face.transform;
        exitWaterFace.SetParent(generatedRoot, false);
        exitWaterFace.localPosition = door + Vector3.left * PoolBeforeGate;
        exitWaterFace.localRotation = Quaternion.Euler(0f, 90f, 0f);
        face.GetComponent<Renderer>().sharedMaterial = Mat("Water");
        face.GetComponent<Collider>().enabled = false;
        waterSurfaces = new[] { surface.transform, exitWaterFace };

        // Chắn toàn bộ tiết diện hành lang để người chơi không thể nhảy qua vũng nước.
        Transform barrier = Marker("Chặn lối ngập · mở sau khi bơm", generatedRoot,
            door + Vector3.left * PoolBeforeGate + Vector3.up * (CorridorClearance * .5f));
        exitPoolBarrier = barrier.gameObject.AddComponent<BoxCollider>();
        exitPoolBarrier.size = new Vector3(.3f, CorridorClearance, Cell + .3f);
        SetWaterHeight(HighWater);
        ApplyWaterAppearance();
    }

    private bool IsExitApproach(Vector3 local)
    {
        Vector3 door = gate.localPosition;
        return Mathf.Abs(local.y) < 2f && local.x >= door.x - PoolBeforeGate - 1f &&
            Mathf.Abs(local.z - door.z) <= Cell * .5f;
    }

    private void ApplyWaterAppearance()
    {
        if (waterSurfaces == null) return;
        var block = new MaterialPropertyBlock();
        foreach (var surface in waterSurfaces)
        {
            if (surface == null || !surface.TryGetComponent(out Renderer renderer)) continue;
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", CurrentPalette.waterColor);
            block.SetColor("_M3LitColor", (colorsWithLights ??= MapPalette.LightsOn()).waterColor);
            block.SetFloat("_Opacity",WaterSettings.waterOpacity);
            block.SetFloat("_WaveSpeed",WaterSettings.waveSpeed);
            block.SetFloat("_WaveStrength",WaterSettings.waveStrength);
            renderer.SetPropertyBlock(block);
        }
        if (!Application.isPlaying) SetWaterHeight(HighWater);
    }

    private void SetWaterHeight(float level)
    {
        waterLevel = level;
        if (exitPoolBarrier != null) exitPoolBarrier.enabled = !ExitOpen;
        if (waterSurfaces == null) return;
        foreach (Transform surface in waterSurfaces)
        {
            if (surface == null) continue;
            Vector3 point = surface.localPosition;
            bool vertical = surface == exitWaterFace;
            point.y = vertical ? Mathf.Max(0f, level) * .5f : level;
            surface.localPosition = point;
            if (vertical) surface.localScale = new Vector3(Cell, Mathf.Max(.001f, level), 1f);
            surface.gameObject.SetActive(level > .03f);
        }
    }

    internal float PickupLift(Vector3 world) => IsWading(world)?waterLevel+.16f:.44f;

    internal bool IsWading(Vector3 world)
    {
        if (generatedRoot == null || waterLevel <= .1f) return false;
        Vector3 p = generatedRoot.InverseTransformPoint(world);
        if (p.y < -.35f || p.y >= waterLevel) return false;
        foreach (var surface in waterSurfaces)
        {
            if (surface == null) continue;
            if (surface == exitWaterFace) continue;
            Vector3 offset = p-surface.localPosition;
            Vector3 extent = surface.localScale*5f;
            if (Mathf.Abs(offset.x)<=extent.x&&Mathf.Abs(offset.z)<=extent.z) return true;
        }
        return false;
    }
}
