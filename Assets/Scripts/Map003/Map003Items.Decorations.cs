using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public partial class Map003Items
{
    [Serializable]
    public class DecorationType
    {
        public GameObject prefab;
        [Min(0)] public int count = 10;
        [Tooltip("Tỷ lệ theo prefab. Mỗi trục mặc định là 1.")]
        public Vector3 sizeScale = Vector3.one;
        public bool overrideColor;
        public Color itemColor = Color.white;
    }

    [Serializable]
    public sealed class DecorationPlacement
    {
        public int seed = 30032;
        [Min(0f)] public float wallGap = .06f;
        [Min(0f)] public float spacing = .35f;
        public bool randomYaw = true;
        [Range(0f,180f)] public float yawVariation = 24f;
    }

    [Serializable]
    private sealed class LegacyDecorationType : DecorationType
    {
        public bool inDarkRooms = true;
        public bool inCorridors = true;
    }

    [Serializable]
    private struct TintBinding
    {
        public GameObject item;
        public Color color;
    }

    [SerializeField, HideInInspector] private int decorationSeed = 30032;
    [SerializeField, HideInInspector] private bool useDefaultDecorations;
    [SerializeField, HideInInspector] private DecorationType[] darkRoomDecorations = Array.Empty<DecorationType>();
    [SerializeField, HideInInspector] private DecorationType[] corridorDecorations = Array.Empty<DecorationType>();
    [SerializeField, HideInInspector] private LegacyDecorationType[] decorationTypes = Array.Empty<LegacyDecorationType>();
    [SerializeField,HideInInspector,Min(0f)] private float decorationWallGap = .06f;
    [SerializeField,HideInInspector,Min(0f)] private float decorationSpacing = .35f;
    [SerializeField, HideInInspector] private bool randomDecorationYaw = true;
    [SerializeField,HideInInspector,Range(0f,180f)] private float decorationYawVariation = 24f;
    [SerializeField, HideInInspector] private int decorationCleanupVersion;
    [SerializeField, HideInInspector] private Transform decorationRoot;
    [SerializeField, HideInInspector] private int decorationCollisionVersion;
    [SerializeField, HideInInspector] private List<TintBinding> decorationTints = new List<TintBinding>();

    private static readonly HashSet<string> RetiredDecorationNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Container_Green", "Vehicle_Pickup_Armored", "Vehicle_Sports_Armored"
    };

    private void ApplyDecorationCleanup()
    {
        if(decorationCleanupVersion>=1) return;
        useDefaultDecorations=false;
        ClearCount(darkRoomDecorations);
        ClearCount(corridorDecorations);
        ClearCount(decorationTypes);
        decorationCleanupVersion=1;

        void ClearCount(DecorationType[] types)
        {
            foreach(var type in types??Array.Empty<DecorationType>())
                if(type?.prefab!=null&&RetiredDecorationNames.Contains(type.prefab.name.Trim())) type.count=0;
        }
    }

    private static readonly string[] TintProperties = { "_BaseColor", "_Color", "_MapTint", "_TintColor" };
    private void OnEnable()
    {
        foreach (TintBinding binding in decorationTints)
            if (binding.item != null && binding.item.GetComponent<Map003RoomPropLighting>() == null)
                SetTint(binding.item, binding.color);
    }

    [ContextMenu("Rebuild Map003 Decorations")]
    public void RebuildDecorations()
    {
        var owner = GetComponent<Map003>();
        if (owner == null || owner.BuiltGeometry == null || !gameObject.scene.IsValid())
        {
            Debug.LogWarning("Map003: hãy dựng map trước khi rải đồ.", this);
            return;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && EditorUtility.IsPersistent(this))
            return;
#endif
        EnsureDecorationSystems(owner);

#if UNITY_EDITOR
        int undoGroup = -1;
        if (!Application.isPlaying)
        {
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Decorate Map003");
            Undo.RegisterCompleteObjectUndo(this, "Decorate Map003");
        }
#endif

        if (decorationRoot != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                Undo.DestroyObjectImmediate(decorationRoot.gameObject);
            else
#endif
            {
                decorationRoot.gameObject.SetActive(false);
                Destroy(decorationRoot.gameObject);
            }
        }

        var plan = PlanItems(owner, Application.isPlaying ? owner.RoundSeed : owner.PreviewSeed);
        decorationTints.Clear();
        decorationRoot = new GameObject(ItemRootName).transform;
        decorationRoot.SetParent(transform, false);
        EnsureItemGroup(SupportGroup);
        EnsureItemGroup(TaskGroup);
        EnsureItemGroup(KeyGroup);
        var darkRoot = EnsureItemGroup(RoomDecorationGroup);
        var corridorRoot = EnsureItemGroup(LobbyDecorationGroup);
        var layout = new WallLayout(owner, BuildPickupClearances(owner, plan));
        if (!Application.isPlaying) RenderPickupPreview(owner, plan);
        var room = GetComponent<Map003ItemsDecorationsRoom>();
        var lobby = GetComponent<Map003ItemsDecorationsLobby>();
        PlaceSet(room.items, darkRoot, true, room.useDefaults, room.placement);
        PlaceSet(lobby.items, corridorRoot, false, lobby.useDefaults, lobby.placement);
        decorationCollisionVersion = 2;

        void PlaceSet(DecorationType[] types, Transform parent, bool dark, bool defaults, DecorationPlacement settings)
        {
            settings ??= new DecorationPlacement();
            var random = new System.Random(settings.seed);
            for (int i = layout.spots.Count - 1; i > 0; i--)
            {
                int index = random.Next(i + 1);
                (layout.spots[i], layout.spots[index]) = (layout.spots[index], layout.spots[i]);
            }
            if (defaults)
            {
                Populate(parent, layout, random, null, dark ? 27 : 18, dark, !dark, Vector3.one,
                    false, Color.white, dark ? 0 : 1, settings);
                if (!dark)
                    Populate(parent, layout, random, null, 12, false, true, Vector3.one, false, Color.white, 2, settings);
            }

            foreach (var type in types ?? Array.Empty<DecorationType>())
            {
                if (type?.prefab == null || type.count <= 0) continue;
                layout.BeginPlacementDiagnostics();
                int count = Populate(parent, layout, random, type.prefab, type.count, dark, !dark,
                    type.sizeScale, type.overrideColor, type.itemColor, 0, settings);
                if (count < type.count)
                    Debug.LogWarning($"Map003: {type.prefab.name} đặt được {count}/{type.count} trong {(dark ? "phòng tối" : "hành lang")}. " +
                        layout.DescribePlacementFailures(dark), this);
            }
        }

#if UNITY_EDITOR
        if (undoGroup >= 0)
        {
            Undo.RegisterCreatedObjectUndo(decorationRoot.gameObject, "Decorate Map003");
            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.SetDirty(this);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private void EnsureDecorationSystems(Map003 owner)
    {
        ApplyDecorationCleanup();
        owner.EnsureSystem<Map003ItemsDecorationsRoom>(room =>
        {
            room.items = Migrate(darkRoomDecorations, true);
            room.placement = Placement();
            room.useDefaults = useDefaultDecorations;
        });
        owner.EnsureSystem<Map003ItemsDecorationsLobby>(lobby =>
        {
            lobby.items = Migrate(corridorDecorations, false);
            lobby.placement = Placement();
            lobby.useDefaults = useDefaultDecorations;
        });

        DecorationPlacement Placement() => new DecorationPlacement
        {
            seed = decorationSeed, wallGap = decorationWallGap, spacing = decorationSpacing,
            randomYaw = randomDecorationYaw, yawVariation = decorationYawVariation
        };

        DecorationType[] Migrate(DecorationType[] source, bool dark)
        {
            var result = new List<DecorationType>(source ?? Array.Empty<DecorationType>());
            foreach (var type in decorationTypes ?? Array.Empty<LegacyDecorationType>())
            {
                if (type == null || (dark ? !type.inDarkRooms : !type.inCorridors)) continue;
                int count = type.inDarkRooms && type.inCorridors ? type.count / 2 + (dark ? type.count % 2 : 0) : type.count;
                if (count <= 0) continue;
                result.Add(new DecorationType { prefab = type.prefab, count = count, sizeScale = type.sizeScale,
                    overrideColor = type.overrideColor, itemColor = type.itemColor });
            }
            return result.ToArray();
        }
    }

    private int Populate(Transform parent,WallLayout layout,System.Random random,GameObject prefab,
        int requested,bool dark,bool corridor,Vector3 scale,bool overrideColor,Color color,int shape,DecorationPlacement settings)
    {
        int placed=0;
        for(int i=0;i<requested;i++)
        {
            var item=prefab!=null?InstantiateVisual(prefab,parent):
                Primitive(shape==1?PrimitiveType.Cylinder:PrimitiveType.Cube,parent,"Đồ trang trí",
                    shape==1?"Rail":shape==2?"Wall":"Pump");
            if(prefab==null)
                item.transform.localScale=shape==1?new Vector3(.9f,.55f,.9f):
                    shape==2?new Vector3(1.4f,1.9f,.55f):new Vector3(1.3f,.9f,1f);
            item.transform.localScale=Vector3.Scale(item.transform.localScale,
                new Vector3(Positive(scale.x),Positive(scale.y),Positive(scale.z)));
            // Measure renderer bounds in the map coordinate system, preserving the prefab's own facing.
            item.transform.position=layout.root.position;
            item.transform.rotation=layout.root.rotation*item.transform.localRotation;
            item.SetActive(true);
            DisablePhysics(item);
            var model=Measure(item,layout.root);
            if(model.Count==0)
            {
                if(i==0) Debug.LogWarning($"Map003: {item.name} không có hình hiển thị để đặt sát tường.",this);
                RemoveUnusedDecoration(item);
                break;
            }

            float variation=Mathf.Clamp(settings.yawVariation,0f,180f);
            float angle=settings.randomYaw?(float)(random.NextDouble()*2-1)*variation:0f;
            float spacing = Mathf.Max(0f, settings.spacing);
            if (!layout.TryPlace(model, angle, dark, corridor, Mathf.Max(0f, settings.wallGap),
                    spacing, out Quaternion turn, out Vector3 translation))
            {
                if (!layout.TryPlaceOnOpenFloor(model, random, dark, angle, spacing, out turn, out translation))
                {
                    RemoveUnusedDecoration(item);
                    continue;
                }
            }

            item.transform.rotation=layout.root.rotation*turn*Quaternion.Inverse(layout.root.rotation)*item.transform.rotation;
            item.transform.position=layout.root.TransformPoint(translation);
            AddSolidCollider(item.transform);
            if(overrideColor)
            {
                SetTint(item,color);
                decorationTints.Add(new TintBinding {item=item,color=color});
            }
            if (dark)
                Map003RoomPropLighting.Attach(item.transform, layout.Owner, true, overrideColor, color);
            placed++;
        }
        return placed;
    }

    private List<Bounds> BuildPickupClearances(Map003 owner, List<PressurePump.Rooms.RoomItem> plan)
    {
        var root = owner.BuiltGeometry;
        var areas = new List<Bounds>(plan.Count);
        foreach (var pickup in plan)
        {
            Vector3 position = PressurePump.Rooms.RoomFlow.Vec(pickup.p);
            Vector3 ground = root.InverseTransformPoint(position);
            var area = new Bounds(ground + Vector3.up * 1.2f, new Vector3(2.8f, 2.4f, 2.8f));
            areas.Add(area);
            var visual = CreatePlanVisual(pickup.kind, decorationRoot, position);
            foreach (var piece in Measure(visual.gameObject, root))
            {
                var footprint = TransformBounds(piece.bounds, piece.toMap);
                footprint.Expand(new Vector3(1.2f, 0f, 1.2f));
                areas.Add(footprint);
            }
            RemoveUnusedDecoration(visual.gameObject);
        }
        return areas;
    }

    private static void RemoveUnusedDecoration(GameObject item)
    {
        item.SetActive(false);
        if(Application.isPlaying) Destroy(item);
        else DestroyImmediate(item);
    }

    private struct VisualBounds
    {
        public Bounds bounds;
        public Matrix4x4 toMap;
    }

    private struct WallSpot
    {
        public Bounds floor;
        public Vector3 face,inward;
        public bool dark;
    }

    private sealed class WallLayout
    {
        public readonly Transform root;
        public readonly List<WallSpot> spots=new List<WallSpot>();
        private readonly Map003 owner;
        public Map003 Owner => owner;
        private readonly List<Bounds> roomFloors = new List<Bounds>();
        private readonly List<Bounds> corridorFloors = new List<Bounds>();
        private readonly Dictionary<Bounds, Vector2Int> corridorDirections = new Dictionary<Bounds, Vector2Int>();
        private readonly List<Bounds> obstacles = new List<Bounds>();
        private readonly List<Bounds> reservedPickups;
        private readonly List<Bounds> placed = new List<Bounds>();
        private Vector3 lastModelSize;
        private int unsupported, blocked, reserved, crowded, narrow;

        public void BeginPlacementDiagnostics()
        {
            lastModelSize = Vector3.zero;
            unsupported = blocked = reserved = crowded = narrow = 0;
        }

        public string DescribePlacementFailures(bool dark) =>
            $"Mô hình {lastModelSize.x:0.##} × {lastModelSize.y:0.##} × {lastModelSize.z:0.##} m. " +
            $"Số vùng sàn: {(dark ? roomFloors.Count : corridorFloors.Count)}. " +
            $"Vị trí thử bị loại: ngoài sàn {unsupported}, hẹp {narrow}, vướng vách/trần {blocked}, " +
            $"vùng vật phẩm/lối ra {reserved}, vướng đồ đã đặt {crowded}.";
        private static readonly Vector3[] Sides={Vector3.right,Vector3.left,Vector3.forward,Vector3.back};

        public WallLayout(Map003 owner, List<Bounds> reservedPickups)
        {
            this.owner=owner;
            root=owner.BuiltGeometry;
            this.reservedPickups = reservedPickups;
            foreach(var collider in root.GetComponentsInChildren<BoxCollider>())
            {
                if(!collider.enabled||collider.isTrigger) continue;
                var bounds=TransformBounds(new Bounds(collider.center,collider.size),
                    root.worldToLocalMatrix*collider.transform.localToWorldMatrix);
                bool dark=collider.name==DarkFloor;
                if (dark || collider.name == CorridorFloor)
                {
                    if (!dark) corridorFloors.Add(bounds);
                    AddFloorSites(collider, bounds, dark);
                }
                else obstacles.Add(bounds);
            }
            foreach (var tile in corridorFloors)
                corridorDirections[tile] = new Vector2Int(Continues(tile, true) ? 1 : 0, Continues(tile, false) ? 1 : 0);
            foreach (var room in owner.Rooms)
            {
                var volume = room?.bounds;
                if (volume == null || !volume.enabled) continue;
                roomFloors.Add(TransformBounds(new Bounds(volume.center, volume.size),
                    root.worldToLocalMatrix * volume.transform.localToWorldMatrix));
            }
        }

        private void AddFloorSites(BoxCollider floorCollider,Bounds floor,bool dark)
        {
            foreach(Vector3 outward in Sides)
            {
                bool x=outward.x!=0;
                Vector3 tangent=x?Vector3.forward:Vector3.right;
                float normalHalf=x?floor.extents.x:floor.extents.z;
                float tangentHalf=x?floor.extents.z:floor.extents.x;
                float limit=Mathf.Max(0,tangentHalf-.9f);
                for(float along=-limit;along<=limit+.01f;along+=1.6f)
                {
                    Vector3 center=floor.center+tangent*along;
                    center.y=floor.max.y+.65f;
                    Vector3 p=root.TransformPoint(center);
                    Vector3 edge=root.TransformPoint(center+outward*(normalHalf+.25f));
                    var ray=edge-p;
                    if(!Physics.Raycast(p,ray.normalized,out var hit,ray.magnitude,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    if(hit.collider==floorCollider||(hit.collider.name!="Vách kín"&&hit.collider.name!="Vách")||
                        !hit.collider.transform.IsChildOf(root)||
                        Vector3.Dot(hit.normal,root.TransformDirection(-outward).normalized)<.8f) continue;
                    Vector3 face=root.InverseTransformPoint(hit.point);
                    float faceDistance=Vector3.Dot(face-center,outward);
                    if(faceDistance<normalHalf-.4f) continue;
                    face.y=floor.max.y;
                    if(owner.IsReservedItemPosition(root.TransformPoint(face-outward*.3f))) continue;
                    spots.Add(new WallSpot {floor=floor,face=face,inward=-outward,dark=dark});
                }
            }
        }

        public bool TryPlace(List<VisualBounds> model,float angle,bool dark,bool corridor,float gap,float spacing,
            out Quaternion turn,out Vector3 translation)
        {
            var projections=new Dictionary<Vector3,Bounds>();
            foreach(var candidate in spots)
            {
                if(candidate.dark?!dark:!corridor) continue;
                var facing=Quaternion.LookRotation(candidate.inward,Vector3.up)*Quaternion.Euler(0,angle,0);
                if(!projections.TryGetValue(candidate.inward,out Bounds rotated))
                {
                    rotated = RotateBounds(model, facing);
                    projections.Add(candidate.inward,rotated);
                }
                bool x=candidate.inward.x!=0;
                float depth=x?rotated.extents.x:rotated.extents.z;
                float span=x?candidate.floor.size.x:candidate.floor.size.z;
                // Giữ phần giữa lối đi trống ngay cả khi hai bên tường đều có đồ.
                if (!dark && depth * 2f + gap > (span - 2.5f) * .5f)
                {
                    narrow++;
                    continue;
                }
                Vector3 center=candidate.face+candidate.inward*(depth+gap);
                center.y=candidate.floor.max.y+rotated.extents.y;
                if (!TryReserve(new Bounds(center, rotated.size), spacing, candidate.floor.max.y, dark)) continue;
                turn = facing;
                translation = center - rotated.center;
                return true;
            }
            turn = Quaternion.identity;
            translation = default;
            return false;
        }

        public bool TryPlaceOnOpenFloor(List<VisualBounds> model, System.Random random, bool dark, float angle, float spacing,
            out Quaternion turn, out Vector3 translation)
        {
            turn = Quaternion.identity;
            translation = default;
            var floors = dark ? roomFloors : corridorFloors;
            if (floors.Count == 0) return false;

            int start = random.Next(floors.Count);
            var turns = new[] { Quaternion.Euler(0f, angle, 0f), Quaternion.identity, Quaternion.Euler(0f, 90f, 0f) };
            lastModelSize = RotateBounds(model, Quaternion.identity).size;
            const int grid = 8;
            const float inset = .45f;
            foreach (var facing in turns)
            {
                Bounds rotated = RotateBounds(model, facing);
                for (int index = 0; index < floors.Count; index++)
                {
                    Bounds floor = floors[(start + index) % floors.Count];
                    // In corridors the center stays on this tile; the footprint may span adjacent corridor tiles.
                    float x = floor.extents.x - (dark ? rotated.extents.x : 0f) - inset;
                    float z = floor.extents.z - (dark ? rotated.extents.z : 0f) - inset;
                    if (x < 0f || z < 0f) { unsupported++; continue; }

                    int first = random.Next(grid * grid);
                    for (int sample = 0; sample < grid * grid; sample++)
                    {
                        int slot = (first + sample * 17) % (grid * grid);
                        float dx = ((slot % grid + (float)random.NextDouble()) / grid * 2f - 1f) * x;
                        float dz = ((slot / grid + (float)random.NextDouble()) / grid * 2f - 1f) * z;
                        float groundY = dark ? floor.min.y : floor.max.y;
                        var center = new Vector3(floor.center.x + dx, groundY + rotated.extents.y, floor.center.z + dz);
                        var area = new Bounds(center, rotated.size);
                        if (!TryReserve(area, spacing, groundY, dark)) continue;

                        turn = facing;
                        translation = center - rotated.center;
                        return true;
                    }
                }
            }
            return false;
        }

        private bool FloorSupports(Bounds area, float groundY, bool dark)
        {
            if (dark)
                return roomFloors.Exists(room => Mathf.Abs(room.min.y - groundY) < .05f &&
                    area.min.x >= room.min.x && area.max.x <= room.max.x &&
                    area.min.z >= room.min.z && area.max.z <= room.max.z);

            const float lane = 2.5f;
            float covered = 0f;
            foreach (var tile in corridorFloors)
            {
                if (Mathf.Abs(tile.max.y - groundY) >= .05f) continue;
                float minX = Mathf.Max(tile.min.x, area.min.x), maxX = Mathf.Min(tile.max.x, area.max.x);
                float minZ = Mathf.Max(tile.min.z, area.min.z), maxZ = Mathf.Min(tile.max.z, area.max.z);
                if (minX >= maxX || minZ >= maxZ) continue;
                covered += (maxX - minX) * (maxZ - minZ);

                // Check only directions in which this tile's passage actually continues.
                Vector2Int directions = corridorDirections[tile];
                if ((directions.x != 0 && Mathf.Max(tile.max.z - maxZ, minZ - tile.min.z) < lane) ||
                    (directions.y != 0 && Mathf.Max(tile.max.x - maxX, minX - tile.min.x) < lane))
                {
                    narrow++;
                    return false;
                }
            }
            return covered >= area.size.x * area.size.z - .005f;
        }

        private bool Continues(Bounds tile, bool alongX)
        {
            Vector3 key = tile.center;
            float span = alongX ? tile.size.x : tile.size.z;
            return corridorFloors.Exists(other => Mathf.Abs(other.max.y - tile.max.y) < .05f &&
                (alongX
                    ? Mathf.Abs(other.center.z - key.z) < .05f && Mathf.Abs(Mathf.Abs(other.center.x - key.x) - span) < .05f
                    : Mathf.Abs(other.center.x - key.x) < .05f && Mathf.Abs(Mathf.Abs(other.center.z - key.z) - span) < .05f));
        }

        private static Bounds RotateBounds(List<VisualBounds> model, Quaternion turn)
        {
            var yaw = Matrix4x4.Rotate(turn);
            var rotated = TransformBounds(model[0].bounds, yaw * model[0].toMap);
            for (int i = 1; i < model.Count; i++)
                rotated.Encapsulate(TransformBounds(model[i].bounds, yaw * model[i].toMap));
            return rotated;
        }

        private bool TryReserve(Bounds area, float spacing, float groundY, bool dark)
        {
            int before = narrow;
            if (!FloorSupports(area, groundY, dark))
            {
                if (narrow == before) unsupported++;
                return false;
            }
            if (Reserved(area, groundY) || reservedPickups.Exists(other => other.Intersects(area)))
            {
                reserved++;
                return false;
            }

            var check = area;
            check.Expand(new Vector3(-Mathf.Min(.012f, area.size.x * .5f), -Mathf.Min(.012f, area.size.y * .5f),
                -Mathf.Min(.012f, area.size.z * .5f)));
            if (obstacles.Exists(other => other.Intersects(check))) { blocked++; return false; }

            var spaced = area;
            spaced.Expand(new Vector3(spacing * 2f, 0f, spacing * 2f));
            if (placed.Exists(other => other.Intersects(spaced))) { crowded++; return false; }

            placed.Add(area);
            return true;
        }

        private bool Reserved(Bounds area,float floor)
        {
            for(int i=0;i<5;i++)
            {
                var point=i==4?area.center:new Vector3((i&1)==0?area.min.x:area.max.x,0,
                    (i&2)==0?area.min.z:area.max.z);
                point.y=floor;
                if(owner.IsReservedItemPosition(root.TransformPoint(point))) return true;
            }
            return false;
        }
    }

    private static List<VisualBounds> Measure(GameObject item,Transform root)
    {
        var result=new List<VisualBounds>();
        foreach(var renderer in item.GetComponentsInChildren<Renderer>())
        {
            if(!renderer.enabled||renderer.forceRenderingOff) continue;
            Bounds bounds;
            if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                bounds = skinned.localBounds;
            else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                bounds = filter.sharedMesh.bounds;
            else if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
            else bounds = renderer.localBounds;

            result.Add(new VisualBounds{bounds=bounds,
                toMap=root.worldToLocalMatrix*renderer.transform.localToWorldMatrix});
        }
        return result;
    }

    private static Bounds TransformBounds(Bounds source,Matrix4x4 matrix)
    {
        var result=new Bounds(matrix.MultiplyPoint3x4(source.min),Vector3.zero);
        for(int i=1;i<8;i++)
            result.Encapsulate(matrix.MultiplyPoint3x4(new Vector3(
                (i&1)==0?source.min.x:source.max.x,(i&2)==0?source.min.y:source.max.y,
                (i&4)==0?source.min.z:source.max.z)));
        return result;
    }

    private static void SetTint(GameObject item, Color color)
    {
        var block = new MaterialPropertyBlock();
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material material = materials[slot];
                if (material == null)
                    continue;
                string property = Array.Find(TintProperties, name => material.HasColor(name));
                if (property == null)
                    continue;
                Color tint = color;
                tint.a = material.GetColor(property).a;
                renderer.GetPropertyBlock(block, slot);
                block.SetColor(property, tint);
                renderer.SetPropertyBlock(block, slot);
            }
        }
    }

    private static float Positive(float value) => value > 0f ? value : 1f;

}
