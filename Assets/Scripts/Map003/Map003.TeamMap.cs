using UnityEngine;

public partial class Map003
{
    internal Texture2D[] BuildTeamMap()
    {
        var grid = CreateFloorGrid();
        var textures = new Texture2D[Levels];
        for (int level = 0; level < Levels; level++)
        {
            var texture = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Columns * Rows];
            for (int z = 0; z < Rows; z++)
            for (int x = 0; x < Columns; x++)
            {
                var cell = new Vector2Int(x, z);
                pixels[(Rows - z - 1) * Columns + x] = !HasFloor(grid, level, cell)
                    ? new Color32(14, 24, 30, 255)
                    : RoomAt(level, cell) >= 0 ? new Color32(49, 73, 83, 255) : new Color32(83, 116, 123, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            textures[level] = texture;
        }
        return textures;
    }

    internal int LocateOnTeamMap(Vector3 world, out Vector2 uv)
    {
        Vector3 point = generatedRoot != null ? generatedRoot.InverseTransformPoint(world) : transform.InverseTransformPoint(world);
        uv = new Vector2(Mathf.Clamp01(point.x / (Cell * Columns) + .5f),
            Mathf.Clamp01(.5f - point.z / (Cell * Rows)));
        return Mathf.Clamp(Mathf.RoundToInt(point.y / LevelStep), 0, Levels - 1);
    }
}
