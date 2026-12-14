using PressurePump.MapTwo;
using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Map002))]
[DefaultExecutionOrder(100)]
public class Map002Decorations : MonoBehaviour
{
    [Serializable]
    private class DecorationType
    {
        public GameObject prefab;
        [Min(0)] public int count = 10;
        [Min(0.05f)] public float footprintRadius = 0.6f;
        public bool overrideSize;
        [Tooltip("Tỷ lệ X, Y, Z so với kích thước của prefab. 1 giữ nguyên chiều đó.")]
        public Vector3 sizeScale = Vector3.one;
        public bool overrideColor;
        public Color itemColor = Color.white;
        [Tooltip("Xoay mỗi bản sao theo một góc ngẫu nhiên quanh trục Y, tính từ hướng pháp tuyến của tường.")]
        public bool randomYaw = true;
        [Tooltip("Góc thấp nhất. Dùng số âm để xoay trái so với hướng gốc.")]
        [Range(-180f,180f)] public float minYawDegrees = -60f;
        [Tooltip("Góc cao nhất. Dùng số dương để xoay phải so với hướng gốc.")]
        [Range(-180f,180f)] public float maxYawDegrees = 60f;

        public Vector2 YawRange => randomYaw
            ? new Vector2(Mathf.Clamp(Mathf.Min(minYawDegrees,maxYawDegrees),-180f,180f),
                Mathf.Clamp(Mathf.Max(minYawDegrees,maxYawDegrees),-180f,180f))
            : Vector2.zero;

        public Vector3 SizeMultiplier => overrideSize
            ? new Vector3(PositiveOrOne(sizeScale.x), PositiveOrOne(sizeScale.y), PositiveOrOne(sizeScale.z))
            : Vector3.one;

        public float ScaledFootprintRadius
        {
            get
            {
                Vector3 scale = SizeMultiplier;
                return Mathf.Max(0.05f, footprintRadius) * Mathf.Max(scale.x, scale.z);
            }
        }

        public Vector3 ScaledLocalSize => Vector3.Scale(prefab.transform.localScale, SizeMultiplier);

        private static float PositiveOrOne(float value) => value > 0f ? value : 1f;
    }

    [Serializable]
    private struct ItemBinding
    {
        public GameObject instance;
        public GameObject prefab;
        public int typeIndex;
    }

    [Serializable]
    private struct DistributionEntry
    {
        public GameObject prefab;
        public int count;
        public float footprintRadius;
        public Vector3 sizeMultiplier;
        public bool randomYaw;
        public Vector2 yawRange;

        public static DistributionEntry From(DecorationType type)
        {
            return type == null || type.prefab == null || type.count <= 0 ? default :
                new DistributionEntry
                {
                    prefab = type.prefab,
                    count = type.count,
                    footprintRadius = type.footprintRadius,
                    sizeMultiplier = type.SizeMultiplier,
                    randomYaw = type.randomYaw,
                    yawRange = type.YawRange
                };
        }
    }

    [Serializable]
    private struct DistributionSettings
    {
        public bool recorded;
        public int placementVersion;
        public Transform geometry;
        public float wallGap;
        public int seed;
        public float minimumSpacing;
        public float markerClearance;
        public DistributionEntry[] entries;
    }

    [SerializeField] private DecorationType[] decorationTypes = Array.Empty<DecorationType>();
    [SerializeField] private int seed = 12345;
    [SerializeField, Min(0f)] private float minimumSpacing = 2f;
    [SerializeField, Min(0f)] private float markerClearance = 3f;
    [SerializeField, Min(0f)] private float wallGap = 0.03f;
    [SerializeField] private bool generateOnPlayIfEmpty = true;

    [SerializeField, HideInInspector] private Transform generatedRoot;
    [SerializeField, HideInInspector] private DistributionSettings savedDistribution;
    [SerializeField, HideInInspector] private List<ItemBinding> itemBindings = new List<ItemBinding>();

    private readonly HashSet<GameObject> tintedItems = new HashSet<GameObject>();
    private static readonly string[] ColorProperties = { "_BaseColor", "_Color", "_MapTint", "_TintColor" };
    private MaterialPropertyBlock colorBlock;
    private readonly Dictionary<GameObject, float> itemExposure = new Dictionary<GameObject, float>();
    private readonly HashSet<Collider> lightBlockers = new HashSet<Collider>();
    private readonly RaycastHit[] lightHits = new RaycastHit[24];
    private Transform lightingGeometry;
    private Light[] spotlights = Array.Empty<Light>();
    private float nextExposureUpdate;

    private const string GeometryName = "Generated Map002";
    private const string LegacyDecorationsName = "Generated Decorations";
    private const int AttemptsPerItem = 160;
    private const int WallPlacementVersion = 2;

    private struct WallFace
    {
        public BoxCollider wall;
        public Vector3 center;
        public Vector3 normal;
        public Vector3 tangent;
        public float halfLength;
    }

    private struct Placement
    {
        public DecorationType type;
        public int typeIndex;
        public Vector3 position;
        public Vector3 footprintCenter;
        public float footprintRadius;
        public Quaternion rotation;
    }

    private void OnEnable()
    {
        RefreshItemColors();
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
            Undo.undoRedoPerformed += RefreshItemColors;
#endif
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        Undo.undoRedoPerformed -= RefreshItemColors;
        EditorApplication.delayCall -= RefreshItemColors;
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EditorApplication.delayCall -= RefreshItemColors;
        EditorApplication.delayCall += RefreshItemColors;
    }
#endif

    private void Start()
    {
        if (Application.IsPlaying(gameObject) && generateOnPlayIfEmpty && (generatedRoot == null || generatedRoot.childCount == 0) &&
            HasRequestedDecorations())
            GenerateDecorations();
    }

    [ContextMenu("Update Decorations")]
    public void UpdateDecorations()
    {
        if (!HasRequestedDecorations())
        {
            ClearDecorations();
            return;
        }
        if (generatedRoot == null || generatedRoot.childCount == 0)
        {
            GenerateDecorations();
            return;
        }

        int undoGroup = BeginChange("Update Map002 Decorations");
        RestoreLegacyItemBindings();
        bool layoutChanged = DistributionChanged();
        if (layoutChanged)
            GenerateDecorations();
        else
        {
            ResizePlacedItems();
            RefreshItemColors();
            SnapPlacedItemsToGround();
            RememberDistribution();
        }
        EndChange(undoGroup);
    }

    public void RefreshGeneratedDecorations()
    {
        EnsureDecorationsHierarchy();
        if (HasRequestedDecorations()) UpdateDecorations();
    }

    private bool HasRequestedDecorations() =>
        Array.Exists(decorationTypes, entry => entry != null && entry.prefab != null && entry.count > 0);

    private bool DistributionChanged()
    {
        if (!savedDistribution.recorded || savedDistribution.placementVersion != WallPlacementVersion ||
            savedDistribution.geometry != transform.Find(GeometryName) ||
            savedDistribution.wallGap != wallGap || savedDistribution.seed != seed ||
            savedDistribution.minimumSpacing != minimumSpacing ||
            savedDistribution.markerClearance != markerClearance)
            return true;

        int previousLength = savedDistribution.entries?.Length ?? 0;
        for (int i = 0; i < Mathf.Max(previousLength, decorationTypes.Length); i++)
        {
            DistributionEntry before = i < previousLength ? savedDistribution.entries[i] : default;
            DistributionEntry now = i < decorationTypes.Length ? DistributionEntry.From(decorationTypes[i]) : default;
            if (before.prefab != now.prefab || before.count != now.count ||
                before.footprintRadius != now.footprintRadius || before.sizeMultiplier != now.sizeMultiplier ||
                before.randomYaw != now.randomYaw || !before.yawRange.Equals(now.yawRange))
                return true;
        }
        return false;
    }

    private void RememberDistribution()
    {
        savedDistribution = new DistributionSettings
        {
            recorded = true,
            placementVersion = WallPlacementVersion,
            geometry = transform.Find(GeometryName),
            wallGap = wallGap,
            seed = seed,
            minimumSpacing = minimumSpacing,
            markerClearance = markerClearance,
            entries = Array.ConvertAll(decorationTypes, DistributionEntry.From)
        };
    }

    [ContextMenu("Generate Decorations")]
    public void GenerateDecorations()
    {
        if (!gameObject.scene.IsValid())
            return;
#if UNITY_EDITOR
        if (!Application.isPlaying && EditorUtility.IsPersistent(this))
            return;
#endif
        Transform geometry = transform.Find(GeometryName);
        if (geometry == null)
        {
            Debug.LogWarning("Hãy dựng Map002 trước khi rải đồ trang trí.", this);
            return;
        }

        EnsureDecorationsHierarchy();
        Physics.SyncTransforms();
        GatherGeometry(geometry, out var floors, out var faces, out var blocked, out var markers);
        if (floors.Count == 0 || faces.Count == 0)
        {
            Debug.LogWarning("Map002 cần có tường và lối đi khô để đặt đồ sát tường.", this);
            return;
        }

        var random = new System.Random(seed);
        var placements = new List<Placement>();
        for (int typeIndex = 0; typeIndex < decorationTypes.Length; typeIndex++)
        {
            DecorationType type = decorationTypes[typeIndex];
            if (type == null || type.prefab == null || type.count <= 0)
                continue;

            Bounds shape = GetPrefabBounds(type.prefab);
            Vector3 scale = Vector3.Scale(type.ScaledLocalSize, transform.lossyScale);
            int placed = 0;
            while (placed < type.count &&
                TryFindWallPlacement(type, shape, scale, random, floors, faces, blocked, markers, placements,
                    out Placement placement))
            {
                placement.typeIndex = typeIndex;
                placements.Add(placement);
                placed++;
            }

            if (placed < type.count)
                Debug.LogWarning($"{type.prefab.name}: đặt được {placed}/{type.count}.", this);
        }

        if (placements.Count == 0)
        {
            Debug.LogWarning("Chưa có vị trí hợp lệ hoặc chưa gán prefab và số lượng.", this);
            return;
        }

        int undoGroup = BeginChange("Generate Map002 Decorations");
        RemoveGeneratedRoot();
        var items = Map002Hierarchy.ItemRoot(transform);
        generatedRoot = new GameObject(Map002Hierarchy.DecorationsName).transform;
        generatedRoot.SetParent(items, false);

        foreach (Placement placement in placements)
            CreateDecoration(placement);
        RefreshItemColors();
        RememberDistribution();

#if UNITY_EDITOR
        if (!Application.isPlaying)
            Undo.RegisterCreatedObjectUndo(generatedRoot.gameObject, "Generate Map002 Decorations");
#endif
        EndChange(undoGroup);
    }

    [ContextMenu("Snap Decorations To Ground")]
    public void SnapDecorationsToGround()
    {
        if (generatedRoot == null)
            return;

        int undoGroup = BeginChange("Snap Map002 Decorations To Ground");
        SnapPlacedItemsToGround();
        EndChange(undoGroup);
    }

    private void SnapPlacedItemsToGround()
    {
        Transform geometry = transform.Find(GeometryName);
        if (generatedRoot == null || geometry == null)
            return;

        Physics.SyncTransforms();
        var floors = new List<BoxCollider>();
        foreach (BoxCollider floor in geometry.GetComponentsInChildren<BoxCollider>())
        {
            if (floor.enabled && !floor.isTrigger &&
                (floor.name == "Raised walkway" || floor.name == "Basin collider" || floor.name == "Concrete basin"))
                floors.Add(floor);
        }

        foreach (Transform item in generatedRoot)
        {
            Vector3 point = item.position;
            if (TryGetVisualBounds(item, out Bounds visualBounds))
                point = visualBounds.center;
            if (!TryGetGround(floors, point, out float ground))
                continue;

#if UNITY_EDITOR
            if (!Application.isPlaying)
                Undo.RecordObject(item, "Snap Decoration To Ground");
#endif
            SnapVisualBottom(item, ground);
#if UNITY_EDITOR
            if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabInstance(item))
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
#endif
        }
    }

    private static bool TryGetVisualBounds(Transform item, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)))
                continue;
            if (found)
                bounds.Encapsulate(renderer.bounds);
            else
            {
                bounds = renderer.bounds;
                found = true;
            }
        }
        return found;
    }

    private static float GetVisualBottom(Transform item) =>
        TryGetVisualBounds(item, out Bounds bounds) ? bounds.min.y : item.position.y;

    private static void SnapVisualBottom(Transform item, float ground)
    {
        Vector3 position = item.position;
        position.y += ground - GetVisualBottom(item);
        item.position = position;
    }

    [ContextMenu("Clear Decorations")]
    public void ClearDecorations()
    {
        if (generatedRoot == null)
            return;

        int undoGroup = BeginChange("Clear Map002 Decorations");
        RemoveGeneratedRoot();
        EndChange(undoGroup);
    }

    private static bool IsWallOrCover(Collider collider) =>
        collider.name == "Concrete partition" || collider.name == "Low cover" || collider.name == "Locked shutter";

    private static void GatherGeometry(Transform geometry, out List<BoxCollider> floors, out List<WallFace> faces,
        out List<BoxCollider> blocked, out List<Vector3> markers)
    {
        floors = new List<BoxCollider>();
        faces = new List<WallFace>();
        blocked = new List<BoxCollider>();
        markers = new List<Vector3>();

        foreach (BoxCollider collider in geometry.GetComponentsInChildren<BoxCollider>())
        {
            if (!collider.enabled || collider.isTrigger)
                continue;
            if (collider.name == "Raised walkway")
                floors.Add(collider);
            if (!IsWallOrCover(collider))
                continue;
            blocked.Add(collider);
            if (collider.name != "Concrete partition")
                continue;

            AddWallFace(faces, collider, Vector3.right, Vector3.forward, collider.size.x, collider.size.z);
            AddWallFace(faces, collider, Vector3.left, Vector3.forward, collider.size.x, collider.size.z);
            AddWallFace(faces, collider, Vector3.forward, Vector3.right, collider.size.z, collider.size.x);
            AddWallFace(faces, collider, Vector3.back, Vector3.right, collider.size.z, collider.size.x);
        }

        foreach (Transform child in geometry)
        {
            if (child.name.StartsWith("M - ", StringComparison.Ordinal) ||
                child.name.StartsWith("H - ", StringComparison.Ordinal) ||
                child.name.StartsWith("S - ", StringComparison.Ordinal))
            {
                foreach (Transform marker in child)
                    markers.Add(marker.position);
            }
            else if (child.name == "Spawn" || child.name == "Station A" || child.name == "Station B" ||
                child.name == "North gate" || child.name == "Extraction")
                markers.Add(child.position);
        }
    }

    private static void AddWallFace(List<WallFace> faces, BoxCollider wall, Vector3 outward, Vector3 side,
        float thickness, float width)
    {
        Vector3 normal = wall.transform.TransformVector(outward);
        Vector3 tangent = wall.transform.TransformVector(side);
        normal.y = tangent.y = 0f;
        if (normal.sqrMagnitude < 0.0001f || tangent.sqrMagnitude < 0.0001f)
            return;

        faces.Add(new WallFace
        {
            wall = wall,
            center = wall.transform.TransformPoint(wall.center + outward * (thickness * 0.5f)),
            normal = normal.normalized,
            tangent = tangent.normalized,
            halfLength = width * 0.5f * tangent.magnitude
        });
    }

    private static Bounds GetPrefabBounds(GameObject prefab)
    {
        Transform root = prefab.transform;
        Bounds bounds = default;
        bool found = false;
        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)))
                continue;

            Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            Bounds local = renderer.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = toRoot.MultiplyPoint3x4(BoundsCorner(local, i));
                if (found)
                    bounds.Encapsulate(point);
                else
                {
                    bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
            }
        }
        return found ? bounds : new Bounds(Vector3.zero, Vector3.one * 0.15f);
    }

    private static Vector3 BoundsCorner(Bounds bounds, int index)
    {
        Vector3 low = bounds.min;
        Vector3 high = bounds.max;
        return new Vector3((index & 1) == 0 ? low.x : high.x,
            (index & 2) == 0 ? low.y : high.y, (index & 4) == 0 ? low.z : high.z);
    }

    private static Bounds RotateBounds(Bounds shape, Vector3 scale, Quaternion rotation)
    {
        var rotated = new Bounds(rotation * Vector3.Scale(BoundsCorner(shape, 0), scale), Vector3.zero);
        for (int i = 1; i < 8; i++)
            rotated.Encapsulate(rotation * Vector3.Scale(BoundsCorner(shape, i), scale));
        return rotated;
    }

    private bool TryFindWallPlacement(DecorationType type, Bounds shape, Vector3 scale, System.Random random,
        List<BoxCollider> floors, List<WallFace> faces, List<BoxCollider> blocked, List<Vector3> markers,
        List<Placement> placements, out Placement placement)
    {
        Vector2 yawRange = type.YawRange;
        for (int attempt = 0; attempt < AttemptsPerItem; attempt++)
        {
            WallFace face = faces[random.Next(faces.Count)];
            float yaw = type.randomYaw
                ? Mathf.Lerp(yawRange.x,yawRange.y,(float)random.NextDouble())
                : random.Next(2) * 180f;
            Quaternion rotation = Quaternion.AngleAxis(yaw,Vector3.up) *
                Quaternion.LookRotation(face.normal,Vector3.up);
            Bounds footprint = RotateBounds(shape, scale, rotation);

            // Chiếu hộp bao lên hai trục tường để mép mô hình áp sát tường.
            Vector3 centerOffset = rotation * Vector3.Scale(shape.center, scale);
            Vector3 half = Vector3.Scale(shape.extents, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            Vector3 relativeNormal = Quaternion.Inverse(rotation) * face.normal;
            Vector3 relativeTangent = Quaternion.Inverse(rotation) * face.tangent;
            float normalHalf = ProjectionHalf(half, relativeNormal);
            float tangentHalf = ProjectionHalf(half, relativeTangent);
            float available = face.halfLength - tangentHalf;
            if (available < 0f)
                continue;

            float along = ((float)random.NextDouble() * 2f - 1f) * available;
            Vector3 targetCenter = face.center + face.tangent * along + face.normal * (normalHalf + wallGap);
            Vector3 root = targetCenter - centerOffset;
            if (!TryGetGround(floors, targetCenter, out float ground))
                continue;

            root.y = ground;
            footprint.center += root;
            float radius = Mathf.Max(type.ScaledFootprintRadius, Mathf.Max(normalHalf, tangentHalf));
            if (!IsClear(footprint, radius, face.wall, blocked, markers, placements))
                continue;

            placement = new Placement
            {
                type = type,
                position = root,
                footprintCenter = footprint.center,
                footprintRadius = radius,
                rotation = rotation
            };
            return true;
        }

        placement = default;
        return false;
    }

    private static float ProjectionHalf(Vector3 half, Vector3 axis) =>
        half.x * Mathf.Abs(axis.x) + half.y * Mathf.Abs(axis.y) + half.z * Mathf.Abs(axis.z);

    private static bool TryGetGround(List<BoxCollider> floors, Vector3 point, out float ground)
    {
        ground = float.NegativeInfinity;
        foreach (BoxCollider floor in floors)
        {
            Bounds bounds = floor.bounds;
            if (point.x < bounds.min.x || point.x > bounds.max.x ||
                point.z < bounds.min.z || point.z > bounds.max.z)
                continue;
            var ray = new Ray(new Vector3(point.x, bounds.max.y + 1f, point.z), Vector3.down);
            if (floor.Raycast(ray, out RaycastHit hit, bounds.size.y + 2f))
                ground = Mathf.Max(ground, hit.point.y);
        }
        return !float.IsNegativeInfinity(ground);
    }

    private bool IsClear(Bounds footprint, float radius, BoxCollider wall, List<BoxCollider> blocked,
        List<Vector3> markers, List<Placement> placements)
    {
        foreach (BoxCollider obstacle in blocked)
        {
            if (obstacle == wall)
                continue;
            Bounds bounds = obstacle.bounds;
            if (footprint.min.x < bounds.max.x && footprint.max.x > bounds.min.x &&
                footprint.min.z < bounds.max.z && footprint.max.z > bounds.min.z)
                return false;
        }

        float clearance = radius + markerClearance;
        foreach (Vector3 marker in markers)
            if (GroundDistanceSquared(footprint.center, marker) < clearance * clearance)
                return false;

        foreach (Placement placed in placements)
        {
            float distance = Mathf.Max(minimumSpacing, radius + placed.footprintRadius);
            if (GroundDistanceSquared(footprint.center, placed.footprintCenter) < distance * distance)
                return false;
        }
        return true;
    }

    private static float GroundDistanceSquared(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;
        return x * x + z * z;
    }

    private void CreateDecoration(Placement placement)
    {
        GameObject instance;
#if UNITY_EDITOR
        if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabAsset(placement.type.prefab))
            instance = (GameObject)PrefabUtility.InstantiatePrefab(placement.type.prefab, generatedRoot);
        else
#endif
            instance = Instantiate(placement.type.prefab, generatedRoot);

        instance.transform.SetPositionAndRotation(placement.position, placement.rotation);
        instance.SetActive(true);
        if (placement.type.overrideSize)
            instance.transform.localScale = placement.type.ScaledLocalSize;
        SnapVisualBottom(instance.transform, placement.position.y);
        itemBindings.Add(new ItemBinding
        {
            instance = instance,
            prefab = placement.type.prefab,
            typeIndex = placement.typeIndex
        });
        EnsureSolid(instance.transform);
    }

    internal void EnsureDecorationsHierarchy()
    {
        var items = Map002Hierarchy.ItemRoot(transform);
        var target = items.Find(Map002Hierarchy.DecorationsName);
        var existing = generatedRoot;
        if (existing == null) existing = transform.Find(LegacyDecorationsName);
        if (existing == null) existing = target;
        if (existing == null || existing == target)
        {
            if (generatedRoot != existing)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) Undo.RecordObject(this, "Liên kết nhóm trang trí Map002");
#endif
                generatedRoot = existing;
            }
            return;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying) Undo.RecordObject(this, "Chuyển nhóm trang trí Map002");
#endif
        if (target == null)
        {
            MoveDecoration(existing, items);
#if UNITY_EDITOR
            if (!Application.isPlaying) Undo.RecordObject(existing.gameObject, "Đổi tên nhóm trang trí Map002");
#endif
            existing.name = Map002Hierarchy.DecorationsName;
            generatedRoot = existing;
            return;
        }

        for (int i = existing.childCount - 1; i >= 0; --i) MoveDecoration(existing.GetChild(i), target);
        generatedRoot = target;
#if UNITY_EDITOR
        if (!Application.isPlaying) Undo.DestroyObjectImmediate(existing.gameObject);
        else
#endif
            Destroy(existing.gameObject);
    }

    private static void MoveDecoration(Transform decoration, Transform parent)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Undo.SetTransformParent(decoration, parent, "Chuyển nhóm trang trí Map002");
            return;
        }
#endif
        decoration.SetParent(parent, true);
    }

    internal Transform PreviewDecorationRoot()
    {
        EnsureDecorationsHierarchy();
        if(generatedRoot==null && HasRequestedDecorations()) GenerateDecorations();
        return generatedRoot;
    }

    internal Transform PrepareSolidDecorationRoot()
    {
        EnsureDecorationsHierarchy();
        if(generateOnPlayIfEmpty&&(generatedRoot==null||generatedRoot.childCount==0)&&HasRequestedDecorations())
            GenerateDecorations();
        if(generatedRoot==null) return null;
        foreach(Transform decoration in generatedRoot)
            EnsureSolid(decoration);
        return generatedRoot;
    }

    internal static void EnsureSolid(Transform decoration)
    {
        foreach(var body in decoration.GetComponentsInChildren<Rigidbody>())
        {
            body.useGravity=false;
            body.isKinematic=true;
            body.detectCollisions=true;
        }

        bool hasSolid=false;
        foreach(var collider in decoration.GetComponentsInChildren<Collider>())
        {
            if(collider.isTrigger || collider is MeshCollider mesh && mesh.sharedMesh==null) continue;
            collider.enabled=true;
            hasSolid=true;
        }
        if(hasSolid) return;

        var renderers=decoration.GetComponentsInChildren<Renderer>();
        var bounds=new Bounds();
        bool found=false;
        foreach(var renderer in renderers)
        {
            if(!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
            Bounds local=renderer.localBounds;
            Matrix4x4 toRoot=decoration.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
            for(int i=0;i<8;i++)
            {
                Vector3 corner=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                var point=toRoot.MultiplyPoint3x4(local.center+Vector3.Scale(corner,local.extents));
                if(found) bounds.Encapsulate(point);
                else { bounds=new Bounds(point,Vector3.zero); found=true; }
            }
        }
        if(!found) return;
        var fallback=decoration.gameObject.AddComponent<BoxCollider>();
        fallback.center=bounds.center;
        fallback.size=Vector3.Max(bounds.size,Vector3.one*.04f);
    }

    [ContextMenu("Apply Item Sizes")]
    public void ApplySizesToPlacedItems()
    {
        if (generatedRoot == null)
            return;

        int undoGroup = BeginChange("Resize Map002 Decorations");
        RestoreLegacyItemBindings();
        ResizePlacedItems();
        EndChange(undoGroup);
    }

    private void ResizePlacedItems()
    {
        foreach (ItemBinding binding in itemBindings)
        {
            DecorationType type = GetBoundType(binding);
            if (type == null || !type.overrideSize)
                continue;

            Transform item = binding.instance.transform;
            Vector3 nextScale = type.ScaledLocalSize;
            if (item.localScale == nextScale)
                continue;

#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject))
                Undo.RecordObject(item, "Resize Decoration");
#endif
            float floor = GetVisualBottom(item);
            item.localScale = nextScale;
            SnapVisualBottom(item, floor);
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject) && PrefabUtility.IsPartOfPrefabInstance(item))
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
#endif
        }
    }

    [ContextMenu("Apply Item Colors")]
    public void ApplyColorsToPlacedItems()
    {
        if (generatedRoot == null)
            return;

        int undoGroup = BeginChange("Apply Map002 Item Colors");
        RestoreLegacyItemBindings();
        RefreshItemColors();
        EndChange(undoGroup);
    }

    private void RestoreLegacyItemBindings()
    {
#if UNITY_EDITOR
        // Đồ từ bản cũ có thể khôi phục loại thông qua liên kết với prefab.
        if (itemBindings.Count != 0 || Application.IsPlaying(gameObject))
            return;

        foreach (Transform item in generatedRoot)
        {
            GameObject prefab = PrefabUtility.GetCorrespondingObjectFromSource(item.gameObject);
            if (prefab == null)
                continue;
            int index = Array.FindIndex(decorationTypes, type => type != null && type.prefab == prefab);
            if (index >= 0)
                itemBindings.Add(new ItemBinding { instance = item.gameObject, prefab = prefab, typeIndex = index });
        }
#endif
    }

    private DecorationType GetBoundType(ItemBinding binding)
    {
        if (binding.instance == null || binding.typeIndex < 0 || binding.typeIndex >= decorationTypes.Length)
            return null;

        DecorationType type = decorationTypes[binding.typeIndex];
        return type != null && type.prefab != null && type.prefab == binding.prefab ? type : null;
    }

    private void LateUpdate()
    {
        if (!Application.IsPlaying(gameObject) || Time.time < nextExposureUpdate)
            return;

        nextExposureUpdate = Time.time + 0.2f;
        RefreshItemColors(false);
    }

    private void RefreshItemColors() => RefreshItemColors(true);

    private void RefreshItemColors(bool force)
    {
        if (this == null || !gameObject.scene.IsValid())
            return;

        Transform geometry = transform.Find(GeometryName);
        if (geometry != lightingGeometry || force)
        {
            lightingGeometry = geometry;
            spotlights = geometry != null ? geometry.GetComponentsInChildren<Light>(true) : Array.Empty<Light>();
            lightBlockers.Clear();
            if (geometry != null)
            {
                foreach (Collider collider in geometry.GetComponentsInChildren<Collider>(true))
                    if (IsWallOrCover(collider))
                        lightBlockers.Add(collider);
            }
        }

        foreach (ItemBinding binding in itemBindings)
        {
            DecorationType type = GetBoundType(binding);
            if (type == null)
                continue;

            GameObject item = binding.instance;
            if (!type.overrideColor)
            {
                itemExposure.Remove(item);
                ApplyItemColor(item, type, 1f);
                continue;
            }

            float exposure = GetLightExposure(item);
            // Giới hạn số lần ghi material khi giá trị chỉ thay đổi rất nhỏ.
            exposure = Mathf.Round(exposure * 20f) / 20f;
            if (!force && itemExposure.TryGetValue(item, out float previous) && previous == exposure)
                continue;
            itemExposure[item] = exposure;
            ApplyItemColor(item, type, exposure);
        }
    }

    private float GetLightExposure(GameObject item)
    {
        var renderer = item.GetComponentInChildren<Renderer>();
        Vector3 point = renderer != null ? renderer.bounds.center : item.transform.position + Vector3.up * 0.4f;
        float strongest = 0f;
        foreach (Light lamp in spotlights)
        {
            if (lamp == null || !lamp.isActiveAndEnabled || lamp.type != LightType.Spot ||
                lamp.intensity <= 0f || lamp.range <= 0f)
                continue;
            Vector3 offset = point - lamp.transform.position;
            if (offset.sqrMagnitude > lamp.range * lamp.range)
                continue;
            float distance = offset.magnitude;
            if (distance < 0.001f)
                return 1f;

            Vector3 direction = offset / distance;
            float cosine = Vector3.Dot(lamp.transform.forward, direction);
            float outer = Mathf.Cos(lamp.spotAngle * 0.5f * Mathf.Deg2Rad);
            float cone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(outer, Mathf.Min(outer + 0.22f, 1f), cosine));
            float radial = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, distance / lamp.range));
            float exposure = Mathf.InverseLerp(0.03f, 0.28f, cone * radial);
            if (exposure <= strongest || IsLightBlocked(lamp.transform.position, direction, distance))
                continue;

            strongest = exposure;
            if (strongest >= 1f)
                break;
        }
        return strongest;
    }

    private bool IsLightBlocked(Vector3 origin, Vector3 direction, float distance)
    {
        int count = Physics.RaycastNonAlloc(origin, direction, lightHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == lightHits.Length)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (lightBlockers.Contains(hit.collider))
                    return true;
        }
        else
        {
            for (int i = 0; i < count; i++)
                if (lightBlockers.Contains(lightHits[i].collider))
                    return true;
        }
        return false;
    }

    private void ApplyItemColor(GameObject item, DecorationType type, float exposure)
    {
        if (type.overrideColor)
            tintedItems.Add(item);
        else if (!tintedItems.Remove(item))
            return;

        colorBlock ??= new MaterialPropertyBlock();
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material material = materials[slot];
                if (material == null)
                    continue;

                string property = Array.Find(ColorProperties, name => material.HasColor(name));
                if (property == null)
                    continue;

                Color original = material.GetColor(property);
                Color tint = type.overrideColor ? Color.Lerp(type.itemColor, original, exposure) : original;
                tint.a = original.a;
                renderer.GetPropertyBlock(colorBlock, slot);
                colorBlock.SetColor(property, tint);
                renderer.SetPropertyBlock(colorBlock, slot);
            }
        }
    }

    private int BeginChange(string label)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(label);
            Undo.RegisterCompleteObjectUndo(this, label);
            return group;
        }
#endif
        return -1;
    }

    private void EndChange(int undoGroup)
    {
#if UNITY_EDITOR
        if (undoGroup >= 0)
        {
            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.SetDirty(this);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void RemoveGeneratedRoot()
    {
        itemBindings.Clear();
        tintedItems.Clear();
        itemExposure.Clear();
        savedDistribution = default;
        if (generatedRoot == null)
            return;

#if UNITY_EDITOR
        if (!Application.isPlaying)
            Undo.DestroyObjectImmediate(generatedRoot.gameObject);
        else
#endif
        {
            generatedRoot.gameObject.SetActive(false);
            Destroy(generatedRoot.gameObject);
        }
        generatedRoot = null;
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(Map002Decorations))]
public class Map002DecorationsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var decorations = (Map002Decorations)target;
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorUtility.IsPersistent(decorations)))
        {
            if (GUILayout.Button("Cập nhật đồ trang trí"))
                decorations.UpdateDecorations();
            if (GUILayout.Button("Xóa đồ đã rải"))
                decorations.ClearDecorations();
        }
    }
}
#endif
