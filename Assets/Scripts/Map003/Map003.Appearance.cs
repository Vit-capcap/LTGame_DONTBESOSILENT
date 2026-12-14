using PressurePump.Player;
using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public partial class Map003
{
    [Serializable]
    private sealed class MapPalette
    {
        public Color wallColor;
        public Color floorColor;
        public Color lowerFloorColor;
        public Color ceilingColor;
        public Color waterColor;
        public Color exitDoorColor;
        public Color railColor;
        public Color pumpColor;
        public Color keyColor;
        public Color supportColor;
        public Color signBackground;
        public Color signText;

        internal static MapPalette LightsOn() => new MapPalette
        {
            wallColor = Hex(0x424A4F),
            floorColor = Hex(0x343B40),
            lowerFloorColor = Hex(0x2A3438),
            ceilingColor = Hex(0x292F34),
            waterColor = Hex(0x24494B),
            exitDoorColor = Hex(0xAC2B2B),
            railColor = Hex(0x4B5257),
            pumpColor = Hex(0x35474A),
            keyColor = Hex(0xE8B957),
            supportColor = Hex(0x77AE9D),
            signBackground = Hex(0x20282D),
            signText = Hex(0xDAE5DF)
        };

        internal static MapPalette LightsOff() => new MapPalette
        {
            wallColor = Hex(0x14191D),
            floorColor = Hex(0x0D1114),
            lowerFloorColor = Hex(0x0B1113),
            ceilingColor = Hex(0x090C0E),
            waterColor = Hex(0x08191B),
            exitDoorColor = Hex(0x50181C),
            railColor = Hex(0x171C20),
            pumpColor = Hex(0x111A1C),
            keyColor = Hex(0xA07836),
            supportColor = Hex(0x365850),
            signBackground = Hex(0x0F1518),
            signText = Hex(0x8C9D95)
        };

        private static Color Hex(int rgb) =>
            new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255);
    }

    [Header("Màu sắc Map003")]
    [SerializeField] private MapPalette colorsWithLights = MapPalette.LightsOn();
    [SerializeField] private MapPalette colorsWithoutLights = MapPalette.LightsOff();
    [SerializeField, Tooltip("Xem bảng màu tắt đèn trong Scene. Khi chơi dùng trạng thái mạch đèn.")]
    private bool previewLightsOff;
    [SerializeField, Range(0f, 1f), Tooltip("Độ hòa màu của đồ vật trong phòng tối.")]
    private float darkRoomPropBlend = 1f;
    [SerializeField, Range(0f, 1f), Tooltip("Độ sáng của đồ vật trong phòng tối.")]
    private float darkRoomPropBrightness = .38f;
    [SerializeField, HideInInspector] private Color waterColor = new Color32(13, 68, 71, 255);

    [Serializable]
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

    [Header("Bê tông đỏ–đen Map003")]
    [SerializeField] private ConcretePalette concreteWalls =
        new ConcretePalette(new Color32(33, 13, 17, 255), new Color32(82, 37, 43, 255), new Color32(170, 103, 99, 255));
    [SerializeField] private ConcretePalette concreteFloor =
        new ConcretePalette(new Color32(11, 8, 10, 255), new Color32(33, 17, 22, 255), new Color32(99, 53, 64, 255));
    [SerializeField] private ConcretePalette concreteCeiling =
        new ConcretePalette(new Color32(15, 6, 9, 255), new Color32(45, 19, 24, 255), new Color32(116, 63, 65, 255));
    [SerializeField] private Color darkRoomBackground = new Color32(6, 6, 7, 255);

    private static Color DarkRoomColor => Map003DarkRoomVisionCharaters.Current.RoomColor;

    private ConcretePalette ConcreteFor(Renderer renderer, string materialName)
    {
        if (renderer.name.StartsWith("Trần", StringComparison.Ordinal)) return concreteCeiling;
        return materialName switch
        {
            "Wall" or "Dark" => concreteWalls,
            "Steel" or "Lower" or "DarkFloor" => concreteFloor,
            _ => null
        };
    }

    private bool PaletteLightsOn => Application.isPlaying ? circuitOn : !previewLightsOff;
    private MapPalette CurrentPalette => PaletteLightsOn
        ? (colorsWithLights ??= MapPalette.LightsOn())
        : (colorsWithoutLights ??= MapPalette.LightsOff());

    [SerializeField, HideInInspector] private int paletteVersion;

    private void UpgradePalette()
    {
        if (((Color32)darkRoomBackground).Equals(new Color32(19, 6, 10, 255)))
            darkRoomBackground = new Color32(6, 6, 7, 255);
        if (concreteFloor != null && ((Color32)concreteFloor.dark).Equals(new Color32(17, 7, 10, 255)) &&
            ((Color32)concreteFloor.baseColor).Equals(new Color32(52, 23, 28, 255)) &&
            ((Color32)concreteFloor.lit).Equals(new Color32(129, 73, 72, 255)))
        {
            concreteFloor = new ConcretePalette(new Color32(11, 8, 10, 255),
                new Color32(33, 17, 22, 255), new Color32(99, 53, 64, 255));
        }

        if (concreteWalls != null && ((Color32)concreteWalls.dark).Equals(new Color32(25, 9, 13, 255)) &&
            ((Color32)concreteWalls.baseColor).Equals(new Color32(69, 29, 35, 255)) &&
            ((Color32)concreteWalls.lit).Equals(new Color32(157, 91, 87, 255)))
        {
            concreteWalls = new ConcretePalette(new Color32(33, 13, 17, 255),
                new Color32(82, 37, 43, 255), new Color32(170, 103, 99, 255));
        }

        if (paletteVersion != 0) return;
        colorsWithLights ??= MapPalette.LightsOn();
        colorsWithoutLights ??= MapPalette.LightsOff();
        Replace(ref colorsWithLights.wallColor, 0x424A4F, 0x465259);
        Replace(ref colorsWithLights.floorColor, 0x343B40, 0x383F45);
        Replace(ref colorsWithLights.ceilingColor, 0x292F34, 0x2C343B);
        Replace(ref colorsWithoutLights.wallColor, 0x14191D, 0x212B32);
        Replace(ref colorsWithoutLights.floorColor, 0x0D1114, 0x171F25);
        if (Mathf.Approximately(darkRoomPropBrightness, .38f)) darkRoomPropBrightness = .53f;
        if (Mathf.Approximately(darkRoomPropBlend, 1f)) darkRoomPropBlend = .88f;
        paletteVersion = 1;

        static void Replace(ref Color value, int oldRgb, int newRgb)
        {
            var previous = (Color32)value;
            if (previous.r != (byte)(oldRgb >> 16) || previous.g != (byte)(oldRgb >> 8) ||
                previous.b != (byte)oldRgb) return;
            value = new Color32((byte)(newRgb >> 16), (byte)(newRgb >> 8), (byte)newRgb, previous.a);
        }
    }

    private void UpdateLegacyLightingDefaults()
    {
        if (builtMapVersion != 2) return;
        if (LightingSettings.lampEveryCells == 4) LightingSettings.lampEveryCells = 5;
        if (Mathf.Approximately(LightingSettings.corridorLampBrightness, 10f)) LightingSettings.corridorLampBrightness = 5f;
    }

    private static bool TryGetSurfaceColor(Renderer surface, string materialName, MapPalette palette, out Color color)
    {
        string objectName = surface.gameObject.name;
        if (objectName.StartsWith("Trần", StringComparison.Ordinal))
        {
            color = materialName == "Dark" ? DarkRoomColor : palette.ceilingColor;
            return true;
        }
        if (objectName == "Mặt biển" || objectName == "Mặt biển tầng")
        {
            color = palette.signBackground;
            return true;
        }

        switch (materialName)
        {
            case "Wall": color = palette.wallColor; return true;
            case "Steel": color = palette.floorColor; return true;
            case "Lower": color = palette.lowerFloorColor; return true;
            case "Dark":
            case "DarkFloor": color = DarkRoomColor; return true;
            case "Water": color = palette.waterColor; return true;
            case "Gate": color = palette.exitDoorColor; return true;
            case "Rail": color = palette.railColor; return true;
            case "Pump": color = palette.pumpColor; return true;
            case "Key": color = palette.keyColor; return true;
            case "Support": color = palette.supportColor; return true;
            default: color = default; return false;
        }
    }

    private void RefreshSignPalette()
    {
        foreach (var sign in generatedRoot.GetComponentsInChildren<TextMesh>(true))
        {
            string label = sign.gameObject.name;
            if (label.StartsWith("TẦNG ", StringComparison.Ordinal) || label.StartsWith("PHÒNG ", StringComparison.Ordinal))
                sign.color = CurrentPalette.signText;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EditorApplication.delayCall -= ApplyAppearance;
        EditorApplication.delayCall += ApplyAppearance;
    }

    public void ResetMapPalette()
    {
        Undo.RecordObject(this, "Áp bảng màu đen than Map003");
        colorsWithLights = MapPalette.LightsOn();
        colorsWithoutLights = MapPalette.LightsOff();
        paletteVersion = 0;
        ApplyAppearance();
        EditorUtility.SetDirty(this);
    }
#endif

    [ContextMenu("Apply Map003 Colors")]
    public void ApplyAppearance()
    {
        if (this != null && generatedRoot != null && gameObject.scene.IsValid())
        {
            if (LightingSettings == null || WaterSettings == null) return;
            UpgradePalette();
            ApplyLampSettings();
            SetCircuitFixtures(PaletteLightsOn);
            RefreshPaletteSurfaces();
            nextBeamRefresh = 0f;
            UpdateLampBeams(Application.isPlaying ? MapView : null);
        }
    }

    private void RefreshPaletteSurfaces()
    {
        RefreshSceneLighting();
        ApplyWaterAppearance();
        RefreshSignPalette();
        RefreshRoomProps(force: true);
    }
}
