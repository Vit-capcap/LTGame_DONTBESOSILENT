using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public partial class Map002
{
    [Header("Tường Map002")]
    [Tooltip("Tỷ lệ X theo chiều dài, Y theo chiều cao, Z theo chiều dày của khối tường.")]
    [SerializeField] private Vector3 wallSizeScale = Vector3.one;
    [SerializeField] private bool overrideWallColors;
    [SerializeField] private Color wallBaseColor = new Color32(60, 72, 77, 255);
    [SerializeField] private Color wallLitColor = new Color32(138, 128, 103, 255);
    [SerializeField, HideInInspector] private List<Renderer> wallRenderers = new List<Renderer>();

    private readonly List<Transform[]> patrolRoutes = new List<Transform[]>();

    // Các tham chiếu này được lưu cùng scene để Play dùng chính phần map đã chỉnh.
    [SerializeField, HideInInspector] private Transform layoutRoot;
    [SerializeField, HideInInspector] private Transform stationA;
    [SerializeField, HideInInspector] private Transform stationB;
    [SerializeField, HideInInspector] private Transform goal;
    [SerializeField, HideInInspector] private Transform door;
    [SerializeField, HideInInspector] private GameObject roof;
    [SerializeField, HideInInspector] private Transform[] patrolRoots;
    [SerializeField, HideInInspector] private float builtWidth;
    [SerializeField, HideInInspector] private float builtDepth;

    // Các scene đã dựng từ bản cũ lưu chiều rộng cho cả hai chiều.
    private float BuiltDepth => builtDepth > 0f ? builtDepth : builtWidth;
    public bool HasBuiltLayout => layoutRoot != null;
    public IReadOnlyList<Transform[]> PatrolRoutes => patrolRoutes;
    private bool BuildLayout()
    {
        if (Asset("Walls") == null)
        {
            Debug.LogError($"Map002: Không tìm thấy {Map002MaterialCatalog.Folder}/Walls.mat.", this);
            return false;
        }

        cellSize = CellSize;
        layoutRoot = Marker("Generated Map002", Vector3.zero, transform);
        builtWidth = MapWidth;
        builtDepth = MapDepth;
        List<Vector2Int> lampCells = GetLampCells();
        lamps = new Light[lampCells.Count];
        fixtures = new Renderer[lampCells.Count];
        for (int i = 0; i < lampCells.Count; i++)
            BuildLamp(i, Point(lampCells[i].x, lampCells[i].y));

        BuildGeometry(out stationA, out stationB, out goal);
#if UNITY_EDITOR
        if (!Application.isPlaying)
            PreviewWallColors();
#endif
        BuildPatrols();
        BuildWaterPreview();
        return true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EditorApplication.delayCall -= PreviewWallColors;
        EditorApplication.delayCall += PreviewWallColors;
    }

    [ContextMenu("Preview Wall Colors")]
    public void PreviewWallColors()
    {
        if (this == null || Application.isPlaying || layoutRoot == null || EditorUtility.IsPersistent(this))
            return;

        var properties = new MaterialPropertyBlock();
        foreach (Renderer wall in GetWalls())
        {
            if (wall == null || !SupportsSurfaceLighting(wall.sharedMaterial))
                continue;
            wall.GetPropertyBlock(properties);
            properties.SetColor("_MapTint", overrideWallColors ? wallBaseColor : concreteWalls.baseColor);
            properties.SetColor("_MapLitColor", overrideWallColors ? wallLitColor : concreteWalls.lit);
            if (wall.sharedMaterial.HasProperty("_MapDarkTint"))
                properties.SetColor("_MapDarkTint", concreteWalls.dark);
            wall.SetPropertyBlock(properties);
        }
    }

    [ContextMenu("Generate Map002 in Scene")]
    public void GenerateMapInScene()
    {
        if (Application.isPlaying)
            return;
        if (HasBuiltLayout && !EditorUtility.DisplayDialog("Dựng lại Map002",
            "Dựng lại sẽ thay phần địa hình đã tạo, kể cả chỉnh tay trong đó. Có thể hoàn tác bằng Ctrl+Z.",
            "Dựng lại", "Hủy"))
            return;
        if (Asset("Walls") == null)
        {
            Debug.LogError($"Map002: Không tìm thấy {Map002MaterialCatalog.Folder}/Walls.mat.", this);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Map002");
        Undo.RegisterCompleteObjectUndo(this, "Generate Map002");
        if (layoutRoot != null)
            Undo.DestroyObjectImmediate(layoutRoot.gameObject);
        if (BuildLayout())
            Undo.RegisterCreatedObjectUndo(layoutRoot.gameObject, "Generate Map002");
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(this);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    [ContextMenu("Khôi phục trần nhà Map002")]
    private void RestoreCeilingInScene()
    {
        if (Application.isPlaying || layoutRoot == null || EditorUtility.IsPersistent(this))
            return;

        const string action = "Khôi phục trần nhà Map002";
        Undo.RecordObject(this, action);
        var previousRoof = FindCeiling();
        if (previousRoof != null)
        {
            Undo.RecordObject(previousRoof, action);
            foreach (var component in previousRoof.GetComponents<Component>())
                if (component is Renderer || component is Collider)
                    Undo.RecordObject(component, action);
        }

        EnsureCeiling();
        if (previousRoof == null)
            Undo.RegisterCreatedObjectUndo(roof, action);
        EditorUtility.SetDirty(this);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    [ContextMenu("Show or Hide Ceiling in Scene")]
    public void TogglePreviewCeiling()
    {
        if (Application.isPlaying || roof == null)
            return;
        Undo.RecordObject(roof, "Toggle Map002 Ceiling");
        roof.SetActive(!roof.activeSelf);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif

    private GameObject FindCeiling()
    {
        if (roof != null && roof.transform.IsChildOf(layoutRoot))
            return roof;
        return layoutRoot.Find("Ceiling")?.gameObject;
    }

    private GameObject CreateCeiling(float width, float depth, Material material)
    {
        const float thickness = .4f;
        return Box("Ceiling", new Vector3(0f, ceilingHeight + thickness * .5f, 0f),
            new Vector3(width, thickness, depth), material).gameObject;
    }

    private void EnsureCeiling()
    {
        roof = FindCeiling();
        if (roof == null)
        {
            var basin = layoutRoot.Find("Basin collider");
            float width = basin != null ? basin.localScale.x : builtWidth > 0f ? builtWidth : MapWidth;
            float depth = basin != null ? basin.localScale.z : BuiltDepth > 0f ? BuiltDepth : MapDepth;
            var material = Asset("Walls") ?? Asset("Floor");
            roof = CreateCeiling(width, depth, material);
        }

        roof.SetActive(true);
        if (roof.TryGetComponent<Renderer>(out var renderer))
        {
            renderer.enabled = true;
            renderer.forceRenderingOff = false;
            if (renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (renderer.sharedMaterial == null)
                renderer.sharedMaterial = Asset("Walls") ?? Asset("Floor");
        }

        if (roof.TryGetComponent<Collider>(out var collider))
            collider.enabled = true;
    }

    private IEnumerable<Renderer> GetWalls()
    {
        if (wallRenderers.Count > 0)
            return wallRenderers;
        return System.Array.FindAll(layoutRoot.GetComponentsInChildren<Renderer>(true),
            renderer => renderer.gameObject.name == "Concrete partition");
    }

    private static Material Asset(string name) => Map002MaterialCatalog.Load(name);

    private void BuildGeometry(out Transform stationA, out Transform stationB, out Transform goal)
    {
        Material floor = Asset("Floor");
        Material walls = Asset("Walls");
        Material cover = Asset("Cover");
        stationOff = Asset("StationOff");

        Renderer basin = Box("Basin collider", new Vector3(0, -0.3f, 0),
            new Vector3(MapWidth, 0.6f, MapDepth), floor);
        basin.enabled = false;
        roof = CreateCeiling(MapWidth, MapDepth, walls);

        stationA = stationB = goal = playerSpawn = null;
        wallRenderers.Clear();
        missionItems.Clear();
        supportItems.Clear();
        spawnPoints.Clear();
        Transform missionGroup = Marker("M - Vật phẩm nhiệm vụ", Vector3.zero, layoutRoot);
        Transform supportGroup = Marker("H - Vật phẩm hỗ trợ", Vector3.zero, layoutRoot);
        Transform spawnGroup = Marker("S - Điểm vào", Vector3.zero, layoutRoot);
        for (int z = 0; z < Layout.Length; z++)
        {
            BuildRow(z, walls, floor);
            for (int x = 0; x < Layout[z].Length; x++)
            {
                char tile = Layout[z][x];
                Vector3 center = Point(x, z);
                switch (tile)
                {
                    case 'S':
                        Transform spawn = AddGridMarker("S", spawnPoints, spawnGroup, x, z);
                        if (playerSpawn == null)
                            playerSpawn = spawn;
                        break;
                    case 'M':
                        AddGridMarker("M", missionItems, missionGroup, x, z);
                        break;
                    case 'H':
                        AddGridMarker("H", supportItems, supportGroup, x, z);
                        break;
                    case 'A':
                        stationA = BuildStation("A", center, out stationAVisual);
                        break;
                    case 'B':
                        stationB = BuildStation("B", center, out stationBVisual);
                        break;
                    case 'D':
                        Transform gate = Marker("North gate", center, layoutRoot);
                        door = Box("Locked shutter", Vector3.up * ceilingHeight / 2,
                            new Vector3(CellSize, ceilingHeight, 0.45f), cover, parent: gate).transform;
                        AddSign("EXIT", gate, new Vector3(0, ceilingHeight * 0.68f, -0.24f));
                        break;
                    case 'X':
                        goal = Marker("Extraction", center, layoutRoot);
                        break;
                    case 'o':
                        Box("Low cover", center + Vector3.up * 0.95f,
                            new Vector3(CellSize * 0.48f, 1.9f, CellSize * 0.28f), cover);
                        break;
                }
            }
        }
    }

    private void BuildRow(int z, Material wall, Material floor)
    {
        for (int x = 0; x < Layout[z].Length;)
        {
            int first = x;
            char kind = GroundKind(x++, z);
            // Giữ mỗi mảng đủ ngắn để nhận các đèn xung quanh nó.
            while (x < Layout[z].Length && x - first < 3 && GroundKind(x, z) == kind)
                x++;

            Vector3 center = (Point(first, z) + Point(x - 1, z)) * 0.5f;
            float width = (x - first) * CellSize;
            if (kind == '#')
            {
                var scale = new Vector3(Mathf.Max(0.05f, wallSizeScale.x), Mathf.Max(0.05f, wallSizeScale.y),
                    Mathf.Max(0.05f, wallSizeScale.z));
                Vector3 size = Vector3.Scale(new Vector3(width, ceilingHeight, CellSize), scale);
                Renderer renderer = Box("Concrete partition", center + Vector3.up * size.y * 0.5f, size, wall);
                wallRenderers.Add(renderer);
            }
            else if (kind == '.')
                Box("Raised walkway", center + Vector3.up * 0.18f,
                    new Vector3(width, 0.36f, CellSize), floor);
            else
                Box("Flooded floor", center - Vector3.up * 0.06f,
                    new Vector3(width, 0.12f, CellSize), floor, hasCollider: false);
        }
    }

    private char GroundKind(int x, int z)
    {
        if (Layout[z][x] == '#')
            return '#';
        return x >= 15 && x <= 19 && z >= 12 && z <= 28 ? '~' : '.';
    }

    private Transform BuildStation(string label, Vector3 point, out Renderer indicator)
    {
        Transform station = Marker($"Station {label}", point + Vector3.forward * CellSize * 0.14f, layoutRoot);
        Box("Panel", Vector3.up * 0.85f, new Vector3(0.85f, 1.7f, 0.65f), stationOff, parent: station);
        indicator = Box("Indicator", Vector3.up * 1.85f, Vector3.one * 0.42f,
            stationOff, hasCollider: false, parent: station);
        AddSign(label, station, new Vector3(0, 2.33f, -0.37f));
        return Marker("Switch", -Vector3.forward * 0.55f, station);
    }

    private void BuildPatrols()
    {
        patrolRoots = new Transform[PatrolCells.Length];
        for (int i = 0; i < PatrolCells.Length; i++)
        {
            Transform root = Marker($"Patrol {i + 1}", Vector3.zero, layoutRoot);
            patrolRoots[i] = root;
            foreach (Vector2Int cell in PatrolCells[i])
                Marker($"Point {root.childCount + 1}", Point(cell.x, cell.y) + Vector3.up * 0.37f, root);
        }
    }

    private void ReadPatrols()
    {
        if (patrolRoots == null)
            return;
        foreach (Transform root in patrolRoots)
        {
            if (root == null)
                continue;
            var points = new Transform[root.childCount];
            for (int i = 0; i < points.Length; i++)
                points[i] = root.GetChild(i);
            patrolRoutes.Add(points);
        }
    }

    private Transform AddGridMarker(string prefix, List<Transform> points, Transform group, int x, int z)
    {
        float height = GroundKind(x, z) == '~' ? 0.02f : 0.38f;
        Transform marker = Marker($"{prefix}{points.Count + 1} ({x}, {z})",
            Point(x, z) + Vector3.up * height, group);
        points.Add(marker);
        return marker;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        DrawGridMarkers(missionItems, MissionMarkerColor);
        DrawGridMarkers(supportItems, SupportMarkerColor);
        DrawGridMarkers(spawnPoints, SpawnMarkerColor);
    }

    private static void DrawGridMarkers(List<Transform> points, Color color)
    {
        var oldColor = Handles.color;
        foreach (Transform point in points)
        {
            if (point == null)
                continue;
            Handles.color = color;
            Vector3 label = point.position + Vector3.up * 1.6f;
            Handles.DrawWireDisc(label, Vector3.up, 1.5f);
            Handles.Label(label + Vector3.up * 0.2f, point.name);
        }
        Handles.color = oldColor;
    }
#endif

    private Renderer Box(string label, Vector3 point, Vector3 size, Material material,
        bool hasCollider = true, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = label;
        go.transform.SetParent(parent != null ? parent : layoutRoot, false);
        go.transform.localPosition = point;
        go.transform.localScale = size;
        Renderer renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        Collider collider = go.GetComponent<Collider>();
        collider.enabled = hasCollider;
        return renderer;
    }

    private static void AddSign(string label, Transform parent, Vector3 localPosition)
    {
        var sign = Marker(label, localPosition, parent).gameObject.AddComponent<TextMesh>();
        sign.transform.localScale = Vector3.one * 0.34f;
        sign.text = label;
        sign.anchor = TextAnchor.MiddleCenter;
        sign.characterSize = 0.3f;
        sign.fontSize = 48;
        sign.color = new Color32(228, 218, 193, 255);
    }

    private static Transform Marker(string label, Vector3 point, Transform parent)
    {
        var marker = new GameObject(label).transform;
        marker.SetParent(parent, false);
        marker.localPosition = point;
        return marker;
    }
}
