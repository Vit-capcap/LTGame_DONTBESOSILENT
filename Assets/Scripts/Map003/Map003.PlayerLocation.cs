using System.Collections.Generic;
using UnityEngine;

public partial class Map003
{
    private static readonly Vector2Int[] FloorSignCorners =
    {
        new Vector2Int(6, 6), new Vector2Int(21, 6),
        new Vector2Int(6, 15), new Vector2Int(21, 15)
    };

    internal string DescribePlayerLocation(Vector3 world)
    {
        if (generatedRoot == null) return "Đang xác định vị trí";
        Vector3 local = generatedRoot.InverseTransformPoint(world);
        foreach (var ramp in Ramps)
        {
            Vector3 upper = Point(ramp.highLevel, ramp.high);
            Vector3 lower = Point(ramp.highLevel - 1, ramp.low);
            Vector3 flat = Vector3.ProjectOnPlane(lower - upper, Vector3.up);
            Vector3 relative = Vector3.ProjectOnPlane(local - upper, Vector3.up);
            float along = Vector3.Dot(relative, flat) / flat.sqrMagnitude;
            float edge = (Cell * .5f - .05f) / flat.magnitude;
            if (along < edge || along > 1f - edge) continue;
            Vector3 center = upper + flat * along;
            if (Vector3.ProjectOnPlane(local - center, Vector3.up).sqrMagnitude > Cell * Cell * .25f) continue;
            float descent = Mathf.InverseLerp(edge, 1f - edge, along);
            if (Mathf.Abs(local.y - Mathf.Lerp(upper.y, lower.y, descent)) > 3f) continue;

            int nearest = descent < .5f ? ramp.highLevel + 1 : ramp.highLevel;
            return $"TẦNG {nearest}  ·  Cầu thang {ramp.highLevel} ↔ {ramp.highLevel + 1}";
        }

        int level = Mathf.Clamp(Mathf.RoundToInt(local.y / LevelStep), 0, Levels - 1);
        if (rooms != null)
            for (int i = 0; i < rooms.Length; i++)
            {
                var room = rooms[i];
                if (room == null || room.floor != level + 1 || !room.Contains(world)) continue;
                return $"TẦNG {level + 1}  ·  PHÒNG {i + 1:00} · {room.roomName}";
            }

        return $"TẦNG {level + 1}  ·  Hành lang";
    }

    private void BuildFloorSigns(bool[,,] grid, int level, Transform parent)
    {
        var cells = new HashSet<Vector2Int>(FloorSignCorners);
        foreach (var ramp in Ramps)
        {
            if (ramp.highLevel == level) cells.Add(ramp.high);
            if (ramp.highLevel - 1 == level) cells.Add(ramp.low);
        }

        var group = Marker($"Biển chỉ tầng {level + 1}", parent, Vector3.zero);
        var used = new HashSet<Vector2Int>();
        foreach (var target in cells)
        {
            Vector2Int bestCell = default, bestSide = default;
            int bestDistance = int.MaxValue;
            for (int x = target.x - 3; x <= target.x + 3; x++)
            for (int y = target.y - 3; y <= target.y + 3; y++)
            {
                var cell = new Vector2Int(x, y);
                int distance = Mathf.Abs(x - target.x) + Mathf.Abs(y - target.y);
                if (distance >= bestDistance || used.Contains(cell) ||
                    !HasFloor(grid, level, cell) || RoomAt(level, cell) >= 0) continue;

                foreach (var side in Directions)
                {
                    var neighbor = cell + side;
                    if (IsRampOpening(level, cell, side)) continue;
                    if (HasFloor(grid, level, neighbor))
                    {
                        int room = RoomAt(level, neighbor);
                        if (room < 0 || RoomPlans[room].entrance == cell ||
                            IsRampOpening(level, neighbor, -side)) continue;
                    }
                    bestCell = cell;
                    bestSide = side;
                    bestDistance = distance;
                    break;
                }
            }

            if (bestDistance == int.MaxValue) continue;
            used.Add(bestCell);
            Vector3 outward = new Vector3(bestSide.x, 0f, -bestSide.y);
            // Inner wall face is 0.15 m in from the cell boundary.
            Vector3 center = Point(level, bestCell) + Vector3.up * 4.9f +
                outward * (Cell * .5f - .15f - .065f);
            var sign = Marker($"Tầng {level + 1}", group, center);
            sign.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            Box("Khung biển tầng", sign, Vector3.zero, new Vector3(5.7f, .86f, .12f), Mat("Rail"), false);
            Box("Mặt biển tầng", sign, Vector3.back * .065f, new Vector3(5.4f, .69f, .02f), Mat("Dark"), false);
            var text = Label(sign, Vector3.back * .082f, $"TẦNG {level + 1}", Vector3.forward);
            text.characterSize = .10f;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color32(230, 253, 246, 255);
        }
    }
}
