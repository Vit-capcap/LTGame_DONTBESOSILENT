using UnityEngine;

namespace PressurePump.Player
{
    [CreateAssetMenu(menuName = "Pressure Pump/Người chơi/Di chuyển và tầm nhìn")]
    public sealed class PlayerMovementCharaters : ScriptableObject
    {
        private static PlayerMovementCharaters current;
        internal static PlayerMovementCharaters Current =>
            current != null ? current : current = Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => current = null;

        private static PlayerMovementCharaters Load()
        {
            var asset = Resources.Load<PlayerMovementCharaters>(nameof(PlayerMovementCharaters));
            return asset != null ? asset : CreateInstance<PlayerMovementCharaters>();
        }

        [Header("Di chuyển · mét/giây")]
        [Min(.1f)] public float walkSpeed = 4.2f;
        [Min(.1f)] public float runSpeed = 8f;
        [Min(.1f)] public float backwardSpeed = 2.7f;
        [Min(.1f)] public float crouchSpeed = 1.9f;
        [Min(.1f)] public float crawlSpeed = 1f;
        [Tooltip("0.65 = còn 65% tốc độ khi lội nước.")]
        [Range(.05f, 1f)] public float waterMultiplier = .65f;
        [Header("Nhảy")]
        [Min(0f)] public float jumpHeight = 1.2f;
        [Min(.1f)] public float gravity = 19.6f;
        [Min(0f)] public float jumpCooldown = 1.5f;
        [Header("Góc nhìn và tư thế")]
        [Min(.01f)] public float mouseSensitivity = .14f;
        [Range(1.4f, 2.1f)] public float standHeight = 1.8f;
        [Range(.9f, 1.35f)] public float crouchHeight = 1.16f;
        [Range(.55f, .9f)] public float crawlHeight = .70f;

        [Header("Phím dùng chung cho ba map")]
        public KeyCode forward = KeyCode.W, backward = KeyCode.S, left = KeyCode.A, right = KeyCode.D;
        public KeyCode run = KeyCode.E, jump = KeyCode.Q, crawl = KeyCode.C, sit = KeyCode.X;
        public KeyCode interact = KeyCode.R, pickup = KeyCode.M, useItem = KeyCode.F, drop = KeyCode.N, stow = KeyCode.Z;

        // Giữ giá trị cũ để tương thích với kiểm tra AI Map003.
        [HideInInspector] public float litDistance = 100f;
        [HideInInspector] public float darkDistance = 25f;
        [HideInInspector] public float flashlightDistance = 150f;

        // Dữ liệu cũ được giữ cho các scene hoặc script chưa cập nhật.
        [HideInInspector, Min(0f)] public float litFadeStart = 90f;
        [HideInInspector, Min(1f)] public float litFadeEnd = 125f;

        [HideInInspector, Min(0f)] public float darkFadeStart = 25f;
        [HideInInspector, Min(1f)] public float darkFadeEnd = 50f;

        [HideInInspector, Min(0f)] public float flashlightFadeStart = 140f;
        [HideInInspector, Min(1f)] public float flashlightFadeEnd = 175f;

        internal float GroundSpeed(bool crawling, bool crouching, bool running) =>
            crawling ? crawlSpeed : crouching ? crouchSpeed : running ? runSpeed : walkSpeed;

        internal float GroundMultiplier(bool wading, bool wearingSlippers) =>
            (wading ? waterMultiplier : 1f) *
            (wearingSlippers ? PlayerItemActionsCharaters.Current.SlippersMultiplier : 1f);

        internal float PlayerViewDistance(bool mapLightsOn, bool flashlightOn)
        {
            float distance = flashlightOn ? flashlightDistance : mapLightsOn ? litDistance : darkDistance;
            float fallback = flashlightOn ? 150f : mapLightsOn ? 100f : 25f;
            return distance >= 1f && !float.IsInfinity(distance) ? distance : fallback;
        }

        internal Vector2 VisionFade(bool mapLightsOn, bool flashlightOn)
        {
            float start = flashlightOn ? flashlightFadeStart : mapLightsOn ? litFadeStart : darkFadeStart;
            float end = flashlightOn ? flashlightFadeEnd : mapLightsOn ? litFadeEnd : darkFadeEnd;
            start = Mathf.Max(0f, start);
            return new Vector2(start, Mathf.Max(Mathf.Max(1f, end), start + .01f));
        }

        internal float Distance(bool lit) => Mathf.Max(1f, lit ? litDistance : darkDistance);

        internal float DistanceWithTorch => Mathf.Max(1f,
            Mathf.Min(flashlightDistance, PlayerItemActionsCharaters.Current.flashlightRange));
    }
}
