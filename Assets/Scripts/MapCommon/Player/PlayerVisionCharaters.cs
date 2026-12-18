using UnityEngine;

namespace PressurePump.Player
{
    [CreateAssetMenu(menuName = "Pressure Pump/Người chơi/Giới hạn tầm nhìn")]
    public sealed class PlayerVisionCharaters : ScriptableObject, ISerializationCallbackReceiver
    {
        internal enum Profile { Lit, Dark, Flashlight }

        private const float LitDefault = 160f;
        private const float DarkDefault = 60f;
        private const float TorchDefault = 220f;
        private static readonly Color FadeColor = new Color32(0x0E, 0x12, 0x1A, 255);

        [SerializeField, HideInInspector] private int presetRevision;

        [InspectorName("Màu nền ngoài tầm nhìn")]
        public Color endColor = FadeColor;
        [Header("Đèn map bật")]
        [Min(1f)] public float litRange = LitDefault;
        [Header("Đèn map tắt")]
        [Min(1f)] public float darkRange = DarkDefault;
        [Header("Trong nón đèn pin")]
        [Min(1f)] public float flashlightRange = TorchDefault;

        internal float Range(Profile profile)
        {
            float value = profile == Profile.Flashlight ? flashlightRange : profile == Profile.Lit ? litRange : darkRange;
            if (value >= 1f && !float.IsInfinity(value)) return value;
            return profile == Profile.Flashlight ? TorchDefault : profile == Profile.Lit ? LitDefault : DarkDefault;
        }

        public void OnBeforeSerialize() { }

        public void OnAfterDeserialize()
        {
            if (presetRevision >= 1) return;
            litRange = LitDefault;
            darkRange = DarkDefault;
            flashlightRange = TorchDefault;
            endColor = FadeColor;
            presetRevision = 1;
        }

        private static PlayerVisionCharaters shared;
        private static PlayerVisionCharaters defaults;
        private static bool resolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCurrent()
        {
            resolved = false;
            shared = null;
        }

        internal static PlayerVisionCharaters Current => Resolve(null);

        internal static PlayerVisionCharaters Resolve(PlayerVisionCharaters sceneFallback)
        {
            if (!resolved)
            {
                shared = LoadShared();
                resolved = true;
            }

            if (shared != null) return shared;
            if (sceneFallback != null) return sceneFallback;
            if (defaults == null) defaults = CreateInstance<PlayerVisionCharaters>();
            return defaults;
        }

        private static PlayerVisionCharaters LoadShared()
        {
#if UNITY_EDITOR
            const string fileName = "PlayerVisionCharaters.asset";
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerVisionCharaters>("Assets/Characters/" + fileName);
            if (source == null)
                source = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerVisionCharaters>("Assets/Characters/Resources/" + fileName);
            if (source != null) return source;
#endif
            var link = Resources.Load<PlayerOpticsCatalogLink>(nameof(PlayerOpticsCatalogLink));
            return link != null && link.vision != null ? link.vision : Resources.Load<PlayerVisionCharaters>(nameof(PlayerVisionCharaters));
        }
    }
}
