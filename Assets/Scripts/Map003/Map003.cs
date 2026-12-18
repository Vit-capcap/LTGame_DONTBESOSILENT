using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using PressurePump.Rooms;
using PressurePump.Player;

[DisallowMultipleComponent]
[RequireComponent(typeof(Map003Items))]
public partial class Map003 : MonoBehaviour
{
    [SerializeField, HideInInspector] private Transform[] scenePlayers = new Transform[4];
    [SerializeField, HideInInspector] private bool createTestPlayer = true;

    [Header("Round")]
    [SerializeField] private bool randomizeEachPlay = true;
    [SerializeField] private int seed = 3003;
    [SerializeField, Min(3.2f)] private float pickupDistance = 3.2f;
    [SerializeField, Min(0.5f)] private float consoleDistance = 2.5f;
    [SerializeField] private bool showHud = true;
    [SerializeField] private UnityEvent onEscaped = new UnityEvent();

    [Serializable]
    public class DarkRoom
    {
        public string roomName;
        public int floor;
        public BoxCollider bounds;
        public Transform keyPoint;
        public Transform monsterA;
        public Transform monsterB;
        public Transform[] rearSpawns;

        public bool Contains(Vector3 worldPosition)
        {
            if (bounds == null)
                return false;
            Vector3 p = bounds.transform.InverseTransformPoint(worldPosition) - bounds.center;
            Vector3 half = bounds.size * 0.5f;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }
    }

    public struct MonsterSpawn
    {
        public Transform point;
        public DarkRoom room;
    }

    private const int MapVersion = 10;
    [SerializeField, HideInInspector] private int builtMapVersion;
    [SerializeField, HideInInspector] private Transform generatedRoot;
    [SerializeField, HideInInspector] private DarkRoom[] rooms;
    [SerializeField, HideInInspector] private Transform[] spawnPoints;
    [SerializeField, HideInInspector] private Transform pumpConsole;
    [SerializeField, HideInInspector] private Transform gate;
    [SerializeField, HideInInspector] private BoxCollider exitZone;
    [SerializeField, HideInInspector] private Transform[] waterSurfaces;
    [SerializeField, HideInInspector] private Light[] circuitLights;
    [SerializeField, HideInInspector] private Renderer[] circuitFixtures;

    private readonly List<MonsterSpawn> monsterSpawns = new List<MonsterSpawn>(14);
    private readonly List<Transform> players = new List<Transform>(4);
    private readonly List<(Transform model, int number)> activeKeys = new List<(Transform, int)>(3);
    private readonly HashSet<Transform> exitedPlayers = new HashSet<Transform>();
    [SerializeField, HideInInspector] private TextMesh pumpStatusLabel;
    [SerializeField, HideInInspector] private Light pumpSignal;
    private bool sharedRound;
    private Camera oldCamera;
    private AudioListener oldListener;
    private bool oldListenerEnabled;
    private Transform previewPlayer;
    private float pumpElapsed;
    private bool ready;

    public bool HasBuiltMap => generatedRoot != null;

    private bool HasPlayableGeometry => HasBuiltMap && rooms != null && rooms.Length == 9 &&
        !rooms.AnyMissing() && spawnPoints != null && spawnPoints.Length == 4 &&
        Array.TrueForAll(spawnPoints, spawn => spawn != null) && pumpConsole != null &&
        gate != null && exitZone != null && waterSurfaces != null && exitPoolBarrier != null &&
        circuitLights != null && circuitFixtures != null;
    public bool Ready => ready;
    public IReadOnlyList<DarkRoom> Rooms => rooms;
    public IReadOnlyList<MonsterSpawn> MonsterSpawns => monsterSpawns;
    public IReadOnlyList<Transform> Players => players;
    public IReadOnlyList<Transform> SpawnPoints => spawnPoints;
    public int KeysCollected { get; private set; }
    public bool PumpRunning { get; private set; }
    public bool ExitOpen { get; private set; }
    public bool Escaped { get; private set; }
    public int RoundSeed { get; private set; }
    internal int PreviewSeed => seed;
    public event Action RoundReady;

    private Map003Items items;

    private const int RequiredKeys = 3;

    private void Start()
    {
        ClearScenePreview();
        ClearHudPreview();
        EnsureMapSystems();
        // A complete bake is the authored layout. Never replace it just because its version is older.
        bool hasSavedGeometry = HasPlayableGeometry;
        if (!hasSavedGeometry)
        {
            if (Mat("Steel") == null)
            {
                Debug.LogError("Map003: thiếu material trong Resources/Map003.", this);
                return;
            }
            if (generatedRoot != null)
            {
                generatedRoot.gameObject.SetActive(false);
                Destroy(generatedRoot.gameObject);
            }
            if (!BuildMap()) return;
        }
        if (!HasPlayableGeometry)
        {
            Debug.LogError("Map003: scene thiếu mốc địa hình. Mở scene và dựng lại Map003 trong Inspector.", this);
            return;
        }

        generatedRoot.gameObject.SetActive(true);
        SealRampJoints();
        PrepareExitFrame();
        circuitOn = true;
        SetWaterHeight(HighWater);
        ApplyWaterAppearance();
        items = GetComponent<Map003Items>();
        if (items == null)
            items = gameObject.AddComponent<Map003Items>();
        sharedRound = RoomFlow.IsPlaying && RoomFlow.State?.map == "Map003";
        RefreshSpawnMarkers();
        RoundSeed = sharedRound ? PressurePump.Rooms.RoomFlow.State.seed : randomizeEachPlay ? UnityEngine.Random.Range(0, int.MaxValue) : seed;
        if (!hasSavedGeometry || !items.HasPlacedDecorations)
            items.RebuildDecorations();
        SelectRoomContents(RoundSeed);
        if (!sharedRound)
            items.BeginRound(this, items.PlanItems(this, RoundSeed));
        ready = true;
        if (sharedRound && !Array.Exists(FindObjectsByType<RoundWorld>(FindObjectsInactive.Exclude),
            world => world.isActiveAndEnabled && world.gameObject.scene == gameObject.scene))
            gameObject.AddComponent<RoundWorld>();
        if (!sharedRound)
            foreach (Transform player in PlayerSettings.scenePlayers ?? Array.Empty<Transform>())
                TryPlacePlayer(player);
        if (!sharedRound && players.Count == 0 && PlayerSettings.createTestPlayer)
            CreatePreviewPlayer();
        Physics.SyncTransforms();
        SetMapVision();
        localRoundStarted=Time.time;
        ApplyAppearance();
        RoundReady?.Invoke();
    }

    internal void AddSoloKey(Transform key, int number) => activeKeys.Add((key, number));

    internal DarkRoom[] PickMonsterRooms(int seed)
    {
        var available = Array.FindAll(rooms ?? Array.Empty<DarkRoom>(), room => room?.bounds != null);
        Shuffle(available, new System.Random(seed));
        if (available.Length > Map003Monster.OccupiedRoomCount)
            Array.Resize(ref available, Map003Monster.OccupiedRoomCount);
        return available;
    }

    private void SelectRoomContents(int seed)
    {
        monsterSpawns.Clear();
        foreach (var room in PickMonsterRooms(seed))
            for (int slot = 0; slot < Map003Monster.MonstersInOccupiedRoom; slot++)
            {
                var markers = room.rearSpawns;
                var point = markers != null && slot < markers.Length ? markers[slot] :
                    slot == 0 ? room.monsterA : slot == 1 ? room.monsterB : null;
                monsterSpawns.Add(new MonsterSpawn { point = point, room = room });
            }
    }

    public bool TryPlacePlayer(Transform player)
    {
        if (!ready || player == null)
            return false;
        if (players.Contains(player))
            return true;
        if (PumpRunning || players.Count >= spawnPoints.Length)
            return false;

        Transform spawn = spawnPoints[players.Count];
        if (spawn == null)
            return false;
        bool hasController = player.TryGetComponent(out CharacterController controller) && controller.enabled;
        if (hasController)
            controller.enabled = false;

        player.SetPositionAndRotation(spawn.position, spawn.rotation);
        if (player.TryGetComponent(out Rigidbody body))
        {
            body.position = spawn.position;
            body.rotation = spawn.rotation;
        }
        if (hasController)
            controller.enabled = true;

        if (!player.TryGetComponent<Map003PlayerCondition>(out _))
            player.gameObject.AddComponent<Map003PlayerCondition>();
        Map003RoomPropLighting.Attach(player, this, false, false, Color.white);
        players.Add(player);
        if (!sharedRound)
        {
            var view = player.TryGetComponent<WorkerMotor>(out var motor) && motor.View != null
                ? motor.View : player.GetComponentInChildren<Camera>(true);
            if (view != null)
            {
                ConfigurePlayerVision(view);
                if (players.Count == 1) SetMapCamera(view);
            }
        }
        items?.AssignSoloMission(player);
        return true;
    }

    private void Update()
    {
        if (!ready || sharedRound) return;
        if (SoloRoundEnded)
        {
            GameAudioRuntime.ShowSoloResult(Escaped);
            items.FinalizeSoloMissions();
            UpdateSoloHud();
            return;
        }
        UpdateSoloHud();
        items.TickSoloLoot();

        foreach (Transform player in players)
        {
            if (!CanAct(player) || !player.gameObject.activeInHierarchy || exitedPlayers.Contains(player))
                continue;
            if (player != previewPlayer)
                CollectNearby(player);
            if (ExitOpen && IsInExit(player.position))
                exitedPlayers.Add(player);
        }

        ApplyRoundLighting(Time.time-localRoundStarted);
        if (PumpRunning)
            TickPump();

        if (exitedPlayers.Count > 0 && !players.Exists(player => CanAct(player) && !exitedPlayers.Contains(player)))
        {
            Escaped = true;
            items.FinalizeSoloMissions();
            onEscaped.Invoke();
        }
    }

    private static bool CanAct(Transform player) => player != null &&
        (!player.TryGetComponent(out Map003PlayerCondition condition) || !condition.IsDead);

    internal bool SoloRoundEnded => Escaped || SoloTimeExpired || SoloDefeated;

    private bool SoloDefeated => players.Count > 0 && exitedPlayers.Count == 0 && !players.Exists(CanAct);

    internal void ApplySoloMonsterHit(Transform player)
    {
        if (!CanAct(player) || exitedPlayers.Contains(player) || Escaped || SoloTimeExpired) return;
        if (player.TryGetComponent(out Map003PlayerCondition condition) && condition.ApplyHit() && condition.IsDead)
        {
            if (!sharedRound) GameAudioRuntime.PlayAction("death", player.position, 1f, player.GetEntityId().GetHashCode());
            items.DropSoloInventory(player);
        }
    }

    internal void CollectNearby(Transform player)
    {
        if (!ready || sharedRound || Escaped || SoloTimeExpired || !CanAct(player) || exitedPlayers.Contains(player)) return;
        CollectKeys(player);
        items.CollectSupport(player,Mathf.Max(pickupDistance,3.2f));
    }

    private void CollectKeys(Transform player)
    {
        float reach = Mathf.Max(pickupDistance,3.2f);
        float radius = reach * reach;
        // Gốc của controller thường ở chân nhân vật.
        Vector3 point = player.position + Vector3.up * 0.65f;
        foreach (var (item, _) in activeKeys)
        {
            if (item.gameObject.activeSelf && (item.position - point).sqrMagnitude <= radius)
            {
                item.gameObject.SetActive(false);
                KeysCollected++;
                GameAudioRuntime.PlayAction("pick_up", item.position, player.GetEntityId().GetHashCode());
                UpdateKeySockets();
            }
        }
    }

    internal Transform FindNearestObjective(Vector3 position)
    {
        if (ExitOpen)
            return exitZone.transform;
        if (KeysCollected >= RequiredKeys)
            return pumpConsole;

        Transform nearest = null;
        float best = float.PositiveInfinity;
        foreach (var (key, _) in activeKeys)
        {
            if (key == null || !key.gameObject.activeInHierarchy)
                continue;
            float distance = (key.position - position).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                nearest = key;
            }
        }
        return nearest;
    }

    internal Transform BuiltGeometry => generatedRoot;

    internal bool IsReservedItemPosition(Vector3 world)
    {
        Vector3 local = generatedRoot.InverseTransformPoint(world);
        if (IsExitApproach(local))
            return true;

        if (pumpConsole != null && (pumpConsole.position - world).sqrMagnitude < 36f)
            return true;
        foreach (Transform spawn in spawnPoints)
            if ((spawn.position - world).sqrMagnitude < 36f)
                return true;
        foreach (DarkRoom room in rooms)
        {
            if ((room.keyPoint.position - world).sqrMagnitude < 20.25f ||
                (room.monsterA.position - world).sqrMagnitude < 12.25f ||
                (room.monsterB.position - world).sqrMagnitude < 12.25f)
                return true;
            if (room.rearSpawns != null)
                foreach (Transform marker in room.rearSpawns)
                    if (marker != null && (marker.position - world).sqrMagnitude < 6.25f) return true;
        }
        return false;
    }

    private void CreatePreviewPlayer()
    {
        var player = new GameObject("Map003 Test Player");
        player.transform.SetParent(generatedRoot, false);
        var controller = player.AddComponent<CharacterController>();
        controller.height = PlayerMovementCharaters.Current.standHeight;
        controller.radius = 0.33f;
        controller.center = Vector3.up * (controller.height*.5f);
        controller.stepOffset = 0.35f;
        TryPlacePlayer(player.transform);
        previewPlayer = player.transform;
        oldCamera = Camera.main;
        if (oldCamera != null)
        {
            oldCamera.enabled = false;
            if (oldCamera.TryGetComponent(out oldListener))
            {
                oldListenerEnabled = oldListener.enabled;
                oldListener.enabled = false;
            }
        }
        var condition = player.GetComponent<Map003PlayerCondition>();
        player.AddComponent<Map003TestPlayer>().Initialize(this, controller, condition);
    }

    private void OnDestroy()
    {
        RestoreMapVision();
        ReleaseLampBeams();
        if (oldCamera != null)
            oldCamera.enabled = true;
        if (oldListener != null)
            oldListener.enabled = oldListenerEnabled;
        if (previewPlayer != null)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private static void Shuffle<T>(T[] values, System.Random random)
    {
        for (int i = values.Length - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (values[i], values[other]) = (values[other], values[i]);
        }
    }
}

internal static class Map003RoomValidation
{
    public static bool AnyMissing(this Map003.DarkRoom[] rooms)
    {
        foreach (Map003.DarkRoom room in rooms)
            if (room == null || room.bounds == null || room.keyPoint == null || room.monsterA == null || room.monsterB == null)
                return true;
        return false;
    }
}
