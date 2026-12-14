using UnityEngine;

namespace PressurePump.Player
{
    [CreateAssetMenu(menuName = "Pressure Pump/Người chơi/Tầm nhìn phòng tối Map003")]
    public sealed class Map003DarkRoomVisionCharaters : ScriptableObject
    {
        public const int Range = 25;

        [SerializeField, Tooltip("Màu phòng và màu nền ở mốc 25 m, dùng khi có điện lẫn mất điện.")]
        private Color roomColor = new Color32(0x0E, 0x12, 0x1A, 255);

        [SerializeField, HideInInspector]
        private int[] alphaPercentByMeter =
        {
            0, 4, 8, 12, 16, 20, 24, 28, 32, 36,
            40, 44, 48, 52, 56, 60, 64, 68, 72, 76,
            80, 84, 88, 92, 96, 100
        };

        internal Color RoomColor => roomColor;

        internal void CopyMeterOpacity(float[] destination)
        {
            destination[0] = 0f;
            for (int meter = 1; meter < Range; meter++)
            {
                int percent = alphaPercentByMeter != null && meter < alphaPercentByMeter.Length
                    ? alphaPercentByMeter[meter] : meter * 100 / Range;
                destination[meter] = Mathf.Clamp(percent, 0, 100) / 100f;
            }
            destination[Range] = 1f;
        }

        private static Map003DarkRoomVisionCharaters current;

        internal static Map003DarkRoomVisionCharaters Current
        {
            get
            {
                if (current != null) return current;
                var asset = Resources.Load<Map003DarkRoomVisionCharaters>(nameof(Map003DarkRoomVisionCharaters));
                return current = asset != null ? asset : CreateInstance<Map003DarkRoomVisionCharaters>();
            }
        }
    }
}
