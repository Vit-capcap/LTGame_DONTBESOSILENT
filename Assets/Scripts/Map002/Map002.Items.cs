using System.Collections.Generic;
using UnityEngine;

public partial class Map002
{
    private const int RequiredItems = 5;
    private static readonly string[] CompassLabels = { "Bắc", "Đông Bắc", "Đông", "Đông Nam",
        "Nam", "Tây Nam", "Tây", "Tây Bắc" };
    private static readonly Color MissionMarkerColor = new Color32(246, 172, 88, 255);
    private static readonly Color SupportMarkerColor = new Color32(105, 222, 196, 255);
    [SerializeField, HideInInspector] private List<Transform> missionItems = new List<Transform>();
    [SerializeField, HideInInspector] private List<Transform> supportItems = new List<Transform>();
    private readonly Dictionary<Transform, float> guidanceUntil = new Dictionary<Transform, float>();
    private Transform exitPlayer;
    public int CollectedMissionItems { get; private set; }
    public bool AllMissionItemsCollected => CollectedMissionItems >= RequiredItems;

    public bool TryUseStation(Transform player)
    {
        if (!AllMissionItemsCollected || escape.ExitOpen || player == null || !placedPlayers.ContainsKey(player))
            return false;
        escape.AssignPlayer(player);
        return escape.TryUseStation();
    }

    private void CreateItemVisuals(List<Transform> points, GameObject prefab, string fallbackMaterial)
    {
        foreach (Transform point in points)
        {
            if (prefab != null)
            {
                GameObject item = Instantiate(prefab, point, false);
                item.transform.localPosition = Vector3.up * 0.65f;
            }
            else
                Box("Pickup", Vector3.up * 0.65f, new Vector3(0.55f, 0.55f, 0.55f),
                    Asset(fallbackMaterial), hasCollider: false, parent: point);
        }
    }

    private void Update()
    {
        if (PressurePump.Rooms.RoomFlow.IsPlaying) return;
        if (!roundReady || escape.Escaped)
            return;

        foreach (Transform player in placedPlayers.Keys)
        {
            if (player == null || !player.gameObject.activeInHierarchy)
                continue;

            if (CollectNearby(player, missionItems))
            {
                CollectedMissionItems++;
                if (AllMissionItemsCollected)
                {
                    escape.Bind(this, stationA, stationB, goal, null);
                    escape.AssignPlayer(player);
                }
            }
            if (CollectNearby(player, supportItems))
                guidanceUntil[player] = Time.time + guidanceSeconds;

            if (escape.ExitOpen && exitPlayer != player && (player.position - goal.position).sqrMagnitude <= 1f)
            {
                exitPlayer = player;
                escape.AssignPlayer(player);
            }
        }
    }

    private bool CollectNearby(Transform player, List<Transform> items)
    {
        float radiusSquared = pickupRadius * pickupRadius;
        foreach (Transform point in items)
        {
            if (point != null && point.gameObject.activeInHierarchy &&
                (player.position - point.position).sqrMagnitude <= radiusSquared)
            {
                point.gameObject.SetActive(false);
                return true;
            }
        }
        return false;
    }

    public bool TryGetSupportTarget(Transform player, out Vector3 target)
    {
        target = default;
        if (player == null || !guidanceUntil.TryGetValue(player, out float endTime) || endTime <= Time.time)
            return false;

        float shortest = float.PositiveInfinity;
        foreach (Transform point in missionItems)
        {
            if (point == null || !point.gameObject.activeInHierarchy)
                continue;
            float distance = (player.position - point.position).sqrMagnitude;
            if (distance < shortest)
            {
                shortest = distance;
                target = point.position;
            }
        }
        if (!float.IsPositiveInfinity(shortest))
            return true;

        if (!stationAActive && !stationBActive)
        {
            float distanceA = (player.position - stationA.position).sqrMagnitude;
            float distanceB = (player.position - stationB.position).sqrMagnitude;
            target = distanceA <= distanceB ? stationA.position : stationB.position;
        }
        else
            target = !stationAActive ? stationA.position : !stationBActive ? stationB.position : goal.position;
        return true;
    }

    private void OnGUI()
    {
        if (PressurePump.Rooms.RoomFlow.IsPlaying) return;
        if (!showMissionHud || !roundReady || primaryPlayer == null || Screen.width < 64)
            return;
        string status = escape.ExitOpen ? "Đã đủ 5/5 vật phẩm. Cửa Bắc đã mở." :
            AllMissionItemsCollected ? "Đã đủ 5/5 vật phẩm. Dùng trạm A và B để mở cửa Bắc." :
            $"Vật phẩm nhiệm vụ {CollectedMissionItems}/{RequiredItems} · Thu đủ để dùng trạm A và B.";
        if (TryGetSupportTarget(primaryPlayer, out Vector3 target))
        {
            Vector3 delta = target - primaryPlayer.position;
            Vector3 direction = transform.InverseTransformDirection(delta);
            float bearing = Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 360f);
            int sector = Mathf.RoundToInt(bearing / 45f) % CompassLabels.Length;
            status += $"   Hỗ trợ: {CompassLabels[sector]} · {delta.magnitude:0} m";
        }
        GUI.Box(new Rect(16, 56, Mathf.Min(Screen.width - 32, 770), 32), status);
    }
}
