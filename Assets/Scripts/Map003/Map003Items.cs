using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using PressurePump.Items;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
[DisallowMultipleComponent]
public partial class Map003Items : MonoBehaviour
{
    [SerializeField, HideInInspector] private GameObject keyPrefab;
    [SerializeField, HideInInspector] private Sprite keyIcon;
    internal Sprite KeyIcon => KeyIconFor(1);

    internal Sprite KeyIconFor(int number) => Find("key", number)?.icon;

    internal string KeyNameFor(int number)
    {
        var entry = Find("key", number);
        return SharedMapItems.KeyName(number, entry?.label ?? "Chìa khóa", Definition("key", number));
    }
    internal string ItemName(string id, int keyIndex = 0) =>
        SharedMapItems.Same(id, "key") ? KeyNameFor(keyIndex) :
        SharedMapItems.PickupName(id, Find(id)?.label ?? id);

    [Header("Danh mục Characters")]
    [SerializeField] private ItemKeyCharaters keyCatalog;
    [SerializeField] private ItemTaskCharaters taskCatalog;
    [SerializeField] private ItemSupportCharaters supportCatalog;
    [SerializeField, Tooltip("Ưu tiên mốc đặt tay của item hỗ trợ. Mặc định rải ngẫu nhiên.")]
    private bool useManualSupportMarkers;
    private ItemKeyCharaters runtimeKeys;
    private ItemTaskCharaters runtimeTasks;
    private ItemSupportCharaters runtimeSupport;
    private bool catalogsLoaded;
    private readonly Dictionary<string, RoundContent.Item> sharedEntries = new Dictionary<string, RoundContent.Item>(StringComparer.OrdinalIgnoreCase);
    private readonly RoundContent.Item legacyKey = new RoundContent.Item("key", "Chìa bơm", new Color(1f, .77f, .34f));

    [SerializeField, HideInInspector] private RoundContent.Item[] missionItems =
    {
        Entry("mission1","Cầu chì máy bơm"), Entry("mission2","Van áp lực"),
        Entry("mission3","Đồng hồ áp suất"), Entry("mission4","Lõi lọc"),
        Entry("mission5","Bộ điều khiển")
    };

    [SerializeField, HideInInspector] private RoundContent.Item[] equipment = CreateSupportDefaults();
    private static readonly RoundContent.Item[] DefaultSupportItems = CreateSupportDefaults();

    private static RoundContent.Item[] CreateSupportDefaults() => new[]
    {
        new RoundContent.Item("flashlight","Đèn pin",new Color(.48f,.78f,.74f)) {count=2},
        Entry("phone","Điện thoại"),
        Entry("slippers","Dép"), Entry("map","Bản đồ"), Entry("stick","Gậy"),
        new RoundContent.Item("stone","Đá ném",new Color(.48f,.54f,.57f)) {count=3},
        new RoundContent.Item("coin","Vàng",new Color(1f,.76f,.31f)) {count=6,value=1}
    };

    private const string DarkFloor = "Sàn phòng tối";
    private const string CorridorFloor = "Sàn hành lang";
    [Serializable]
    public sealed class PickupMarker
    {
        public string id;
        public Transform point;
    }

    [SerializeField, HideInInspector] private PickupMarker[] pickupMarkers=Array.Empty<PickupMarker>();
    private const string ItemRootName = "Generated Item";
    private const string DecorationsGroup = "Generated Item Decorations";
    private const string RoomDecorationGroup = "Generated Item Decorations Room";
    private const string LobbyDecorationGroup = "Generated Item Decorations Loddy";
    private const string SupportGroup = "Generated Item Supports";
    private const string KeyGroup = "Generated Item Keys";
    private const string TaskGroup = "Generated Item Tasks";
    private const HideFlags PreviewFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor;

    internal Transform ItemHierarchy => decorationRoot != null && decorationRoot.name == ItemRootName
        ? decorationRoot : null;

    private Transform EnsureItemGroup(string name, bool recordUndo = false)
    {
        bool decoration = name == RoomDecorationGroup || name == LobbyDecorationGroup;
        var parent = decoration ? EnsureItemGroup(DecorationsGroup, recordUndo) : decorationRoot;
        var existing = parent.Find(name);
        if (existing != null) return existing;
        if (decoration && decorationRoot.Find(name) is Transform oldGroup)
        {
#if UNITY_EDITOR
            if (recordUndo && !Application.isPlaying)
                Undo.SetTransformParent(oldGroup, parent, "Chuyển nhóm trang trí Map003");
            else
#endif
                oldGroup.SetParent(parent, true);
            return oldGroup;
        }
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
#if UNITY_EDITOR
        if (recordUndo && !Application.isPlaying)
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Tạo nhóm vật phẩm Map003");
#endif
        return group;
    }
    private Transform runtimePickupRoot;

    internal Transform RuntimeGroup(string itemKind)
    {
        if (Application.isPlaying)
        {
            if (runtimePickupRoot == null)
            {
                runtimePickupRoot = new GameObject("Vật phẩm trong trận").transform;
                runtimePickupRoot.SetParent(transform, false);
            }
            string groupName = itemKind == "key" ? KeyGroup : IsMission(itemKind) ? TaskGroup : SupportGroup;
            var group = runtimePickupRoot.Find(groupName);
            if (group != null) return group;
            group = new GameObject(groupName).transform;
            group.SetParent(runtimePickupRoot, false);
            return group;
        }

        if (decorationRoot == null)
            decorationRoot = transform.Find(ItemRootName);
        if (decorationRoot == null)
        {
            decorationRoot = new GameObject(ItemRootName).transform;
            decorationRoot.SetParent(transform, false);
        }
        UpgradeItemHierarchy();
        return EnsureItemGroup(itemKind == "key" ? KeyGroup : IsMission(itemKind) ? TaskGroup : SupportGroup);
    }

    internal bool HasPlacedDecorations => decorationRoot != null && decorationCleanupVersion>=1 && decorationCollisionVersion>=2;

    [SerializeField, HideInInspector] private int equipmentSchema;
    internal void UpgradeEquipment()
    {
        if(equipmentSchema>=1) return;
        var list=(equipment??Array.Empty<RoundContent.Item>()).ToList();
        if(!list.Any(entry=>entry?.id=="stick")) list.Add(Entry("stick","Gậy"));
        if(!list.Any(entry=>entry?.id=="stone")) list.Add(new RoundContent.Item("stone","Đá ném",Color.gray){count=3});
        if(!list.Any(entry=>entry?.id=="coin")) list.Add(new RoundContent.Item("coin","Vàng",new Color(1,.76f,.31f)){count=6,value=1});
        equipment=list.ToArray();
        equipmentSchema=1;
    }

    internal void EnsureItemSystems(Map003 owner)
    {
        var oldMarkers = pickupMarkers ?? Array.Empty<PickupMarker>();
        owner.EnsureSystem<Map003ItemTask>(system =>
        {
            system.items = missionItems;
            system.markers = oldMarkers.Where(marker => marker != null && IsMission(marker.id)).ToArray();
        });
        owner.EnsureSystem<Map003ItemSupport>(system =>
        {
            system.items = equipment;
            system.markers = oldMarkers.Where(marker => marker != null && !IsMission(marker.id)).ToArray();
        });
        owner.EnsureSystem<Map003ItemKey>(system =>
        {
            system.prefab = keyPrefab;
            system.icon = keyIcon;
        });
        EnsureDecorationSystems(owner);
    }

    private static RoundContent.Item Entry(string id,string label) =>
        new RoundContent.Item(id,label,new Color(.48f,.78f,.74f));

    private static string ItemId(RoundContent.Item entry) => entry?.id?.Trim().ToLowerInvariant();

    internal static bool IsSupport(string id) =>
        id is "flashlight" or "phone" or "stick" or "slippers" or "map" or "coin" or "stone";

    private RoundContent.Item[] SupportEntries(Map003ItemSupport settings)
    {
        if (settings?.items?.Any(entry => IsSupport(ItemId(entry))) == true) return settings.items;
        return equipment?.Any(entry => IsSupport(ItemId(entry))) == true ? equipment : DefaultSupportItems;
    }

    private void OnValidate() => catalogsLoaded = false;

    private void ResolveCatalogs()
    {
        if (Application.isPlaying && catalogsLoaded) return;
        SharedItemCatalogLink.Resolve(out runtimeTasks, out runtimeSupport, out runtimeKeys);
        if (runtimeTasks == null) runtimeTasks = taskCatalog;
        if (runtimeSupport == null) runtimeSupport = supportCatalog;
        if (runtimeKeys == null) runtimeKeys = keyCatalog;
        catalogsLoaded = true;
    }

    private SharedItemDefinition Definition(string id, int keyIndex = 0)
    {
        ResolveCatalogs();
        if (id == "key") return runtimeKeys != null ? runtimeKeys.DefinitionFor(keyIndex) : null;
        var entries = IsMission(id) ? runtimeTasks?.items : runtimeSupport?.items;
        return Array.Find(entries ?? Array.Empty<SharedItemDefinition>(), item => item != null && SharedMapItems.Same(item.id, id));
    }

    internal RoundContent.Item Find(string id) => Find(id, 0);

    internal RoundContent.Item Find(string id, int keyIndex)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        id = id.Trim().ToLowerInvariant();
        var shared = Definition(id, keyIndex);
        var localKey = GetComponent<Map003ItemKey>();
        if (id == "key")
        {
            legacyKey.prefab = localKey != null && localKey.prefab != null ? localKey.prefab : keyPrefab;
            legacyKey.icon = localKey != null && localKey.icon != null ? localKey.icon : keyIcon;
        }
        var entries = IsMission(id) ? GetComponent<Map003ItemTask>()?.items ?? missionItems :
            IsSupport(id) ? SupportEntries(GetComponent<Map003ItemSupport>()) : null;
        var defaults = id == "key" ? legacyKey :
            Array.Find(entries ?? Array.Empty<RoundContent.Item>(), item => ItemId(item) == id);
        if (shared == null) return defaults;

        bool indexed = id == "key" && keyIndex >= 1 && keyIndex <= 3;
        string cacheKey = indexed ? $"{id}:{keyIndex}" : id;
        if (!sharedEntries.TryGetValue(cacheKey, out var result))
            sharedEntries[cacheKey] = result = new RoundContent.Item(id, id, shared.color);
        result.label = string.IsNullOrWhiteSpace(shared.label) ? defaults?.label ?? id : shared.label;
        result.prefab = shared.prefab != null ? shared.prefab : defaults?.prefab;
        result.icon = shared.icon != null ? shared.icon : defaults?.icon;
        result.materialOverride = shared.materialOverride != null ? shared.materialOverride : defaults?.materialOverride;
        result.size = shared.size > 0f ? shared.size : defaults?.size ?? .45f;
        result.color = shared.color;
        result.tintPrefab = shared.tintPrefab;
        result.count = shared.count >= 0 ? shared.count : defaults?.count ?? 1;
        result.value = id == "coin" ? 1 : defaults?.value ?? 1;
        if (indexed)
        {
            if (shared.prefab == null) result.prefab = SharedMapItems.BuiltInKeyPrefab(keyIndex) ?? result.prefab;
            result.icon = SharedMapItems.KeyIcon(keyIndex, result.icon, shared);
        }
        return result;
    }

    private RoundContent.Item[] PlanEntries(RoundContent.Item[] local, SharedItemDefinition[] shared)
    {
        var configured = (shared ?? Array.Empty<SharedItemDefinition>())
            .Select(entry => entry?.id?.Trim().ToLowerInvariant());
        var defaults = (local ?? Array.Empty<RoundContent.Item>()).Select(ItemId);
        return configured.Concat(defaults).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal)
            .Select(id => Find(id)).Where(entry => entry != null).ToArray();
    }

    private struct Spot
    {
        public Vector3 position;
        public Map003.DarkRoom room;
        public bool dark => room != null;
    }

    private List<Spot> FindSpots(Map003 owner, bool dense = false)
    {
        var spots = new List<Spot>();
        var obstacles = new List<Bounds>();
        BoxCollider[] colliders = owner.BuiltGeometry.GetComponentsInChildren<BoxCollider>();
        foreach (BoxCollider collider in colliders)
        {
            if (collider.enabled && !collider.isTrigger && collider.name != DarkFloor && collider.name != CorridorFloor &&
                collider.GetComponent<Map003DroppedItemCollision>() == null)
                obstacles.Add(collider.bounds);
        }

        var decorations = ItemHierarchy;
        if (decorations != null)
            foreach (var obstacle in decorations.GetComponentsInChildren<Collider>())
                if (obstacle.enabled && !obstacle.isTrigger &&
                    obstacle.GetComponent<Map003DroppedItemCollision>() == null)
                    obstacles.Add(obstacle.bounds);

        Vector2[] candidates = dense
            ? new[]
            {
                new Vector2(-.28f, -.28f), new Vector2(0f, -.28f), new Vector2(.28f, -.28f),
                new Vector2(-.28f, 0f),    Vector2.zero,           new Vector2(.28f, 0f),
                new Vector2(-.28f, .28f),  new Vector2(0f, .28f),  new Vector2(.28f, .28f)
            }
            : new[] { new Vector2(-.18f, .12f), new Vector2(.17f, -.13f) };
        foreach (BoxCollider floor in colliders)
        {
            bool dark = floor.name == DarkFloor;
            if (!dark && floor.name != CorridorFloor)
                continue;

            foreach (Vector2 offset in candidates)
            {
                Vector3 point = floor.transform.TransformPoint(floor.center +
                    new Vector3(floor.size.x * offset.x, floor.size.y * 0.5f, floor.size.z * offset.y));
                if (owner.IsReservedItemPosition(point))
                    continue;
                var clearance = new Bounds(point + Vector3.up * 0.65f, new Vector3(1.5f, 1.2f, 1.5f));
                if (obstacles.Exists(bounds => bounds.Intersects(clearance)))
                    continue;
                var room = dark ? owner.Rooms.FirstOrDefault(candidate => candidate != null && candidate.Contains(point + Vector3.up * .1f)) : null;
                if (dark && room == null) continue;
                spots.Add(new Spot { position = point, room = room });
            }
        }
        return spots;
    }

    internal static bool IsMission(string id) => id is
        "mission1" or "mission2" or "mission3" or "mission4" or "mission5" or "mission6";

    internal List<RoomItem> PlanItems(Map003 owner,int seed)
    {
        Physics.SyncTransforms();
        const int maxPlanItems = 160;
        var plan = new List<RoomItem>();
        var chosen = new List<Vector3>();
        var rng = new System.Random(seed ^ 9227);
        var spots = FindSpots(owner);
        Shuffle(spots, rng);
        List<Spot> denseSpots = null;
        var roomLoads = new Dictionary<Map003.DarkRoom, int>();
        var keyRooms = new HashSet<Map003.DarkRoom>();
        for (int index = 1; index <= 3; index++)
        {
            if (!ChooseDark(out var key, true) && !ChooseKeyMarker(out key))
                throw new InvalidOperationException("Map003 cần ba phòng tối khác nhau có vị trí trống cho chìa khóa.");
            keyRooms.Add(key.room);
            Reserve(key);
            plan.Add(new RoomItem { kind = "key", keyIndex = index, amount = 1, p = RoomFlow.Vec(key.position) });
        }

        ResolveCatalogs();
        var support = GetComponent<Map003ItemSupport>();
        bool dark = support?.inDarkRooms ?? true;
        bool corridors = support?.inCorridors ?? true;
        if (runtimeTasks == null || runtimeTasks.spawnMode != ItemTaskCharaters.SpawnMode.Disabled)
            AddEntries(PlanEntries(GetComponent<Map003ItemTask>()?.items ?? missionItems, runtimeTasks?.items), missions: true);
        AddEntries(PlanEntries(SupportEntries(support), runtimeSupport?.items), missions: false);
        return plan;

        void Reserve(Spot spot)
        {
            chosen.Add(spot.position);
            if (spot.dark)
                roomLoads[spot.room] = roomLoads.TryGetValue(spot.room, out var count) ? count + 1 : 1;
        }

        bool ChooseKeyMarker(out Spot picked)
        {
            foreach (var room in owner.Rooms)
            {
                if (room?.keyPoint == null || keyRooms.Contains(room)) continue;
                Vector3 point = room.keyPoint.position;
                if (!owner.TryGetChaseGround(point, out float floor)) continue;
                point.y = floor;
                if (!room.Contains(point + Vector3.up * .1f) || !HasSpace(chosen, point, 1.35f)) continue;
                picked = new Spot { position = point, room = room };
                return true;
            }
            picked = default;
            return false;
        }

        bool ChooseDark(out Spot picked, bool key)
        {
            bool Allowed(Spot spot) => spot.dark && (!key || !keyRooms.Contains(spot.room));
            return Choose(spots, Allowed, 5f, true, out picked) ||
                Choose(DenseSpots(), Allowed, 1.35f, true, out picked);
        }

        bool Choose(List<Spot> candidates, Predicate<Spot> allowed, float spacing, bool balance, out Spot picked)
        {
            int best = -1, lowestLoad = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!allowed(candidate) || !HasSpace(chosen, candidate.position, spacing)) continue;
                int load = balance && roomLoads.TryGetValue(candidate.room, out var count) ? count : 0;
                if (load >= lowestLoad) continue;
                best = i;
                lowestLoad = load;
                if (load == 0) break;
            }
            if (best < 0) { picked = default; return false; }
            picked = candidates[best];
            candidates.RemoveAt(best);
            return true;
        }

        void AddEntries(RoundContent.Item[] list, bool missions)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in list.OrderBy(entry => ItemId(entry) == "coin"))
            {
                string id = ItemId(entry);
                if (!(missions ? IsMission(id) : IsSupport(id)) || entry.count <= 0 || !seen.Add(id)) continue;
                var manual = !missions && useManualSupportMarkers ? FindManualMarkers(support?.markers, id)
                    : Array.Empty<PickupMarker>();
                int placed = 0;
                for (; placed < entry.count && plan.Count < maxPlanItems; placed++)
                {
                    Spot spot;
                    if (placed < manual.Length && TryManualSpot(manual[placed].point.position, dark, corridors, out var pinned)
                        && HasSpace(chosen, pinned, 5f))
                        spot = new Spot { position = pinned, room = owner.Rooms.FirstOrDefault(room => room != null && room.Contains(pinned + Vector3.up * .1f)) };
                    else if (missions)
                    {
                        if (!ChooseDark(out spot, false)) break;
                    }
                    else
                    {
                        bool Allowed(Spot candidate) => candidate.dark ? dark : corridors;
                        if (!Choose(spots, Allowed, 5f, false, out spot) &&
                            !Choose(DenseSpots(), Allowed, 1.35f, false, out spot)) break;
                    }

                    Reserve(spot);
                    plan.Add(new RoomItem { kind = id, p = RoomFlow.Vec(spot.position), amount = 1 });
                }

                if (placed < entry.count)
                    Debug.LogWarning($"Map003 đặt được {placed}/{entry.count} vật phẩm {id}. Kiểm tra sàn trống hoặc giới hạn {maxPlanItems} món mỗi trận.", this);
            }
        }

        List<Spot> DenseSpots()
        {
            if (denseSpots == null)
            {
                denseSpots = FindSpots(owner, dense: true);
                Shuffle(denseSpots, rng);
            }
            return denseSpots;
        }

        PickupMarker[] FindManualMarkers(PickupMarker[] markers, string id) =>
            (markers ?? Array.Empty<PickupMarker>()).Where(marker => marker?.point != null &&
                string.Equals(marker.id?.Trim(), id, StringComparison.OrdinalIgnoreCase)).ToArray();

        bool TryManualSpot(Vector3 position,bool dark,bool corridors,out Vector3 floor)
        {
            floor=default;
            var hit = Physics.RaycastAll(position + Vector3.up * 1.2f, Vector3.down, 3.4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(candidate => candidate.collider.transform.IsChildOf(owner.BuiltGeometry) &&
                    (candidate.collider.name == DarkFloor || candidate.collider.name == CorridorFloor))
                .OrderBy(candidate => candidate.distance).FirstOrDefault();
            if (hit.collider == null) return false;
            floor = hit.point;
            if (!((dark && hit.collider.name == DarkFloor) || (corridors && hit.collider.name == CorridorFloor))
                || owner.IsReservedItemPosition(floor))
                return false;

            var decorations = ItemHierarchy;
            if (decorations == null) return true;
            foreach (var obstacle in Physics.OverlapBox(floor + Vector3.up * .65f, new Vector3(.75f, .6f, .75f),
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (obstacle.transform.IsChildOf(decorations)) return false;
            return true;
        }
    }

    internal Transform CreatePlanVisual(string id, Transform parent, Vector3 position, int keyIndex = 0)
    {
        var entry=Find(id, keyIndex);
        GameObject prefab = entry?.prefab;
        string label = ItemName(id, keyIndex);
        Transform model;
        if (prefab != null)
        {
            model=InstantiateVisual(prefab,parent).transform;
            model.gameObject.SetActive(true);
            model.name=label;
            model.localScale*=Mathf.Max(.05f,entry?.size??1f);
            if(entry?.materialOverride!=null)
                foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterial=entry.materialOverride;
            if(entry?.tintPrefab==true) SetTint(model.gameObject,entry.color);
        }
        else model = null;
        if (model == null || !HasVisiblePickupMesh(model.gameObject) ||
            !TryVisualBounds(model, out var visibleBounds) || visibleBounds.size.sqrMagnitude < .0004f)
        {
            if (model != null) RemoveUnusedDecoration(model.gameObject);
            model = CreateDefaultItem(id, label, parent, entry?.color ?? new Color(.58f,.63f,.67f), entry?.size ?? .45f);
        }
        var shared = Definition(id, keyIndex);
        float height = shared?.overrideHeight == true ? Mathf.Max(0f, .44f + shared.heightOffset) : .44f;
        foreach (var script in model.GetComponentsInChildren<Behaviour>(true)) script.enabled=false;
        foreach (var source in model.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
        DisablePhysics(model.gameObject);
        model.gameObject.SetActive(true);
        var anchor = new GameObject(label).transform;
        anchor.SetParent(parent, false);
        anchor.position = position + Vector3.up * .44f;
        model.SetParent(anchor, false);
        model.localPosition = Vector3.zero;
        if (TryVisualBounds(model, out var bounds))
            model.position += anchor.position - bounds.center + Vector3.up * (height - .44f + bounds.extents.y);
        else
            model.position = position + Vector3.up * height;
        return anchor;
    }

    private static bool TryVisualBounds(Transform model, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer.forceRenderingOff) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found;
    }

    private static bool HasVisiblePickupMesh(GameObject model)
    {
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy ||
                renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
            if (renderer is MeshRenderer &&
                (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)) continue;
            if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh == null) continue;
            return true;
        }
        return false;
    }

    internal void ClearPickupPreview()
    {
        ClearGroup(ItemHierarchy != null ? ItemHierarchy.Find(SupportGroup) : null);
        ClearGroup(ItemHierarchy != null ? ItemHierarchy.Find(KeyGroup) : null);
        ClearGroup(ItemHierarchy != null ? ItemHierarchy.Find(TaskGroup) : null);

        void ClearGroup(Transform group)
        {
            if (group == null) return;
            for (int i = group.childCount - 1; i >= 0; i--)
            {
                var child = group.GetChild(i).gameObject;
                if ((child.hideFlags & PreviewFlags) != PreviewFlags) continue;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }

    [ContextMenu("Xem trước vật phẩm Map003")]
    public void ShowPickupPreview()
    {
        var owner=GetComponent<Map003>();
        if(Application.isPlaying) return;
        if(owner?.SharedExit==null)
        {
            Debug.LogWarning("Map003: hãy dựng bản đồ trước khi xem trước vật phẩm.",this);
            return;
        }
        EnsureItemSystems(owner);
        UpgradeItemHierarchy();
        if (ItemHierarchy == null) RebuildDecorations();
        if (ItemHierarchy == null) return;
        ClearPickupPreview();
        RenderPickupPreview(owner, PlanItems(owner, owner.PreviewSeed));
    }

    private void RenderPickupPreview(Map003 owner, IEnumerable<RoomItem> plan)
    {
        var missionGroup = EnsureItemGroup(TaskGroup, recordUndo: true);
        var supportGroup = EnsureItemGroup(SupportGroup, recordUndo: true);
        var keyGroup = EnsureItemGroup(KeyGroup, recordUndo: true);
        foreach (var item in plan)
        {
            var group = item.kind == "key" ? keyGroup : IsMission(item.kind) ? missionGroup : supportGroup;
            var visual = CreateGroundPickup(item, group, RoomFlow.Vec(item.p), owner, preview: true);
            foreach (var node in visual.GetComponentsInChildren<Transform>(true))
                node.gameObject.hideFlags |= PreviewFlags;
        }
    }

    private void UpgradeItemHierarchy()
    {
        if (decorationRoot == null) return;
        if (decorationRoot.name == "Generated Map003 Decorations")
        {
            Rename(decorationRoot.Find("Trang trí trong phòng tối"), RoomDecorationGroup);
            Rename(decorationRoot.Find("Trang trí hành lang"), LobbyDecorationGroup);
            Rename(decorationRoot, ItemRootName);
        }
        RenameLegacyGroup("Generated Item Support", SupportGroup);
        RenameLegacyGroup("Generated Item Key", KeyGroup);
        RenameLegacyGroup("Generated Item Task", TaskGroup);
        EnsureItemGroup(RoomDecorationGroup, recordUndo: true);
        EnsureItemGroup(LobbyDecorationGroup, recordUndo: true);
        EnsureItemGroup(SupportGroup, recordUndo: true);
        EnsureItemGroup(KeyGroup, recordUndo: true);
        EnsureItemGroup(TaskGroup, recordUndo: true);

        void RenameLegacyGroup(string oldName, string newName)
        {
            if (decorationRoot.Find(newName) == null)
                Rename(decorationRoot.Find(oldName), newName);
        }

        void Rename(Transform node, string name)
        {
            if (node == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) Undo.RecordObject(node.gameObject, "Đổi tên nhóm vật phẩm Map003");
#endif
            node.name = name;
        }
    }

    private static bool HasSpace(List<Vector3> occupied, Vector3 point, float spacing)
    {
        foreach (Vector3 used in occupied)
            if ((used - point).sqrMagnitude < spacing * spacing)
                return false;
        return true;
    }

    private static GameObject InstantiateVisual(GameObject prefab, Transform parent)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabAsset(prefab))
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
#endif
        return Instantiate(prefab, parent);
    }

    private static GameObject Primitive(PrimitiveType type, Transform parent, string label, string material)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = label;
        item.transform.SetParent(parent, false);
        item.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Map003/" + material);
        return item;
    }

    private static void DisablePhysics(GameObject item)
    {
        foreach (Collider collider in item.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Rigidbody body in item.GetComponentsInChildren<Rigidbody>(true))
        {
            body.useGravity = false;
            body.isKinematic = true;
        }
    }

    private static void Shuffle(List<Spot> spots, System.Random random)
    {
        for (int i = spots.Count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (spots[i], spots[other]) = (spots[other], spots[i]);
        }
    }
}
