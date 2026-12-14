using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003Lighting : MonoBehaviour
{
    [Range(1, 8)] public int lampEveryCells = 2;
    [Min(0f)] public float corridorLampBrightness = 5f;
    [Min(1f)] public float corridorLampRange = 12f;
    [Min(0f)] public float emergencyLampBrightness = 2.4f;
    [Range(0f, .5f)] public float corridorAmbient = .10f;
    [Range(0f, .5f)] public float darkRoomAmbient = .04f;
    [Tooltip("Mức sáng tối thiểu của bề mặt gần người chơi khi hành lang đang có điện.")]
    [Range(0f, 1f)] public float litCorridorVisibility = .62f;
    [Tooltip("Mức sáng tối thiểu của bề mặt ở ngay gần người chơi khi đèn tắt hoặc trong phòng tối.")]
    [Range(0f, 1f)] public float nearbyDarkVisibility = .32f;
    [Range(2f,6.4f)] public float lampHeight = 6.18f;
    [Range(20f,150f)] public float lampAngle = 76f;
    public Color corridorLampColor = new Color(1f,.84f,.64f);
    public Color emergencyLampColor = new Color(1f,.25f,.12f);
    public bool lampsAtJunctions = true;
    public Transform[] lampMarkers;
    public bool cycleLights = true;
    [Min(1f)] public float lightOnSeconds = 300f;
    [Min(0f)] public float lightOffSeconds = 60f;
    [Header("Chùm sáng đèn tròn")]
    [HideInInspector] public bool ceilingLightShadows;
    [Range(0f,.20f)] public float poweredCorridorFill = .06f;
    [SerializeField, HideInInspector] private bool roundLampDefaultsApplied;

    internal void ApplyRoundLampDefaults()
    {
        if (roundLampDefaultsApplied) return;
        if (lampEveryCells == 5) lampEveryCells = 2;
        if (Mathf.Approximately(lampAngle, 100f)) lampAngle = 76f;
        if (Mathf.Approximately(poweredCorridorFill, .22f)) poweredCorridorFill = .06f;
        roundLampDefaultsApplied = true;
    }

    public bool showLightBeams = true;
    [Range(0f,.5f)] public float beamOpacity = .13f;
    [Min(5f)] public float beamViewDistance = 44f;
    [Range(0,24)] public int maxVisibleBeams = 9;
}

public partial class Map003
{
    internal Map003Lighting LightingSettings => GetComponent<Map003Lighting>();

    private void EnsureLighting()
    {
        EnsureSystem<Map003Lighting>(settings =>
        {
            settings.lampEveryCells = lampEveryCells;
            settings.corridorLampBrightness = corridorLampBrightness;
            settings.corridorLampRange = corridorLampRange;
            settings.emergencyLampBrightness = emergencyLampBrightness;
            settings.corridorAmbient = corridorAmbient;
            settings.darkRoomAmbient = darkRoomAmbient;
            settings.lampHeight = lampHeight;
            settings.lampAngle = lampAngle;
            settings.corridorLampColor = corridorLampColor;
            settings.emergencyLampColor = emergencyLampColor;
            settings.lampsAtJunctions = lampsAtJunctions;
            settings.lampMarkers = lampMarkers;
            settings.cycleLights = cycleLights;
            settings.lightOnSeconds = lightOnSeconds;
            settings.lightOffSeconds = lightOffSeconds;
            settings.showLightBeams = showLightBeams;
            settings.beamOpacity = beamOpacity;
            settings.beamViewDistance = beamViewDistance;
            settings.maxVisibleBeams = maxVisibleBeams;
        });
    }
}
