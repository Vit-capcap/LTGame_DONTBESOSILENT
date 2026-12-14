using PressurePump.Player;
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PressurePump.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class WorkerMotor : MonoBehaviour
    {
        private enum Stance { Stand, Crouch, Prone }
        [SerializeField] private WorkerAnimations animationDriver;
        [SerializeField] private Camera view;
        [SerializeField] private Transform firstPersonEyes;
        [SerializeField, Range(.65f, .98f)] private float firstPersonEyeRatio = .91f;
        private bool firstPerson, ignoreAimUntilRelease;
        private global::Map003Controls map003Controls;
        [SerializeField] private float walkSpeed = 3.2f, runSpeed = 6.0f, crouchSpeed = 1.9f, crawlSpeed = 1f;
        [SerializeField, Range(.1f,1f)] private float backwardMultiplier=.54f;
        [SerializeField] private float jumpHeight = 1.20f, gravity = 19.6f;
        [SerializeField] private float standHeight = 1.8f, crouchHeight = 1.16f, proneHeight = 0.66f;
        [SerializeField] private float cameraDistance = 3.5f, cameraSide = 0.35f, sensitivity = 0.12f;
        [SerializeField] private LayerMask solidLayers = ~0;

        private readonly Collider[] ceiling = new Collider[24];
        private readonly RaycastHit[] cameraHits = new RaycastHit[24];
        private CharacterController body;
        private Stance stance;
        private bool prone, airborne, moving, running, downWasSet, sitting;
        private float yaw, pitch = 10, vertical, jumpStartUntil, actionUntil;
        private const float JumpCooldown = 1.5f;
        private float nextJumpTime;

        public float MoveMultiplier { get; set; } = 1f;
        public float JumpHeightMultiplier { get; set; } = 1f;
        public bool IsDown { get; set; }
        public bool InputBlocked { get; set; }
        public bool UiPointerActive { get; set; }
        public string Motion { get; private set; } = "idle";
        public Camera View => view;
        public event Action InteractionPressed;

        public void Configure(WorkerAnimations driver, Camera camera, WorkerMotor tuning = null)
        {
            animationDriver = driver;
            view = camera;
            if (tuning == null) return;
            walkSpeed = tuning.walkSpeed;
            runSpeed = tuning.runSpeed;
            crouchSpeed = tuning.crouchSpeed;
            crawlSpeed = tuning.crawlSpeed;
            backwardMultiplier = tuning.backwardMultiplier;
            jumpHeight = tuning.jumpHeight;
            gravity = tuning.gravity;
            standHeight = tuning.standHeight;
            crouchHeight = tuning.crouchHeight;
            proneHeight = tuning.proneHeight;
            sensitivity = tuning.sensitivity;
            solidLayers = tuning.solidLayers;
            // A marker on another prefab cannot be reused as a camera position.
        }

        public void ApplyMap003Controls(global::Map003Controls profile)
        {
            if (profile==null) return;
            map003Controls=profile;
            GetComponent<CharacterController>().stepOffset = .23f;
            var movement = PlayerMovementCharaters.Current;
            walkSpeed=movement.walkSpeed;
            runSpeed=movement.runSpeed;
            crouchSpeed=movement.crouchSpeed;
            crawlSpeed=movement.crawlSpeed;
            jumpHeight=movement.jumpHeight;
            gravity=movement.gravity;
            standHeight=profile.StandHeight;
            crouchHeight=profile.CrouchHeight;
            if (profile.TryGetComponent<global::Map003Player>(out var player)) proneHeight = player.crawlHeight;
            sensitivity=profile.MouseSensitivity;
        }

        public void UseFirstPerson()
        {
            firstPerson = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        private void Start()
        {
            body = GetComponent<CharacterController>();
            if (animationDriver == null)
                animationDriver = GetComponent<WorkerAnimations>() ?? gameObject.AddComponent<WorkerAnimations>();
            if (view != null) animationDriver.Driver?.MarkLocal(view);
            yaw = transform.eulerAngles.y;
            UpdateStance(Stance.Stand);
            if (!firstPerson) SetCursor(!InputBlocked);
        }

        // Dùng khi controller được teleport bởi điểm spawn.
        public void ResetView() => yaw = transform.eulerAngles.y;

        private void Update()
        {
            var input = ReadInput();
            if (firstPerson)
            {
                if (!input.aim) ignoreAimUntilRelease = false;
                if (input.unlock || !Application.isFocused || IsDown || (map003Controls!=null && (InputBlocked || UiPointerActive)))
                    ignoreAimUntilRelease = true;
                bool aim = input.aim && !ignoreAimUntilRelease;
                if (Cursor.lockState != (aim ? CursorLockMode.Locked : CursorLockMode.None))
                    SetCursor(aim);
            }
            else if (input.unlock) SetCursor(false);
            else if (!InputBlocked && Cursor.lockState != CursorLockMode.Locked && input.capture) SetCursor(true);

            bool looking = Cursor.lockState == CursorLockMode.Locked;
            bool canAct = Application.isFocused && !InputBlocked && !IsDown && (firstPerson || looking);
            if (looking && (canAct || firstPerson && Application.isFocused && !IsDown))
            {
                yaw += input.look.x * sensitivity;
                pitch = Mathf.Clamp(pitch - input.look.y * sensitivity, -20, 70);
                transform.rotation = Quaternion.Euler(0, yaw, 0);
            }
            if (canAct && input.toggleProne) prone = !prone;

            bool grounded = body.isGrounded;
            if (grounded && IsDown)
                UpdateStance(Stance.Prone);
            else if (grounded && canAct)
                UpdateStance(prone ? Stance.Prone : input.crouch ? Stance.Crouch : Stance.Stand);

            Vector2 requested = canAct ? Vector2.ClampMagnitude(input.move, 1f) : Vector2.zero;
            if (canAct && grounded) UpdateSitting(input.toggleSit, requested.sqrMagnitude > 0.001f);

            if (grounded) vertical = -2f;
            bool jump = grounded && canAct && stance == Stance.Stand && !sitting && jumpHeight > 0f && input.jump &&
                Time.time >= actionUntil && Time.time >= nextJumpTime;
            if (jump)
            {
                nextJumpTime = Time.time + JumpCooldown;
                vertical = Mathf.Sqrt(2f * gravity * jumpHeight * Mathf.Max(0f, JumpHeightMultiplier));
                airborne = true;
                jumpStartUntil = Time.time + Mathf.Clamp(animationDriver?.Length("jump_start") ?? 0f, 0.08f, 0.24f);
                animationDriver?.Play("jump_start", false, restart: true);
            }
            else if (!grounded) vertical -= gravity * Time.deltaTime;

            Vector2 move = sitting ? Vector2.zero : requested;
            moving = move.sqrMagnitude > 0.001f;
            bool canRunAlong=map003Controls!=null?move.y>=0f:move.y>0f;
            running=moving&&input.run&&canRunAlong&&stance==Stance.Stand;
            if (moving && Time.time < actionUntil) actionUntil = 0f;

            float speed = stance == Stance.Prone ? crawlSpeed : stance == Stance.Crouch ? crouchSpeed :
                running ? runSpeed : walkSpeed;
            Motion = !grounded || jump ? "jump_air" : sitting ? "sit" : stance == Stance.Prone ? moving ? "crawl" : "prone_idle"
                : stance == Stance.Crouch ? moving ? "crouch_walk" : "crouch"
                : !moving ? "idle" : running ? "run" : move.y < 0 ? "backward" : "walk";
            bool useBackwardSpeed=move.y<0&&(map003Controls==null||stance==Stance.Stand);
            float forwardSpeed = useBackwardSpeed
                ? map003Controls != null ? PlayerMovementCharaters.Current.backwardSpeed : speed * backwardMultiplier
                : speed;
            var horizontal = (transform.right * (move.x * speed) +
                transform.forward * (move.y * forwardSpeed)) * MoveMultiplier;
            CollisionFlags collision = body.Move((horizontal + Vector3.up * vertical) * Time.deltaTime);
            if ((collision & CollisionFlags.Above) != 0 && vertical > 0) vertical = 0;
            bool landed = (collision & CollisionFlags.Below) != 0;
            if (canAct && landed && input.interact)
            {
                InteractionPressed?.Invoke();
                TryAction("interact", onlyIfStill: true);
            }
            else if (canAct && landed && !string.IsNullOrEmpty(input.gesture) &&
                input.gesture != "pick_up")
                TryAction(input.gesture, onlyIfStill: true);

            Animate(landed);
        }

        public bool TryAction(string clipId, bool onlyIfStill = true)
        {
            if (animationDriver == null || InputBlocked || IsDown || airborne ||
                (onlyIfStill && moving) || sitting || stance != Stance.Stand) return false;
            float length = animationDriver.Length(clipId);
            if (length <= 0 || !animationDriver.Play(clipId, false, restart: true)) return false;
            actionUntil = Time.time + length;
            return true;
        }

        private void Animate(bool landed)
        {
            if (animationDriver == null) return;
            if (IsDown)
            {
                if (!downWasSet)
                {
                    downWasSet = true;
                    actionUntil = 0;
                    sitting = false;
                    animationDriver.Play("down", true, restart: true);
                }
                return;
            }
            if (downWasSet) downWasSet = false;
            if (!landed)
            {
                airborne = true;
                if (Time.time >= jumpStartUntil) animationDriver.Play("jump_air", true);
                return;
            }
            if (airborne)
            {
                airborne = false;
                if (!moving && stance == Stance.Stand && TryAction("jump_land")) return;
            }
            if (Time.time < actionUntil) return;
            if (sitting) animationDriver.Play("sit", true);
            else if (stance == Stance.Prone) animationDriver.Crawl(moving);
            else if (stance == Stance.Crouch) animationDriver.Play(moving ? "crouch_walk" : "crouch", true);
            else animationDriver.Play(Motion, true);
        }

        private void UpdateSitting(bool toggle, bool wantsMovement)
        {
            if (sitting && (toggle || wantsMovement || stance != Stance.Stand))
            {
                sitting = false;
                if (stance == Stance.Stand && !wantsMovement)
                    TryAction("stand_up");
            }
            else if (toggle && !wantsMovement && stance == Stance.Stand)
            {
                TryAction("sit_down", onlyIfStill: false);
                sitting = true;
            }
        }

        private void UpdateStance(Stance desired)
        {
            float height = desired == Stance.Stand ? standHeight : desired == Stance.Crouch ? crouchHeight : proneHeight;
            height = Mathf.Max(body.radius * 2f, height);
            if (desired == stance && Mathf.Approximately(body.height, height) &&
                body.center == Vector3.up * (height * 0.5f)) return;
            if (height > body.height + 0.01f && !HasHeadroom(height)) return;

            body.stepOffset = desired == Stance.Prone && map003Controls == null ? .10f : .23f;
            body.height = height;
            body.center = Vector3.up * (height * 0.5f);
            stance = desired;
        }

        private bool HasHeadroom(float height)
        {
            float radius = Mathf.Max(0.05f, body.radius - body.skinWidth);
            Vector3 bottom = transform.position + Vector3.up * (radius + body.skinWidth + 0.025f);
            Vector3 top = transform.position + Vector3.up * (height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, ceiling, solidLayers, QueryTriggerInteraction.Ignore);
            if (count >= ceiling.Length) return false;
            for (int i = 0; i < count; i++)
                if (ceiling[i] != null && !ceiling[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        private void LateUpdate()
        {
            if (view == null || body == null) return;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            if (firstPerson)
            {
                float height = sitting ? body.height * .64f : body.height * firstPersonEyeRatio;
                Vector3 eyes = firstPersonEyes != null && !sitting && stance == Stance.Stand
                    ? firstPersonEyes.position : transform.position + Vector3.up * height;
                view.transform.SetPositionAndRotation(eyes, rotation);
                return;
            }
            Vector3 focus = transform.position + Vector3.up * (IsDown ? 0.55f : body.height * 0.82f);
            Vector3 offset = rotation * new Vector3(cameraSide, 0.25f, -cameraDistance);
            float distance = offset.magnitude;
            if (distance < 0.01f) return;
            Vector3 direction = offset / distance;
            int hits = Physics.SphereCastNonAlloc(focus, 0.14f, direction, cameraHits, distance, solidLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (cameraHits[i].collider != null && !cameraHits[i].collider.transform.IsChildOf(transform))
                    distance = Mathf.Min(distance, Mathf.Max(0.18f, cameraHits[i].distance - 0.08f));
            view.transform.SetPositionAndRotation(focus + direction * distance, rotation);
        }

        private void OnDisable()
        {
            if (firstPerson) SetCursor(false);
        }

        private static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private struct ControlFrame
        {
            public Vector2 move, look;
            public bool run, crouch, toggleProne, toggleSit, jump, interact, unlock, capture, aim;
            public string gesture;
        }

        private ControlFrame ReadInput()
        {
            var frame = new ControlFrame();
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null)
            {
                frame.move = new Vector2(Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed),
                    Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));
                frame.run = keyboard.leftShiftKey.isPressed;
                frame.crouch = keyboard.leftCtrlKey.isPressed;
                frame.toggleProne = keyboard.cKey.wasPressedThisFrame;
                frame.jump = keyboard.spaceKey.wasPressedThisFrame;
                frame.interact = keyboard.rKey.wasPressedThisFrame;
                frame.unlock = keyboard.escapeKey.wasPressedThisFrame;
                frame.toggleSit = keyboard.xKey.wasPressedThisFrame;
                frame.gesture = keyboard.fKey.wasPressedThisFrame ? "pick_up" :
                    keyboard.qKey.wasPressedThisFrame ? "wave" : null;
                if (map003Controls!=null)
                {
                    var keys=map003Controls;
                    frame.move=new Vector2(Axis(keys.Held(keys.right),keys.Held(keys.left)),
                        Axis(keys.Held(keys.forward),keys.Held(keys.backward)));
                    frame.run=keys.Held(keys.run);
                    frame.crouch=keyboard.leftCtrlKey.isPressed;
                    frame.toggleProne=keys.Pressed(keys.crawl);
                    frame.toggleSit=keys.Pressed(keys.sit);
                    frame.jump=keys.Pressed(keys.jump);
                    frame.interact=keys.Pressed(keys.interact);
                    frame.gesture=keys.Pressed(keys.pickup)?"pick_up":null;
                }
            }
            if (mouse != null)
            {
                frame.look = mouse.delta.ReadValue();
                frame.capture = mouse.leftButton.wasPressedThisFrame;
                frame.aim = mouse.rightButton.isPressed;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            frame.move = new Vector2(Axis(Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.A)),
                Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S)));
            frame.look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 12f;
            frame.run = Input.GetKey(KeyCode.LeftShift);
            frame.crouch = Input.GetKey(KeyCode.LeftControl);
            frame.toggleProne = Input.GetKeyDown(KeyCode.C);
            frame.jump = Input.GetKeyDown(KeyCode.Space);
            frame.interact = Input.GetKeyDown(KeyCode.R);
            frame.unlock = Input.GetKeyDown(KeyCode.Escape);
            frame.capture = Input.GetMouseButtonDown(0);
            frame.aim = Input.GetMouseButton(1);
            frame.toggleSit = Input.GetKeyDown(KeyCode.X);
            frame.gesture = Input.GetKeyDown(KeyCode.F) ? "pick_up" :
                Input.GetKeyDown(KeyCode.Q) ? "wave" : null;
#endif
            return frame;
        }

        private static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}
