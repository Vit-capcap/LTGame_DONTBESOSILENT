using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class Map002TestPlayer : MonoBehaviour
{
    public Camera View { get; private set; }

    private const float StandHeight = 1.8f;
    private const float CrouchHeight = 1.08f;
    private CharacterController body;
    private float fallSpeed;
    private float pitch;

    internal void Bind(Map002Visibility visibility)
    {
        body = GetComponent<CharacterController>();
        body.radius = 0.33f;
        body.height = StandHeight;
        body.center = Vector3.up * (StandHeight * 0.5f);
        body.stepOffset = 0.43f;
        var head = new GameObject("Test Camera");
        head.transform.SetParent(transform, false);
        head.transform.localPosition = Vector3.up * (StandHeight - 0.12f);
        head.tag = "MainCamera";
        View = head.AddComponent<Camera>();
        View.nearClipPlane = 0.06f;
        View.farClipPlane = 680f;
        View.fieldOfView = 68f;
        head.AddComponent<AudioListener>();
        visibility.SetPlayerEye(head.transform);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (View == null)
            return;

        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            return;
        }

        if (mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue() * 0.11f;
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            View.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(0f, delta.x, 0f);
        }

        bool crouch = keyboard.leftCtrlKey.isPressed;
        float height = crouch ? CrouchHeight : StandHeight;
        if (!Mathf.Approximately(body.height, height))
        {
            body.height = height;
            body.center = Vector3.up * height * 0.5f;
            View.transform.localPosition = Vector3.up * (height - 0.12f);
        }

        float x = Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
        float z = Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed);
        Vector3 movement = Vector3.ClampMagnitude(transform.right * x + transform.forward * z, 1f);
        fallSpeed = body.isGrounded && fallSpeed < 0f ? -1f : fallSpeed - 22f * Time.deltaTime;
        float speed = crouch ? 3.5f : keyboard.leftShiftKey.isPressed ? 10f : 6.5f;
        body.Move((movement * speed + Vector3.up * fallSpeed) * Time.deltaTime);
    }

    private static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);

    private void OnDestroy()
    {
        if (View == null)
            return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
