using UnityEngine;

namespace PressurePump.Player
{
    [CreateAssetMenu(menuName = "Pressure Pump/Người chơi/Chức năng vật phẩm")]
    public sealed class PlayerItemActionsCharaters : ScriptableObject
    {
        private static PlayerItemActionsCharaters current;
        internal static PlayerItemActionsCharaters Current =>
            current != null ? current : current = Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCurrent() => current = null;

        private static PlayerItemActionsCharaters Load()
        {
#if UNITY_EDITOR
            const string fileName = "PlayerItemActionsCharaters.asset";
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerItemActionsCharaters>("Assets/Characters/" + fileName);
            if (source == null)
                source = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerItemActionsCharaters>("Assets/Characters/Resources/" + fileName);
            if (source != null) return source;
#endif
            var link = Resources.Load<PlayerOpticsCatalogLink>(nameof(PlayerOpticsCatalogLink));
            if (link != null && link.itemActions != null) return link.itemActions;
            var asset = Resources.Load<PlayerItemActionsCharaters>(nameof(PlayerItemActionsCharaters));
            return asset != null ? asset : CreateInstance<PlayerItemActionsCharaters>();
        }

        [Header("Đèn pin")]
        [Min(1f)] public float flashlightRange = 150f;
        [Range(5f, 150f)] public float flashlightAngle = 58f;
        [Min(0f)] public float flashlightPower = 6f;
        [ColorUsage(false)] public Color flashlightColor = new Color(.77f, .88f, 1f);

        [Header("Bản đồ · trạng thái người chơi")]
        public Color normalColor = Color.white;
        public Color targetedColor = new Color(1f, .16f, .17f);
        public Color downColor = new Color(1f, .65f, .18f);

        [Header("Điện thoại · nhắn tin trong phòng")]
        public bool allowPhoneChat = true;

        [Header("Dép")]
        [Min(0f)] public float slippersSpeedPercent = 35f;
        internal float SlippersMultiplier => 1f + Mathf.Max(0f, slippersSpeedPercent) / 100f;

        private const float MaxStoneDistance = 40f;
        private const float ThrowLandingTolerance = .5f;

        [Header("Đá ném")]
        [Tooltip("Tầm ném tối đa 40 m. Vật cản có thể làm đá rơi gần hơn.")]
        [Range(1f, MaxStoneDistance)] public float stoneDistance = 12f;
        [Min(0f)] public float stoneArcHeight = .8f;
        internal float ThrowRange => Mathf.Clamp(stoneDistance, 1f, MaxStoneDistance);
        internal float ThrowLandingLimit => ThrowRange + ThrowLandingTolerance;
        internal Vector3 ThrowPosition(Vector3 from, Vector3 to, float t) =>
            Vector3.Lerp(from, to, t) + Vector3.up * (4f * t * (1f - t) * Mathf.Max(0f, stoneArcHeight));

        [Header("Gậy")]
        [Range(1f, 3f)] public float stickReach = 2.2f;
        [Min(.24f)] public float stickCooldown = .35f;
        internal float StrikeRange => Mathf.Clamp(stickReach, 1f, 3f);
        internal float StrikeCooldown => Mathf.Max(.24f, stickCooldown);

        internal void ApplyFlashlight(Light light)
        {
            light.type = LightType.Spot;
            light.color = flashlightColor;
            light.range = PlayerVisionCharaters.Current.Range(PlayerVisionCharaters.Profile.Flashlight);
            light.intensity = Mathf.Max(0f, flashlightPower);
            light.spotAngle = Mathf.Clamp(flashlightAngle, 5f, 150f);
            light.shadows = LightShadows.None;
        }
    }
}
