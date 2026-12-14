using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003ItemsDecorationsLobby : MonoBehaviour
{
    [Tooltip("Count là số lượng tổng trong các hành lang.")]
    public Map003Items.DecorationType[] items = System.Array.Empty<Map003Items.DecorationType>();
    public Map003Items.DecorationPlacement placement = new Map003Items.DecorationPlacement();
    public bool useDefaults;
}
