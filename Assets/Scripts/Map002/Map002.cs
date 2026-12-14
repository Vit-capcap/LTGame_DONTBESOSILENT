using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-300)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Map002Visibility))]
public partial class Map002 : MonoBehaviour
{
    [SerializeField, Min(15f)] private float cellSize = 16f;
    [SerializeField, Min(3f)] private float ceilingHeight = 7f;
    [SerializeField, HideInInspector] private bool createTestPlayer = true;
    [SerializeField, HideInInspector] private Transform[] scenePlayers = new Transform[4];
    [SerializeField, HideInInspector] private GameObject missionItemPrefab;
    [SerializeField, HideInInspector] private GameObject supportItemPrefab;
    [SerializeField, HideInInspector, Min(0.3f)] private float pickupRadius = 1.8f;
    [SerializeField, HideInInspector, Min(3f)] private float guidanceSeconds = 45f;
    [SerializeField, HideInInspector] private bool showMissionHud = true;

    [Header("Đèn hành lang")]
    [SerializeField, Min(1)] private int lampSpacingCells = 3;
    [SerializeField] private Vector3 lampFixtureSize = new Vector3(2f, 0.15f, 0.55f);
    [SerializeField, Min(0f)] private float lampBrightness = 2f;

    [Header("Nước")]
    [SerializeField] private Material waterMaterial;
    private readonly HashSet<Collider> sightBlockers = new HashSet<Collider>();
    private bool roundReady;
    private Map002Escape escape; // Controller của chế độ chơi độc lập cũ.

    private Map002Visibility visibility;

    private void Awake()
    {
        lightProperties = new MaterialPropertyBlock();
    }

    private void Start()
    {
        usesSharedGameplay = GetComponent<Map002Gameplay>() != null;
        bool sharedRound = usesSharedGameplay || PressurePump.Rooms.RoomFlow.IsPlaying;
        var legacyEscape = GetComponent<Map002Escape>();
        if (sharedRound && legacyEscape != null) legacyEscape.enabled = false;

        if (!HasBuiltLayout && !BuildLayout())
            return;
        if (playerSpawn == null || goal == null || door == null || stationA == null || stationB == null)
        {
            Debug.LogError("Map002: thiếu điểm vào, trạm hoặc cửa. Kiểm tra phần map đã dựng.", this);
            return;
        }

        if (missionItems.Count != RequiredItems || supportItems.Count != RequiredItems ||
            spawnPoints.Count != SpawnCount || missionItems.Exists(marker => marker == null) ||
            supportItems.Exists(marker => marker == null) || spawnPoints.Exists(marker => marker == null))
        {
            Debug.LogError("Map002: hãy bấm Dựng lại Map002 để cập nhật các điểm M, H và S.", this);
            return;
        }

        visibility = GetComponent<Map002Visibility>();

        if (roof != null)
            roof.SetActive(true);
        if (waterPreview != null)
            waterPreview.SetActive(false);
        foreach (Collider collider in layoutRoot.GetComponentsInChildren<Collider>(true))
            sightBlockers.Add(collider);

        PrepareLightingMaterials();
        ReadPatrols();
        ShuffleSpawnPoints();
        if (!sharedRound)
            escape = legacyEscape != null ? legacyEscape : gameObject.AddComponent<Map002Escape>();
        roundReady = !sharedRound;
        if (!sharedRound)
            foreach (Transform player in scenePlayers)
                TryPlacePlayer(player);
        Map002TestPlayer preview = !sharedRound && placedPlayers.Count == 0 && createTestPlayer ? BuildTestPlayer() : null;
        if (!sharedRound && placedPlayers.Count == 0)
        {
            GameObject existingPlayer = GameObject.FindGameObjectWithTag("Player");
            if (existingPlayer != null)
                TryPlacePlayer(existingPlayer.transform);
        }

        lightingCamera = preview != null ? preview.View : Camera.main;
        BuildWater();
        if (!sharedRound)
        {
            CreateItemVisuals(missionItems, missionItemPrefab, "StationOff");
            CreateItemVisuals(supportItems, supportItemPrefab, "StationOn");
        }
        roundGateClosed = door.localPosition;
        if (!sharedRound)
        {
            escape.Bind(this, null, null, null, preview != null ? preview.transform : null);
            if (preview == null && primaryPlayer != null) escape.AssignPlayer(primaryPlayer);
        }
        RefreshLighting(false, false);
        Physics.SyncTransforms();
    }

    public Transform SharedExit => goal;
    public Transform SharedSwitch => stationA;
    public IReadOnlyList<Transform> SharedItems => missionItems;
    public void SetSharedDoor(bool open)
    {
        if (door != null) door.gameObject.SetActive(!open);
    }

    private void OnDestroy()
    {
        ReleaseLightBeams();
        if (previousCamera != null)
            previousCamera.enabled = true;
        if (previousListener != null)
            previousListener.enabled = previousListenerEnabled;
        foreach (Material material in runtimeMaterials.Values)
            Destroy(material);
    }
}
