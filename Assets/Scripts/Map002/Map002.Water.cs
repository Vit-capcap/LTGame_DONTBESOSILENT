using UnityEngine;

public partial class Map002
{
    [Header("Chi tiết mặt nước Map002")]
    [SerializeField] private bool detailedWater = true;
    [SerializeField, Range(32,256)] private int waterSubdivisions = 224;
    [SerializeField, Range(.005f,.28f)] private float roundWaveHeight = .082f;
    [SerializeField, Range(.04f,.65f)] private float roundWaveScale = .19f;
    [SerializeField, Range(.1f,3f)] private float roundWaveSpeed = .86f;
    [SerializeField, Range(0,1)] private float fineRipples = .34f;
    [SerializeField, Range(0,1)] private float waterGloss = .52f;
    [SerializeField, Range(.05f,1)] private float roundWaterOpacity = .74f;
    [SerializeField, Range(0,2)] private float roundCaustics = .42f;
    [SerializeField, Min(.1f)] private float roundRippleSpeed = 3.2f;
    [SerializeField, Min(.1f)] private float roundRippleLifetime = 3.75f;
    private Renderer waterRenderer;
    [SerializeField, HideInInspector] private GameObject waterPreview;
    private WaterController water;

    public bool IsWet(Vector3 worldPosition)
    {
        Transform root = HasBuiltLayout ? layoutRoot : transform;
        Vector3 local = root.InverseTransformPoint(worldPosition);
        float width = HasBuiltLayout ? builtWidth : MapWidth;
        float depth = HasBuiltLayout ? BuiltDepth : MapDepth;
        float builtCellSize = width / Layout[0].Length;
        int x = Mathf.FloorToInt((local.x + width * 0.5f) / builtCellSize);
        int z = Mathf.FloorToInt((depth * 0.5f - local.z) / builtCellSize);
        return z >= 0 && z < Layout.Length && x >= 0 && x < Layout[z].Length && GroundKind(x, z) == '~';
    }

    private void BuildWaterPreview()
    {
        waterPreview = GameObject.CreatePrimitive(PrimitiveType.Plane);
        waterPreview.name = "Water Preview";
        waterPreview.transform.SetParent(layoutRoot, false);
        waterPreview.transform.localPosition = Vector3.up * 0.1f;
        waterPreview.transform.localScale = new Vector3(MapWidth / 10f, 1f, MapDepth / 10f);
        waterPreview.GetComponent<Collider>().enabled = false;
        waterPreview.GetComponent<Renderer>().sharedMaterial = waterMaterial != null ? waterMaterial : Asset("WaterPreview");
    }

    private void BuildWater()
    {
        water = Marker("Flood water", Vector3.zero, layoutRoot).gameObject.AddComponent<WaterController>();
        water.createOnStart = false;
        water.waterSize = builtWidth;
        // WaterController tạo lưới vuông. Kéo trục Z theo đúng chiều sâu của map.
        water.transform.localScale = new Vector3(1f, 1f, BuiltDepth / builtWidth);
        water.waterHeight = 0.1f;
        water.meshSubdivisions = detailedWater ? waterSubdivisions : 160;
        water.waveHeight = 0.025f;
        water.waveSpeed = 0.72f;
        water.opacity = 0.7f;
        water.lightsOnColor = new Color32(16, 47, 52, 255);
        water.spotlightColor = new Color32(130, 165, 132, 255);
        water.waterMaterialTemplate = waterMaterial;
        if (waterMaterial != null && waterMaterial.shader.name == "Custom/AnimatedWaterURP")
        {
            water.lightsOffColor = waterMaterial.GetColor("_DarkColor");
            water.lightsOnColor = waterMaterial.GetColor("_BrightColor");
            water.spotlightColor = waterMaterial.GetColor("_SpotColor");
            water.waveHeight = waterMaterial.GetFloat("_WaveHeight");
            water.waveScale = waterMaterial.GetFloat("_WaveScale");
            water.waveSpeed = waterMaterial.GetFloat("_WaveSpeed");
            water.causticsStrength = waterMaterial.GetFloat("_CausticsStrength");
            water.opacity = waterMaterial.GetFloat("_Opacity");
        }

        water.spotlightColor = Color.LerpUnclamped(water.lightsOnColor, water.spotlightColor, lampBrightness / 2f);
        if(detailedWater)
        {
            water.waveHeight=roundWaveHeight;
            water.waveScale=roundWaveScale;
            water.waveSpeed=roundWaveSpeed;
            water.opacity=roundWaterOpacity;
            water.causticsStrength=roundCaustics;
        }
        water.GenerateWater();
        waterRenderer = water.GetComponentInChildren<MeshRenderer>();
        if(waterRenderer==null) return;
        var detail=Resources.Load<Shader>("Map002DetailedWater");
        if(detailedWater&&detail!=null)
        {
            var material=water.RuntimeMaterial;
            material.shader=detail;
            material.SetFloat("_FineRipples",fineRipples);
            material.SetFloat("_WaterGloss",waterGloss);
            water.SetRippleSettings(roundRippleSpeed,roundRippleLifetime);
            water.SetLightsOn(roundLightsOn);
        }
        else if(waterMaterial!=null&&waterRenderer.sharedMaterial.shader!=waterMaterial.shader)
            waterRenderer.sharedMaterial=waterMaterial;
    }
}
