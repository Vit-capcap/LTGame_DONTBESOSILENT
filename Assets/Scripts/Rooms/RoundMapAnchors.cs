using UnityEngine;

namespace PressurePump.Rooms
{
    [DisallowMultipleComponent]
    public sealed class RoundMapAnchors : MonoBehaviour
    {
        public Transform[] playerSpawns;
        public Transform[] itemSpawns;
        public Transform[] monsterSpawns;
        public Transform exit;
        public Transform switchPoint;
        public GameObject exitGate;
        [Tooltip("-1 dùng thời gian mặc định của map.")]
        public float pumpSeconds = -1;
        [Header("Tùy chỉnh map này")]
        public RoundContent.Creature[] monstersOverride;
        public RoundContent.Item[] itemsOverride;
    }
}
