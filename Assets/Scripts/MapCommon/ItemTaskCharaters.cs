using UnityEngine;

namespace PressurePump.Items
{
    public sealed class ItemTaskCharaters : ScriptableObject
    {
        public enum SpawnMode { UseMapDefaults, Enabled, Disabled }
        [Tooltip("Chế độ sinh vật phẩm nhiệm vụ phụ của cả ba map.")]
        public SpawnMode spawnMode;
        public SharedItemDefinition[] items;
    }
}
