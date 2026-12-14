using UnityEngine;

public partial class Map003
{
    private const int Columns = 28;
    private const int Rows = 22;
    private const int Levels = 3;
    private const float Cell = 16f;
    private const float LevelStep = 17f;

    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down
    };

    // X đếm từ tây sang đông, Z đếm từ bắc xuống nam. Tầng 0 ở đáy.
    private struct RoomPlan
    {
        public string name;
        public int level;
        public RectInt area;
        public Vector2Int entrance;
        public Vector2Int key;
        public RoomPlan(string name, int level, int x, int z, int entryX, int entryZ, int keyX, int keyZ)
        {
            this.name = name;
            this.level = level;
            entrance = new Vector2Int(entryX, entryZ);
            Vector2Int towardEntrance = entrance - new Vector2Int(x + 1, z + 1);
            // Mở rộng phòng theo hướng sâu hơn, giữ nguyên cửa vào cũ.
            Vector2Int deeper = Mathf.Abs(towardEntrance.x) > Mathf.Abs(towardEntrance.y)
                ? new Vector2Int(-System.Math.Sign(towardEntrance.x), 0)
                : new Vector2Int(0, -System.Math.Sign(towardEntrance.y));
            area = new RectInt(x + Mathf.Min(0, deeper.x), z + Mathf.Min(0, deeper.y),
                3 + Mathf.Abs(deeper.x), 3 + Mathf.Abs(deeper.y));
            key = new Vector2Int(keyX, keyZ) + deeper;
        }
    }

    private static readonly RoomPlan[] RoomPlans =
    {
        new RoomPlan("Van đỏ",       2,  8,  2,  9,  5, 10,  2),
        new RoomPlan("Lưới sắt",     2, 18,  2, 19,  5, 18,  2),
        new RoomPlan("Kho dây cáp",  2, 11, 17, 12, 16, 13, 19),
        new RoomPlan("Đồng hồ áp",   1,  2,  7,  5,  8,  2,  9),
        new RoomPlan("Kho lọc",      1, 23,  3, 24,  6, 25,  3),
        new RoomPlan("Ống xanh",     1, 17, 17, 18, 16, 17, 19),
        new RoomPlan("Bùn đặc",      0,  2, 16,  5, 17,  2, 18),
        new RoomPlan("Van một chiều",0, 12,  2, 13,  5, 12,  2),
        new RoomPlan("Ống vỡ",       0, 23, 11, 22, 12, 25, 13),
    };

    private struct RampPlan
    {
        public int highLevel;
        public Vector2Int high;
        public Vector2Int low;
        public RampPlan(int highLevel, int highX, int highZ, int lowX, int lowZ)
        {
            this.highLevel = highLevel;
            high = new Vector2Int(highX, highZ);
            low = new Vector2Int(lowX, lowZ);
        }
    }

    private static readonly RampPlan[] Ramps =
    {
        new RampPlan(2, 1, 11, 6, 11),
        new RampPlan(1, 26, 9, 21, 9),
    };

    [Header("Nhánh rẽ hành lang")]
    [SerializeField, Range(0,5)] private int extraRoutesPerFloor=5;

    private bool[,,] CreateFloorGrid()
    {
        var grid = new bool[Levels, Columns, Rows];
        for (int level = 0; level < Levels; level++)
        {
            Floor(grid, level, 6, 6, 21, 6);
            Floor(grid, level, 6, 15, 21, 15);
            Floor(grid, level, 6, 6, 6, 15);
            Floor(grid, level, 21, 6, 21, 15);
        }

        Floor(grid, 2, 6, 10, 21, 10); // Cầu sắt tầng trên.
        Floor(grid, 1, 6, 13, 21, 13);
        Floor(grid, 0, 6, 11, 21, 11);
        Floor(grid, 0, 9, 8, 9, 15); // Đường ống vòng ở tầng đáy.
        Floor(grid, 0, 9, 8, 21, 8);
        Floor(grid, 2, 1, 10, 6, 10);
        Floor(grid, 2, 1, 11, 1, 11);
        Floor(grid, 1, 21, 8, 26, 8);
        Floor(grid, 1, 26, 9, 26, 9);
        Floor(grid, 1, 21, 6, 24, 6);
        Floor(grid, 0, 6, 15, 6, 17);
        Floor(grid, 0, 21, 15, 26, 15); // Hành lang thoát, cửa chắn sau cột 22.

        AddBranchRoutes(grid);

        foreach (RoomPlan room in RoomPlans)
        {
            Floor(grid, room.level, room.area.xMin, room.area.yMin, room.area.xMax - 1, room.area.yMax - 1);
            Floor(grid, room.level, room.entrance.x, room.entrance.y, room.entrance.x, room.entrance.y);
        }
        return grid;
    }

    private static void Floor(bool[,,] grid, int level, int x1, int z1, int x2, int z2)
    {
        for (int x = x1; x <= x2; x++)
            for (int z = z1; z <= z2; z++)
                grid[level, x, z] = true;
    }

    private static bool HasFloor(bool[,,] grid, int level, Vector2Int cell) =>
        cell.x >= 0 && cell.x < Columns && cell.y >= 0 && cell.y < Rows &&
        grid[level, cell.x, cell.y];

    private static int RoomAt(int level, Vector2Int cell)
    {
        for (int i = 0; i < RoomPlans.Length; i++)
            if (RoomPlans[i].level == level && RoomPlans[i].area.Contains(cell))
                return i;
        return -1;
    }

    private static bool IsRampOpening(int level, Vector2Int cell, Vector2Int side)
    {
        foreach (RampPlan ramp in Ramps)
        {
            Vector2Int direction = new Vector2Int(System.Math.Sign(ramp.low.x - ramp.high.x),
                System.Math.Sign(ramp.low.y - ramp.high.y));
            if ((level == ramp.highLevel && cell == ramp.high && side == direction) ||
                (level == ramp.highLevel - 1 && cell == ramp.low && side == -direction))
                return true;
        }
        return false;
    }

    private static Vector3 Point(int level, Vector2Int cell) =>
        new Vector3((cell.x + 0.5f - Columns * 0.5f) * Cell, level * LevelStep,
            (Rows * 0.5f - cell.y - 0.5f) * Cell);
}
