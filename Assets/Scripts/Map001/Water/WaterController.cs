using UnityEngine;

[DisallowMultipleComponent]
public class WaterController : MonoBehaviour
{
    [Header("WATER SURFACE")]
    [Min(1f)] public float waterSize = 500f;
    public float waterHeight = 0.7f;
    [Range(16, 256)] public int meshSubdivisions = 128;
    public bool createOnStart = true;

    [Header("WATER COLORS")]
    public Color lightsOffColor =
        new Color(0.015f, 0.055f, 0.12f, 1f);

    public Color lightsOnColor =
        new Color(0.06f, 0.28f, 0.42f, 1f);

    public Color spotlightColor =
        new Color(0.22f, 0.68f, 0.82f, 1f);

    [Header("WAVE SETTINGS")]
    [Range(0f, 0.5f)] public float waveHeight = 0.12f;
    [Range(0.01f, 1f)] public float waveScale = 0.12f;
    [Range(0f, 5f)] public float waveSpeed = 0.8f;
    [Range(0f, 2f)] public float causticsStrength = 0.35f;
    [Range(0.05f, 1f)] public float opacity = 0.92f;

    [Header("OPTIONAL")]
    public Material waterMaterialTemplate;
    public bool addTriggerCollider = true;

    private const string SurfaceName = "Water Surface 500x500";
    private const int MaxRipples = 16;

    private readonly Vector4[] rippleData = new Vector4[MaxRipples];
    private readonly MapSpotlights manualLights = new MapSpotlights();
    private MapSpotlights lightField;
    private GameObject surface;
    private Mesh waterMesh;
    private Material runtimeMaterial;
    private bool bright = true;
    private bool visible = true;
    private float rippleSpeed = 4f;
    private float rippleLifetime = 3f;

    public Material RuntimeMaterial => runtimeMaterial;

    private void Start()
    {
        if (createOnStart && surface == null)
            GenerateWater();
    }

    private void Update()
    {
        if (runtimeMaterial == null)
            return;
        runtimeMaterial.SetFloat("_MapWaterTime", Time.time);
        runtimeMaterial.SetFloat("_WaveHeight", waveHeight);
        runtimeMaterial.SetFloat("_WaveScale", waveScale);
        runtimeMaterial.SetFloat("_WaveSpeed", waveSpeed);
        runtimeMaterial.SetFloat("_CausticsStrength", causticsStrength);
        runtimeMaterial.SetFloat("_Opacity", opacity);
    }

    [ContextMenu("GENERATE WATER")]
    public void GenerateWater()
    {
        var defaultMaterial = Resources.Load<Material>("Map001Water");
        var shader = defaultMaterial != null ? defaultMaterial.shader : Shader.Find("Custom/AnimatedWaterURP");
        if (shader == null)
        {
            Debug.LogError("WaterController: thiếu AnimatedWater.shader.", this);
            return;
        }

        ClearWater();
        surface = new GameObject(SurfaceName);
        surface.transform.SetParent(transform, false);
        surface.transform.localPosition = new Vector3(0f, waterHeight, 0f);

        waterMesh = CreateWaterMesh(Mathf.Max(1f, waterSize), Mathf.Clamp(meshSubdivisions, 16, 256));
        surface.AddComponent<MeshFilter>().sharedMesh = waterMesh;

        var template = waterMaterialTemplate != null && waterMaterialTemplate.shader == shader
            ? waterMaterialTemplate : defaultMaterial;
        runtimeMaterial = template != null ? new Material(template) : new Material(shader);
        runtimeMaterial.name = "Map001 Water (Runtime)";
        surface.AddComponent<MeshRenderer>().sharedMaterial = runtimeMaterial;
        surface.SetActive(visible);

        ApplyMapLighting(bright, lightField);
        SetRippleSettings(rippleSpeed, rippleLifetime);
        Update();

        if (!addTriggerCollider)
            return;

        var trigger = surface.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(waterSize, 0.4f, waterSize);

        if (!Application.isPlaying)
            return;

        var manager = GetComponent<WaterRippleManager>();
        if (manager == null)
            manager = GetComponentInChildren<WaterRippleManager>();
        if (manager == null)
            manager = gameObject.AddComponent<WaterRippleManager>();

        var body = surface.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var interaction = surface.AddComponent<WaterInteraction>();
        interaction.waterController = this;
        interaction.rippleManager = manager;
        interaction.ForwardTo(GetComponent<WaterInteraction>());
    }

    private Mesh CreateWaterMesh(
        float size,
        int subdivisions)
    {
        int side = subdivisions + 1;

        Vector3[] vertices =
            new Vector3[side * side];

        Vector2[] uv =
            new Vector2[vertices.Length];

        int[] triangles =
            new int[subdivisions * subdivisions * 6];

        float half = size * 0.5f;

        int v = 0;

        for (int z = 0; z <= subdivisions; z++)
        {
            for (int x = 0; x <= subdivisions; x++)
            {
                float u = (float)x / subdivisions;
                float t = (float)z / subdivisions;

                vertices[v] = new Vector3(
                    Mathf.Lerp(-half, half, u),
                    0f,
                    Mathf.Lerp(-half, half, t)
                );

                uv[v] = new Vector2(u, t);

                v++;
            }
        }

        int tri = 0;

        for (int z = 0; z < subdivisions; z++)
        {
            for (int x = 0; x < subdivisions; x++)
            {
                int a = z * side + x;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;

                triangles[tri++] = a;
                triangles[tri++] = c;
                triangles[tri++] = b;

                triangles[tri++] = b;
                triangles[tri++] = c;
                triangles[tri++] = d;
            }
        }

        Mesh mesh = new Mesh();

        mesh.name = "Generated Water Mesh";

        if (vertices.Length > 65535)
        {
            mesh.indexFormat =
                UnityEngine.Rendering.IndexFormat.UInt32;
        }

        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;

        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 2f, size));

        return mesh;
    }

    internal void SetVisible(bool value)
    {
        visible = value;
        if (surface != null)
            surface.SetActive(value);
    }

    public void SetLightsOn(bool isOn)
    {
        if (!isOn)
            manualLights.Update(null);
        ApplyMapLighting(isOn, isOn ? lightField : manualLights);
    }

    public void SetSpotLights(Light[] lights)
    {
        manualLights.Update(lights);
        ApplyMapLighting(bright, manualLights);
    }

    internal void ApplyMapLighting(bool brightMode, MapSpotlights lights)
    {
        bright = brightMode;
        lightField = lights;
        if (runtimeMaterial == null)
            return;

        runtimeMaterial.SetColor("_DarkColor", lightsOffColor);
        runtimeMaterial.SetColor("_BrightColor", lightsOnColor);
        runtimeMaterial.SetColor("_SpotColor", spotlightColor);
        runtimeMaterial.SetFloat("_LightsOn", bright ? 1f : 0f);
        runtimeMaterial.SetFloat("_MapSpotCount", 0f);
        lights?.WriteTo(runtimeMaterial);
    }

    internal void SetRippleSettings(float speed, float lifetime)
    {
        rippleSpeed = Mathf.Max(0.1f, speed);
        rippleLifetime = Mathf.Max(0.1f, lifetime);
        if (runtimeMaterial == null)
            return;
        runtimeMaterial.SetFloat("_RippleSpeed", rippleSpeed);
        runtimeMaterial.SetFloat("_RippleLifetime", rippleLifetime);
    }

    public void SetRippleData(Vector4[] data, int count)
    {
        if (runtimeMaterial == null)
            return;

        int length = data == null ? 0 : Mathf.Clamp(count, 0, Mathf.Min(MaxRipples, data.Length));
        for (int i = 0; i < length; i++)
            rippleData[i] = data[i];

        runtimeMaterial.SetVectorArray("_RippleData", rippleData);
        runtimeMaterial.SetFloat("_RippleCount", length);
    }

    public void EmitRipple(Vector3 worldPosition, float strength = 1f)
    {
        var manager = GetComponent<WaterRippleManager>();
        if (manager == null)
            manager = GetComponentInChildren<WaterRippleManager>();
        if (manager != null)
            manager.EmitRipple(worldPosition, strength);
    }

    [ContextMenu("CLEAR WATER")]
    public void ClearWater()
    {
        var oldSurface = surface != null ? surface.transform : transform.Find(SurfaceName);
        if (oldSurface != null)
        {
            oldSurface.gameObject.SetActive(false);
            oldSurface.SetParent(null, true);
            Release(oldSurface.gameObject);
        }
        surface = null;
        Release(runtimeMaterial);
        Release(waterMesh);
        runtimeMaterial = null;
        waterMesh = null;
    }

    private void OnDestroy()
    {
        Release(surface);
        Release(runtimeMaterial);
        Release(waterMesh);
    }

    private static void Release(Object asset)
    {
        if (asset == null)
            return;
        if (Application.isPlaying)
            Destroy(asset);
        else
            DestroyImmediate(asset);
    }
}
