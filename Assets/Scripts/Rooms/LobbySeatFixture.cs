using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Rooms
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class LobbySeatFixture : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static Material fixtureMaterial, poolMaterial, beamMaterial;
        private static Mesh beamMesh;
        private MaterialPropertyBlock properties;

        [Header("Chỉnh riêng bóng đèn này")]
        [SerializeField] private bool useManualSettings;
        [SerializeField, Min(0f)] private float manualIntensity = 5f;
        [SerializeField] private Color manualColor = new Color(1f, .83f, .64f);
        [SerializeField, Range(0f, 1f)] private float manualBeamOpacity = .22f;
        [SerializeField, Range(0f, 1f)] private float manualFloorGlow = .26f;

        [SerializeField, HideInInspector] private Light lamp;
        [SerializeField, HideInInspector] private Renderer stem, housing, lens, pool, beam;
        [SerializeField, HideInInspector] private Color lightColor;
        [SerializeField, HideInInspector] private float intensity, fillStrength, beamOpacity;
        private bool refreshRequested;

        private void OnEnable() => ApplyVisuals();

        private void OnValidate() => refreshRequested = true;

        private void Update()
        {
            if (!refreshRequested) return;
            refreshRequested = false;
            ApplyVisuals();
        }

        internal void Configure(Light light, float radius, float poolRadius, float height, Color tint, float power,
            float floorGlow, float haze, System.Action<Object> record, System.Action<Object> created)
        {
            record?.Invoke(this);
            stem = Part(stem, "Ty treo", PrimitiveType.Cylinder, created);
            housing = Part(housing, "Chụp đèn", PrimitiveType.Cylinder, created);
            lens = Part(lens, "Mặt đèn phát sáng", PrimitiveType.Sphere, created);
            pool = Part(pool, "Vùng sáng trên sàn", PrimitiveType.Quad, created);
            beam = BeamPart(created);
            Place(stem, new Vector3(0f, 0f, -.245f), new Vector3(.05f, .17f, .05f), Quaternion.Euler(90f, 0f, 0f));
            Place(housing, new Vector3(0f, 0f, -.105f), new Vector3(.36f, .075f, .36f), Quaternion.Euler(90f, 0f, 0f));
            Place(lens, new Vector3(0f, 0f, -.027f), new Vector3(.29f, .29f, .075f), Quaternion.identity);
            Place(pool, new Vector3(0f, 0f, height - .012f),
                new Vector3(poolRadius * 2f, poolRadius * 2f, 1f), Quaternion.identity);
            Place(beam, Vector3.zero, new Vector3(radius, radius, height), Quaternion.identity);
            lamp = light;
            lightColor = tint;
            intensity = power;
            fillStrength = floorGlow;
            beamOpacity = haze;
            ApplyVisuals();

            void Place(Renderer renderer, Vector3 position, Vector3 scale, Quaternion rotation)
            {
                var part = renderer.transform;
                record?.Invoke(part);
                part.localPosition = position;
                part.localRotation = rotation;
                part.localScale = scale;
            }
        }

        private void ApplyVisuals()
        {
            if (stem == null || housing == null || lens == null || pool == null) return;
            float power = Mathf.Max(0f, useManualSettings ? manualIntensity : intensity);
            var color = useManualSettings ? manualColor : lightColor;
            if (lamp != null)
            {
                lamp.color = color;
                lamp.intensity = power;
                lamp.enabled = power > 0f;
            }

            SetAppearance(stem, GetMaterial(ref fixtureMaterial, "LobbyFixture"), new Color32(34, 39, 40, 255));
            SetAppearance(housing, fixtureMaterial, new Color32(53, 58, 59, 255));
            float brightness = power / (power + 1.25f);
            SetAppearance(lens, fixtureMaterial, Color.Lerp(new Color32(44, 47, 48, 255),
                Color.Lerp(color, Color.white, .42f), brightness));

            var poolTint = color;
            poolTint.a = Mathf.Clamp01(useManualSettings ? manualFloorGlow : fillStrength) * brightness;
            pool.enabled = poolTint.a > 0f;
            SetAppearance(pool, GetMaterial(ref poolMaterial, "LobbyPool"), poolTint);
            if (beam == null) return;
            var filter = beam.GetComponent<MeshFilter>();
            if (filter.sharedMesh == null) filter.sharedMesh = GetBeamMesh();
            var beamTint = color;
            beamTint.a = Mathf.Clamp01(useManualSettings ? manualBeamOpacity : beamOpacity) * brightness;
            beam.enabled = beamTint.a > 0f;
            SetAppearance(beam, GetMaterial(ref beamMaterial, "LobbyBeam"), beamTint);
        }

        private Renderer BeamPart(System.Action<Object> created)
        {
            if (beam != null) return beam;
            var part = new GameObject("Vệt sáng trong không khí", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            created?.Invoke(part);
            return renderer;
        }

        private static Mesh GetBeamMesh()
        {
            if (beamMesh != null) return beamMesh;
            const int sides = 32;
            var vertices = new Vector3[sides * 2];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[sides * 6];
            for (int side = 0; side < sides; side++)
            {
                float angle = side * Mathf.PI * 2f / sides;
                var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                int near = side * 2;
                int far = near + 1;
                int next = (side + 1) % sides * 2;
                vertices[near] = radial * .024f;
                vertices[far] = radial + Vector3.forward;
                normals[near] = normals[far] = (radial - Vector3.forward * .976f).normalized;
                int triangle = side * 6;
                triangles[triangle] = near;
                triangles[triangle + 1] = next;
                triangles[triangle + 2] = far;
                triangles[triangle + 3] = next;
                triangles[triangle + 4] = next + 1;
                triangles[triangle + 5] = far;
            }

            beamMesh = new Mesh
            {
                name = "Lobby tapered beam",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = vertices,
                normals = normals,
                triangles = triangles
            };
            beamMesh.RecalculateBounds();
            return beamMesh;
        }

        private Renderer Part(Renderer existing, string name, PrimitiveType shape, System.Action<Object> created)
        {
            if (existing != null) return existing;
            var piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            piece.transform.SetParent(transform, false);
            piece.GetComponent<Collider>().enabled = false;
            var renderer = piece.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            created?.Invoke(piece);
            return renderer;
        }

        private static Material GetMaterial(ref Material material, string name)
        {
            if (material != null) return material;
            var shader = Resources.Load<Shader>("LobbyLighting/" + name);
            if (shader != null) material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return material;
        }

        private void SetAppearance(Renderer renderer, Material material, Color tint)
        {
            if (material == null) return;
            if (renderer.sharedMaterial != material) renderer.sharedMaterial = material;
            properties ??= new MaterialPropertyBlock();
            properties.SetColor(ColorId, tint);
            renderer.SetPropertyBlock(properties);
        }
    }
}
