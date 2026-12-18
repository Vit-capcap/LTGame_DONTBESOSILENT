using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PressurePump.Player
{
    internal static class SharedPlayerInput
    {
        public static bool Held(KeyCode key) => Key(key,false);
        public static bool Down(KeyCode key) => Key(key,true);

        internal static PlayerMovementCharaters Bindings => PlayerMovementCharaters.Current;

#if ENABLE_INPUT_SYSTEM
        private static bool TryInputKey(KeyCode code, out Key key)
        {
            var name = code switch
            {
                KeyCode.LeftControl => "LeftCtrl",
                KeyCode.RightControl => "RightCtrl",
                KeyCode.Return => "Enter",
                _ => code.ToString()
            };
            return System.Enum.TryParse(name, out key) && key != UnityEngine.InputSystem.Key.None;
        }
#endif

        private static bool Key(KeyCode code,bool pressed)
        {
            if (code == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null || !TryInputKey(code, out var key)) return false;
            var button=keyboard[key];
            return pressed?button.wasPressedThisFrame:button.isPressed;
#else
            return pressed?Input.GetKeyDown(code):Input.GetKey(code);
#endif
        }

        internal static string Caption(KeyCode code)
        {
            if (code == KeyCode.None) return "—";
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && TryInputKey(code, out var key))
            {
                string name = Keyboard.current[key].displayName;
                if (!string.IsNullOrEmpty(name)) return name;
            }
#endif
            return code.ToString();
        }

        internal static (string left, string right)[] GameplayRows()
        {
            var keys = Bindings;
            return new[]
            {
                ($"{Caption(keys.forward)}/{Caption(keys.backward)} - Đi tới / đi lùi chậm",
                    $"{Caption(keys.left)}/{Caption(keys.right)} - Sang trái / phải"),
                ($"{Caption(keys.crawl)} - Bò / đứng", $"{Caption(keys.sit)} - Ngồi / đứng"),
                ($"{Caption(keys.run)} - Chạy nhanh", $"{Caption(keys.jump)} - Nhảy"),
                ($"{Caption(keys.pickup)} - Nhặt vật phẩm", $"{Caption(keys.drop)} - Bỏ vật phẩm"),
                ($"{Caption(keys.useItem)} - Dùng món đang cầm", $"{Caption(keys.interact)} - Lắp chìa vào trạm"),
                ($"{Caption(keys.stow)} - Cất món vào túi", "")
            };
        }

        public static bool Aim
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current?.rightButton.isPressed==true;
#else
                return Input.GetMouseButton(1);
#endif
            }
        }
        public static Vector2 Look
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current?.delta.ReadValue()??Vector2.zero;
#else
                return new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*16;
#endif
            }
        }
        public static void CursorMode(bool locked)
        {
            Cursor.lockState=locked?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!locked;
        }
    }
}
