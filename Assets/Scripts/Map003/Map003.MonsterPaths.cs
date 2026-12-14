using System;
using System.Collections.Generic;
using UnityEngine;

public partial class Map003
{
    private bool[,,] chaseGrid;
    private readonly RaycastHit[] chaseGroundHits = new RaycastHit[20];

    private bool FindMonsterStairs(Vector3 world, out RampPlan stairs, out Vector3 local)
    {
        local = generatedRoot.InverseTransformPoint(world);
        foreach (var ramp in Ramps)
        {
            Vector3 high = Point(ramp.highLevel, ramp.high);
            Vector3 low = Point(ramp.highLevel - 1, ramp.low);
            Vector3 axis = Vector3.ProjectOnPlane(low - high, Vector3.up);
            float t = Vector3.Dot(local - high, axis) / axis.sqrMagnitude;
            float edge = (Cell * .5f - .05f) / axis.magnitude;
            if (t < edge || t > 1f - edge) continue;
            Vector3 center = Vector3.Lerp(high, low, t);
            float slopeY = Mathf.Lerp(high.y, low.y, Mathf.InverseLerp(edge, 1f - edge, t));
            if (Vector3.ProjectOnPlane(local - center, Vector3.up).sqrMagnitude > Cell * Cell * .25f ||
                Mathf.Abs(local.y - slopeY) > .65f) continue;
            stairs = ramp;
            return true;
        }
        stairs = default;
        return false;
    }

    internal bool OnMonsterStairs(Vector3 world) => FindMonsterStairs(world, out _, out _);

    internal bool ShareMonsterStairs(Vector3 from, Vector3 to) =>
        FindMonsterStairs(from, out var start, out _) &&
        FindMonsterStairs(to, out var end, out _) && start.highLevel == end.highLevel;

    internal bool IsMonsterStepCollider(Collider collider) => collider != null &&
        collider.transform.IsChildOf(generatedRoot) &&
        collider.name.StartsWith("Bậc ", System.StringComparison.Ordinal);

    private Vector3Int ChaseCell(Vector3 world)
    {
        var local = generatedRoot.InverseTransformPoint(world);
        int desiredLevel = Mathf.Clamp(Mathf.RoundToInt(local.y / LevelStep), 0, Levels - 1);
        int x = Mathf.FloorToInt(local.x / Cell + Columns * .5f);
        int z = Mathf.FloorToInt(Rows * .5f - local.z / Cell);
        if (HasFloor(chaseGrid, desiredLevel, new Vector2Int(x, z))) return new Vector3Int(x, z, desiredLevel);

        Vector3Int best = default;
        float distance = float.PositiveInfinity;
        // On stairs, compare both landings as well as cells on the closest floor.
        foreach (var ramp in Ramps)
        {
            Consider(ramp.high.x, ramp.high.y, ramp.highLevel);
            Consider(ramp.low.x, ramp.low.y, ramp.highLevel - 1);
        }
        for (int ix = 0; ix < Columns; ix++)
        for (int iz = 0; iz < Rows; iz++)
            if (chaseGrid[desiredLevel, ix, iz]) Consider(ix, iz, desiredLevel);
        return best;

        void Consider(int ix, int iz, int level)
        {
            float score = (Point(level, new Vector2Int(ix, iz)) - local).sqrMagnitude;
            if (score >= distance) return;
            distance = score;
            best = new Vector3Int(ix, iz, level);
        }
    }

    internal Vector3[] FindMonsterRoute(Vector3 from, Vector3 destination,
        Func<Vector3, Vector3, bool> canTravel = null)
    {
        chaseGrid ??= CreateFloorGrid();
        var start = ChaseCell(from);
        var goal = ChaseCell(destination);
        bool startsOnStairs = FindMonsterStairs(from, out var stairs, out _);
        if (startsOnStairs && FindMonsterStairs(destination, out var destinationStairs, out _) &&
            stairs.highLevel == destinationStairs.highLevel)
            return new[] { destination };
        if (startsOnStairs)
        {
            bool climb = goal.z >= stairs.highLevel;
            Vector2Int landing = climb ? stairs.high : stairs.low;
            start = new Vector3Int(landing.x, landing.y, climb ? stairs.highLevel : stairs.highLevel - 1);
        }
        var queue = new SortedSet<(float score, int order, Vector3Int cell)>(
            Comparer<(float score, int order, Vector3Int cell)>.Create((left, right) =>
                left.score == right.score ? left.order.CompareTo(right.order) : left.score.CompareTo(right.score)));
        var previous = new Dictionary<Vector3Int, Vector3Int> { [start] = start };
        var costs = new Dictionary<Vector3Int, float> { [start] = 0f };
        var visited = new HashSet<Vector3Int>();
        Vector3 goalPoint = World(goal);
        int order = 0;
        queue.Add((Vector3.Distance(World(start), goalPoint), order++, start));
        var best = start;
        float bestDistance = (World(start) - destination).sqrMagnitude;
        while (queue.Count > 0)
        {
            var nextNode = queue.Min;
            queue.Remove(nextNode);
            var current = nextNode.cell;
            if (!visited.Add(current)) continue;
            float distance = (World(current) - destination).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = current; }
            if (current == goal) { best = current; break; }

            var cell = new Vector2Int(current.x, current.y);
            foreach (var direction in Directions)
            {
                var neighbor = cell + direction;
                if (!HasFloor(chaseGrid, current.z, neighbor) || IsRampOpening(current.z, cell, direction)) continue;
                int room = RoomAt(current.z, cell);
                int otherRoom = RoomAt(current.z, neighbor);
                if (room != otherRoom)
                {
                    if (room >= 0 && RoomPlans[room].entrance != neighbor) continue;
                    if (otherRoom >= 0 && RoomPlans[otherRoom].entrance != cell) continue;
                }
                if (!ExitOpen && IsGateEdge(current.z, cell, neighbor)) continue;
                var next = new Vector3Int(neighbor.x, neighbor.y, current.z);
                if (visited.Contains(next) || canTravel != null && !canTravel(World(current), World(next))) continue;
                Add(current, next);
            }
            foreach (var ramp in Ramps)
            {
                if (current.z == ramp.highLevel && cell == ramp.high)
                    Add(current, new Vector3Int(ramp.low.x, ramp.low.y, ramp.highLevel - 1));
                else if (current.z == ramp.highLevel - 1 && cell == ramp.low)
                    Add(current, new Vector3Int(ramp.high.x, ramp.high.y, ramp.highLevel));
            }
        }
        var path = new List<Vector3>();
        for (var current = best; current != start; current = previous[current]) path.Add(World(current));
        path.Reverse();
        if (startsOnStairs || path.Count > 0 && canTravel != null &&
            !canTravel(from, path[0]) && canTravel(from, World(start)))
            path.Insert(0, World(start));
        if (best == goal && (canTravel == null || canTravel(World(best), destination))) path.Add(destination);
        return path.ToArray();

        Vector3 World(Vector3Int cell) => generatedRoot.TransformPoint(Point(cell.z, new Vector2Int(cell.x, cell.y)));
        void Add(Vector3Int current, Vector3Int next)
        {
            if (visited.Contains(next)) return;
            Vector3 point = World(next);
            float distance = costs[current] + Vector3.Distance(World(current), point);
            if (costs.TryGetValue(next, out float known) && known <= distance) return;
            costs[next] = distance;
            previous[next] = current;
            queue.Add((distance + Vector3.Distance(point, goalPoint), order++, next));
        }
    }

    internal bool TryGetChaseGround(Vector3 probe, out float floorY)
    {
        floorY = 0f;
        float shortest = float.PositiveInfinity;
        int count = Physics.RaycastNonAlloc(probe + Vector3.up * .26f, Vector3.down, chaseGroundHits,
            .64f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = chaseGroundHits[i];
            if (hit.distance >= shortest || hit.collider == null || !hit.collider.transform.IsChildOf(generatedRoot)) continue;
            string label = hit.collider.name;
            if (label != "Sàn hành lang" && label != "Sàn phòng tối" &&
                !IsMonsterStepCollider(hit.collider)) continue;
            float rise = hit.point.y - probe.y;
            if (rise > .24f || rise < -.32f) continue;
            floorY = hit.point.y;
            shortest = hit.distance;
        }
        return !float.IsPositiveInfinity(shortest);
    }

    private static bool IsGateEdge(int level, Vector2Int a, Vector2Int b) =>
        level == 0 && a.y == 15 && b.y == 15 && Mathf.Min(a.x, b.x) == 22 && Mathf.Max(a.x, b.x) == 23;
}
