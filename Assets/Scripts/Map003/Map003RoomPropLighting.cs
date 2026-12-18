using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class Map003RoomPropLighting : MonoBehaviour
{
    [SerializeField, HideInInspector] private Map003 owner;
    [SerializeField, HideInInspector] private bool fixedRoom, hasTint, cloakInRoom;
    [SerializeField, HideInInspector] private Color tint = Color.white;
    [SerializeField, HideInInspector] private float maximumDarkBlend = 1f;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");
    private static readonly int MapTint = Shader.PropertyToID("_MapTint");
    private static readonly int TintColor = Shader.PropertyToID("_TintColor");
    private static readonly int FlashlightBase = Shader.PropertyToID("_M3LitColor");
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private readonly List<Surface> surfaces = new List<Surface>();
    private readonly List<Renderer> cloakRenderers = new List<Renderer>();
    private MaterialPropertyBlock block;
    private Transform roomProbe;
    private float monsterEyeHeight, monsterRadius;
    internal bool FixedRoom => fixedRoom;
    internal Vector3 RoomPosition => roomProbe != null ? roomProbe.position + Vector3.up * .15f : transform.position;

    private sealed class Surface
    {
        internal Renderer renderer;
        internal Material material;
        internal int slot, colorProperty;
        internal Color original, emission;
        internal bool hasEmission;
        internal float applied = -1f;
    }

    internal static void Attach(Transform item, Map003 map, bool alwaysInRoom, bool overrideColor, Color color, bool cloak = false, float maximumDarkBlend = 1f, Transform roomProbe = null,
        float eyeHeight = 1.15f, float radius = .3f)
    {
        if (map == null) return;
        var prop = item.GetComponent<Map003RoomPropLighting>() ?? item.gameObject.AddComponent<Map003RoomPropLighting>();
        prop.owner = map;
        prop.fixedRoom = alwaysInRoom;
        prop.hasTint = overrideColor;
        prop.tint = color;
        prop.cloakInRoom = cloak;
        prop.roomProbe = roomProbe;
        prop.monsterEyeHeight = eyeHeight;
        prop.monsterRadius = radius;
        prop.maximumDarkBlend = Mathf.Clamp01(maximumDarkBlend);
        prop.Bind();
    }

    private void OnEnable() => Bind();
    private void OnDisable()
    {
        if (owner != null) owner.UnregisterRoomProp(this);
        RestoreCloakRenderers();
    }

    private void RestoreCloakRenderers()
    {
        foreach (var renderer in cloakRenderers)
            if (renderer != null) renderer.forceRenderingOff = false;
    }

    private void Bind()
    {
        if (owner == null || !gameObject.scene.IsValid()) return;

        surfaces.Clear();
        RestoreCloakRenderers();
        cloakRenderers.Clear();
        block ??= new MaterialPropertyBlock();
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.GetComponent<TextMesh>() != null || renderer.gameObject.name is "Dấu sáng vật phẩm hỗ trợ" or "Dấu vật phẩm") continue;
            if (cloakInRoom && !renderer.forceRenderingOff) cloakRenderers.Add(renderer);
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material == null) continue;
                int property = material.HasProperty(BaseColor) ? BaseColor
                    : material.HasProperty(LegacyColor) ? LegacyColor
                    : material.HasProperty(MapTint) ? MapTint : TintColor;
                if (!material.HasProperty(property)) continue;

                Color original = material.GetColor(property);
                if (hasTint) original = new Color(tint.r, tint.g, tint.b, original.a);
                bool hasEmission = material.HasProperty(Emission);
                surfaces.Add(new Surface { renderer = renderer, material = material, slot = i, colorProperty = property,
                    original = original, hasEmission = hasEmission,
                    emission = hasEmission ? material.GetColor(Emission) : Color.black });
            }
        }
        owner.RegisterRoomProp(this);
    }

    internal void Refresh(bool inRoom, float blend, Color wall, float brightness, Light lamp, bool force)
    {
        bool useCloak = cloakInRoom && Application.isPlaying;
        bool revealed = !inRoom;
        if (useCloak && inRoom && lamp != null && roomProbe != null)
        {
            Camera camera = owner.MapView;
            if (camera != null && camera.isActiveAndEnabled && lamp.transform.IsChildOf(camera.transform))
            {
                var eyes = camera.transform;
                revealed = owner.CanObserveMonster(eyes.position, eyes.position, eyes.forward,
                    camera.fieldOfView, camera.aspect, true, roomProbe.position, monsterEyeHeight, monsterRadius);
            }
        }
        if (useCloak)
            foreach (var renderer in cloakRenderers)
                if (renderer != null) renderer.forceRenderingOff = !revealed;

        blend *= maximumDarkBlend;
        Color shadow = wall * brightness;
        Renderer last = null;
        float amount = blend;
        foreach (var surface in surfaces)
        {
            var renderer = surface.renderer;
            if (renderer == null) continue;
            if (renderer != last)
            {
                amount = useCloak ? (revealed ? 0f : blend)
                    : blend > 0f && lamp != null && IsInBeam(renderer.bounds, lamp) ? 0f : blend;
                last = renderer;
            }
            bool shaderHandlesFlashlight = surface.material.HasProperty(FlashlightBase);
            float darkAmount = shaderHandlesFlashlight && !useCloak ? blend : amount;
            if (!force && Mathf.Approximately(surface.applied, darkAmount)) continue;
            var activeMaterials = renderer.sharedMaterials;
            if (surface.slot >= activeMaterials.Length || activeMaterials[surface.slot] != surface.material) continue;

            renderer.GetPropertyBlock(block, surface.slot);
            var color = Color.Lerp(surface.original, shadow, darkAmount);
            color.a = surface.original.a;
            block.SetColor(surface.colorProperty, color);
            if (shaderHandlesFlashlight) block.SetColor(FlashlightBase, surface.original);
            if (surface.hasEmission) block.SetColor(Emission, Color.Lerp(surface.emission, Color.black, darkAmount));
            renderer.SetPropertyBlock(block, surface.slot);
            block.Clear();
            surface.applied = darkAmount;
        }
    }

    private bool IsInBeam(Bounds bounds, Light lamp)
    {
        Vector3 origin = lamp.transform.position;
        Vector3 forward = lamp.transform.forward;
        if (bounds.SqrDistance(origin) > lamp.range * lamp.range) return false;
        float cone = Mathf.Cos(lamp.spotAngle * Mathf.Deg2Rad * .5f);
        Vector3 center = bounds.center;
        float along = Mathf.Clamp(Vector3.Dot(center - origin, forward), 0f, lamp.range);
        return Lit(center) || Lit(bounds.ClosestPoint(origin + forward * along));

        bool Lit(Vector3 point)
        {
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance <= .001f || distance > lamp.range) return false;
            return Vector3.Dot(offset / distance, forward) >= cone;
        }
    }
}
