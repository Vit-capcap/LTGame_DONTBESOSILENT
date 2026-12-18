using PressurePump.Player;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class Map002TestPlayer : MonoBehaviour
{
    public Camera View { get; private set; }

    private CharacterController body;
    private float fallSpeed;
    private float pitch;

    internal void Bind(Map002Visibility visibility)
    {
        body = GetComponent<CharacterController>();
        body.radius = 0.33f;
        body.height = PlayerMovementCharaters.Current.standHeight;
        body.center = Vector3.up * (PlayerMovementCharaters.Current.standHeight * 0.5f);
        body.stepOffset = 0.43f;
        var head = new GameObject("Test Camera");
        head.transform.SetParent(transform, false);
        head.transform.localPosition = Vector3.up * (PlayerMovementCharaters.Current.standHeight - 0.12f);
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
            Vector2 delta = mouse.delta.ReadValue() * PlayerMovementCharaters.Current.mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            View.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(0f, delta.x, 0f);
        }

        bool crouch = keyboard.leftCtrlKey.isPressed;
        float height = crouch ? PlayerMovementCharaters.Current.crouchHeight : PlayerMovementCharaters.Current.standHeight;
        if (!Mathf.Approximately(body.height, height))
        {
            body.height = height;
            body.center = Vector3.up * height * 0.5f;
            View.transform.localPosition = Vector3.up * (height - 0.12f);
        }

        var tuning = PlayerMovementCharaters.Current;
        float x = Axis(SharedPlayerInput.Held(tuning.right), SharedPlayerInput.Held(tuning.left));
        float z = Axis(SharedPlayerInput.Held(tuning.forward), SharedPlayerInput.Held(tuning.backward));
        Vector2 input = Vector2.ClampMagnitude(new Vector2(x, z), 1f);
        float speed = tuning.GroundSpeed(false, crouch, SharedPlayerInput.Held(tuning.run));
        float longitudinal = !crouch && z < 0f ? tuning.backwardSpeed : speed;
        Vector3 movement = transform.right * (input.x * speed) + transform.forward * (input.y * longitudinal);
        fallSpeed = body.isGrounded && fallSpeed < 0f ? -1f : fallSpeed - tuning.gravity * Time.deltaTime;
        body.Move((movement + Vector3.up * fallSpeed) * Time.deltaTime);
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
