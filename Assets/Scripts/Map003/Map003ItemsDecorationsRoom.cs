using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003ItemsDecorationsRoom : MonoBehaviour
{
    [Tooltip("Count là số lượng tổng cho các phòng, ưu tiên rải sát tường và sàn.")]
    public Map003Items.DecorationType[] items = System.Array.Empty<Map003Items.DecorationType>();
    public Map003Items.DecorationPlacement placement = new Map003Items.DecorationPlacement();
    public bool useDefaults;
}
