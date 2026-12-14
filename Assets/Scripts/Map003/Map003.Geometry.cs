using System.Collections.Generic;
using UnityEngine;

public partial class Map003
{
    private const string GeneratedMapName = "Generated Map003";

    private bool BuildMap()
    {
        if (Mat("Steel") == null)
        {
            Debug.LogError("Map003: thiếu material trong Resources/Map003.", this);
            return false;
        }

        UpdateLegacyLightingDefaults();
        LightingSettings.ApplyRoundLampDefaults();
        ReleaseLampBeams();
        circuitOn=true;
        generatedRoot = Marker(GeneratedMapName, transform, Vector3.zero);
        builtMapVersion = MapVersion;
        var circuit = new List<Light>();
        var fixtures = new List<Renderer>();
        bool[,,] grid = CreateFloorGrid();
        rooms = new DarkRoom[RoomPlans.Length];

        for (int level = 0; level < Levels; level++)
        {
            Transform levelRoot = Marker("Tầng " + (level + 1), generatedRoot, Vector3.zero);
            for (int x = 0; x < Columns; x++)
            {
                for (int z = 0; z < Rows; z++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!HasFloor(grid, level, cell))
                        continue;

                    int room = RoomAt(level, cell);
                    Vector3 center = Point(level, cell);
                    Material floor = Mat(room >= 0 ? "DarkFloor" : level == 0 ? "Lower" : "Steel");
                    Box(room >= 0 ? "Sàn phòng tối" : "Sàn hành lang", levelRoot, center - Vector3.up * 0.25f,
                        new Vector3(Cell, 0.5f, Cell), floor);
                    if (room < 0)
                        Box("Trần hành lang", levelRoot, center + Vector3.up * 6.8f,
                            new Vector3(Cell, .4f, Cell), Mat("Wall"));
                    BuildEdges(grid, level, cell, room, levelRoot);

                    if (room < 0 && ShouldPlaceLamp(grid, level, cell))
                        BuildLamp(center, levelRoot, false, circuit, fixtures);
                }
            }
            BuildFloorSigns(grid, level, levelRoot);
        }

        for (int i = 0; i < RoomPlans.Length; i++)
            rooms[i] = BuildDarkRoom(i);

        foreach (RampPlan ramp in Ramps)
            BuildRamp(ramp);

        SealRampJoints();
        BuildManualLamps(circuit,fixtures);
        BuildObjectives(circuit, fixtures);
        BuildWater();
        circuitLights = circuit.ToArray();
        circuitFixtures = fixtures.ToArray();
        var emergency = new List<Light>();
        foreach(var lamp in generatedRoot.GetComponentsInChildren<Light>(true))
            if(lamp.type==LightType.Spot&&!circuit.Contains(lamp)) emergency.Add(lamp);
        emergencyLights=emergency.ToArray();
        BuildSpawnPoints();
        return true;
    }

    private void BuildEdges(bool[,,] grid, int level, Vector2Int cell, int room, Transform parent)
    {
        foreach (Vector2Int direction in Directions)
        {
            Vector2Int neighbor = cell + direction;
            if (IsRampOpening(level, cell, direction))
                continue;

            bool hasNeighbor = HasFloor(grid, level, neighbor);
            if (hasNeighbor)
            {
                int adjacentRoom = RoomAt(level, neighbor);
                if (room == adjacentRoom)
                    continue;
                int roomIndex = room >= 0 ? room : adjacentRoom;
                Vector2Int outside = room >= 0 ? neighbor : cell;
                if (RoomPlans[roomIndex].entrance == outside || room < 0)
                    continue;
            }

            const float height = 6.6f;
            Vector3 edge = Point(level, cell) + new Vector3(direction.x, 0f, -direction.y) * (Cell * .5f);
            Vector3 size = direction.x != 0 ? new Vector3(.3f, height, Cell+.3f) : new Vector3(Cell+.3f, height, .3f);
            Box("Vách kín", parent, edge + Vector3.up * height * .5f, size, Mat(room >= 0 ? "Dark" : "Wall"));
        }
    }

    private DarkRoom BuildDarkRoom(int index)
    {
        RoomPlan plan = RoomPlans[index];
        Vector3 center = (Point(plan.level, plan.area.min) +
            Point(plan.level, plan.area.max - Vector2Int.one)) * 0.5f;
        Transform root = Marker($"Phòng tối {index + 1:00} - {plan.name}", generatedRoot, center);

        var volume = root.gameObject.AddComponent<BoxCollider>();
        volume.isTrigger = true;
        volume.center = Vector3.up * 2.5f;
        volume.size = new Vector3(plan.area.width * Cell, 5f, plan.area.height * Cell);

        Box("Trần phòng tối", root, Vector3.up * 6.65f,
            new Vector3(plan.area.width * Cell, 0.45f, plan.area.height * Cell), Mat("Dark"));
        Vector3 entrance = Point(plan.level, plan.entrance);
        Vector3 towardRoom = Vector3.zero;
        foreach (var side in Directions)
        {
            if (RoomAt(plan.level, plan.entrance + side) != index) continue;
            towardRoom = new Vector3(side.x, 0f, -side.y);
            break;
        }
        if (towardRoom == Vector3.zero) towardRoom = Vector3.ProjectOnPlane(center - entrance, Vector3.up).normalized;
        var header = Marker($"Biển phòng {index + 1:00}", generatedRoot,
            entrance + towardRoom * (Cell * .5f - .65f) + Vector3.up * 5.42f);
        header.localRotation = Quaternion.LookRotation(towardRoom, Vector3.up);
        Box("Viền biển", header, Vector3.zero, new Vector3(12.8f, 1.08f, .25f), Mat("Rail"), false);
        Box("Mặt biển", header, new Vector3(0f, 0f, -.15f), new Vector3(12.25f, .86f, .10f), Mat("Dark"), false);
        var title = Label(header, new Vector3(0f, 0f, -.22f), $"PHÒNG {index + 1:00}  ·  {plan.name.ToUpperInvariant()}", Vector3.forward);
        title.characterSize = .10f;
        title.fontStyle = FontStyle.Bold;
        title.color = new Color32(228, 250, 242, 255);

        // Hai vách lệch nhau cắt góc nhìn vào chỗ giấu chìa, vẫn có lối vòng hai bên.
        Vector3 cross = Vector3.Cross(Vector3.up, towardRoom);
        bool entranceNorthSouth = Mathf.Abs(towardRoom.z) > Mathf.Abs(towardRoom.x);
        Vector3 screen = entranceNorthSouth ? new Vector3(15f, 3.8f, 0.45f) : new Vector3(0.45f, 3.8f, 15f);
        float flip = index % 2 == 0 ? 1f : -1f;
        Box("Vách che gần cửa", root, -towardRoom * 7f + cross * (flip * 7f) + Vector3.up * 1.9f, screen, Mat("Dark"));
        Box("Vách che phía trong", root, towardRoom * 8f - cross * (flip * 7f) + Vector3.up * 1.9f, screen, Mat("Dark"));

        float halfDepth = (entranceNorthSouth ? volume.size.z : volume.size.x) * .5f;
        float halfWidth = (entranceNorthSouth ? volume.size.x : volume.size.z) * .5f;
        var rearSpawns = new Transform[8];
        for (int i = 0; i < rearSpawns.Length; i++)
        {
            // Two staggered rows at the back, clear of the middle baffles.
            float depth = halfDepth - 4.5f - (i / 4) * 4.8f;
            float lane = (i % 4 - 1.5f) * Mathf.Min(7f, (halfWidth - 3f) / 2f);
            rearSpawns[i] = Marker($"Điểm quái cuối phòng {i + 1:00}", root, towardRoom * depth + cross * lane);
        }

        Vector3 key = Point(plan.level, plan.key) - center;
        return new DarkRoom
        {
            roomName = plan.name,
            floor = plan.level + 1,
            bounds = volume,
            keyPoint = Marker("Điểm chìa khóa", root, key),
            monsterA = rearSpawns[0],
            monsterB = rearSpawns[1],
            rearSpawns = rearSpawns
        };
    }

    private void BuildRamp(RampPlan ramp)
    {
        Vector3 high = Point(ramp.highLevel, ramp.high);
        Vector3 low = Point(ramp.highLevel - 1, ramp.low);
        Vector3 direction = Vector3.ProjectOnPlane(low - high, Vector3.up).normalized;
        Vector3 start = high + direction * (Cell * 0.5f - 0.05f);
        Vector3 end = low - direction * (Cell * 0.5f - 0.05f);
        Vector3 run = end - start;
        Transform root = Marker($"Dốc {ramp.highLevel + 1} → {ramp.highLevel}", generatedRoot, (start + end) * 0.5f);
        root.localRotation = Quaternion.LookRotation(run.normalized, Vector3.up);
        // Bậc ngang cao tối đa 18 cm, đủ thấp để CharacterController bước lên.
        var steps = Marker($"Bậc thang {ramp.highLevel + 1} → {ramp.highLevel}", generatedRoot, start);
        steps.localRotation = Quaternion.LookRotation(direction, Vector3.up);
        float length = Vector3.ProjectOnPlane(run, Vector3.up).magnitude;
        int count = Mathf.CeilToInt((start.y - end.y) / .18f);
        float tread = length / count;
        float rise = (start.y - end.y) / count;
        for (int i = 0; i < count; i++)
        {
            float top = -i * rise;
            Box($"Bậc {i + 1:000}", steps, new Vector3(0f, top - .15f, (i + .5f) * tread),
                new Vector3(Cell, .30f, tread + .012f), Mat("Rail"));
        }
        const float clearance = 6.6f;
        float roof = clearance * Vector3.Dot(root.up, generatedRoot.up);
        for (int side = -1; side <= 1; side += 2)
            Box("Vách dốc", root, new Vector3(side * (Cell * .5f - .12f), roof * .5f, 0f),
                new Vector3(.3f, roof+.15f, run.magnitude+.4f), Mat("Wall"));
        Box("Trần dốc", root, Vector3.up * (roof + .15f),
            new Vector3(Cell, .4f, run.magnitude+.4f), Mat("Wall"));
    }

#if UNITY_EDITOR
    public void RefreshRampShell()
    {
        if (generatedRoot != null) SealRampJoints();
    }
#endif

    private void SealRampJoints()
    {
        foreach (var ramp in Ramps)
        {
            var shell = generatedRoot.Find($"Dốc {ramp.highLevel + 1} → {ramp.highLevel}");
            if (shell == null) continue;

            Vector3 run = Point(ramp.highLevel - 1, ramp.low) - Point(ramp.highLevel, ramp.high);
            run -= Vector3.ProjectOnPlane(run, Vector3.up).normalized * (Cell - .1f);
            float roof = 6.6f * Vector3.Dot(shell.up, generatedRoot.up);
            foreach (Transform part in shell)
            {
                Vector3 scale = part.localScale;
                Vector3 position = part.localPosition;
                if (part.name == "Vách dốc")
                {
                    position.y = roof * .5f - .18f;
                    scale.y = roof + .53f;
                }
                else if (part.name == "Trần dốc")
                {
                    scale.x = Cell + .3f;
                }
                else continue;

                scale.z = run.magnitude + .9f;
#if UNITY_EDITOR
                if (!Application.isPlaying && (position != part.localPosition || scale != part.localScale))
                    UnityEditor.Undo.RecordObject(part, "Bịt khe đường dốc Map003");
#endif
                part.localPosition = position;
                part.localScale = scale;
            }
        }
    }

    private void BuildSpawnPoints()
    {
        Transform root = Marker("Điểm xuất hiện chung", generatedRoot, Point(2, new Vector2Int(6, 15)));
        spawnPoints = new Transform[4];
        // Một điểm chung, lệch nửa mét để các capsule không chồng lên nhau.
        for (int i = 0; i < spawnPoints.Length; i++)
            spawnPoints[i] = Marker($"Người chơi {i + 1}", root,
                new Vector3(i % 2 == 0 ? -0.55f : 0.55f, 0.07f, i < 2 ? -0.55f : 0.55f));
    }

    private static Renderer Box(string label, Transform parent, Vector3 position, Vector3 size, Material material,
        bool solid = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = label;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        go.GetComponent<Collider>().enabled = solid;
        return renderer;
    }

    private static Transform Marker(string label, Transform parent, Vector3 position)
    {
        var point = new GameObject(label).transform;
        point.SetParent(parent, false);
        point.localPosition = position;
        return point;
    }

    private static TextMesh Label(Transform parent, Vector3 position, string value, Vector3 forward)
    {
        Transform point = Marker(value, parent, position);
        point.localRotation = Quaternion.LookRotation(forward, Vector3.up);
        TextMesh text = point.gameObject.AddComponent<TextMesh>();
        text.text = value;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 80;
        text.characterSize = 0.12f;
        text.color = new Color32(226, 213, 182, 255);
        return text;
    }

    private static Material Mat(string name) => Resources.Load<Material>("Map003/" + name);

}
