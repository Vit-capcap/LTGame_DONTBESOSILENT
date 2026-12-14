using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PressurePump.MapTwo
{
    internal static class Map002Input
    {
        public static bool Held(KeyCode key) => Key(key,false);
        public static bool Down(KeyCode key) => Key(key,true);

        private static bool Key(KeyCode code,bool pressed)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard=Keyboard.current;
            if(keyboard==null) return false;
            var name=code switch { KeyCode.LeftControl=>"LeftCtrl", KeyCode.Return=>"Enter", _=>code.ToString() };
            if(!System.Enum.TryParse(name,out Key key)) return false;
            var button=keyboard[key];
            return pressed?button.wasPressedThisFrame:button.isPressed;
#else
            return pressed?Input.GetKeyDown(code):Input.GetKey(code);
#endif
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
