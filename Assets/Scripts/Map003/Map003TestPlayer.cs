using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using PressurePump.Hub;
using PressurePump.Player;

[DisallowMultipleComponent]
public class Map003TestPlayer : MonoBehaviour
{
    private Map003 map;
    private AnimationPlayer animationPlayer;
    private CharacterController body;
    private Transform eye;
    private Light torch;
    private Map003HeldView heldView;
    private Map003Controls controls;
    private Map003PlayerCondition condition;
    private float pitch;
    private float verticalSpeed;
    private const float JumpCooldown = 1.5f;
    private float nextJumpTime;
    private bool ignoreAimUntilRelease, crawling, sitting;

    internal void Initialize(Map003 owner, CharacterController controller, Map003PlayerCondition playerCondition)
    {
        map = owner;
        transform.SetParent(map.RuntimeActorGroup("Generated Players"), true);
        body = controller;
        controls = owner.Controls;
        condition = playerCondition;
        ConfigureAnimation();
        eye = new GameObject("Test Camera").transform;
        eye.SetParent(transform, false);
        eye.localPosition = Vector3.up * (controls.StandHeight-.16f);
        eye.gameObject.tag = "MainCamera";
        var camera = eye.gameObject.AddComponent<Camera>();
        camera.nearClipPlane = 0.07f;
        map.ConfigurePlayerVision(camera);
        camera.fieldOfView = 70f;
        eye.gameObject.AddComponent<AudioListener>();
        torch=eye.gameObject.AddComponent<Light>();
        torch.type=LightType.Spot;
        map.ItemActions.ConfigureTorch(torch);
        torch.enabled=false;
        map.SetPlayerLamp(torch);
        map.SetMapCamera(camera);
        heldView=eye.gameObject.AddComponent<Map003HeldView>();
        animationPlayer.MarkLocal(camera);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void ConfigureAnimation()
    {
        var characters = map.CharacterSettings;
        string id = characters != null ? characters.PreviewAnimationCharacterId : AnimationPlayerCharacters.PreviewCharacterId(null);
        var catalog = AnimationPlayerCharacters.ResolveCharacterCatalog(characters != null ? characters.characterCatalog : null);
        var entry = catalog != null ? catalog.Find(id) : null;
        if (entry?.prefab == null && catalog != null) entry = catalog.Find(MainHubCharacterCatalog.DefaultId);
        if (entry?.prefab == null)
        {
            animationPlayer = AnimationPlayer.Attach(gameObject, null, null, characterId: id);
            animationPlayer.MarkLocal();
            return;
        }

        var model = Instantiate(entry.prefab, transform, false);
        model.transform.localPosition += entry.offset;
        model.transform.localRotation *= Quaternion.Euler(0f, entry.yawOffset, 0f);
        model.transform.localScale *= Mathf.Max(.01f, entry.scale);
        foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        foreach (var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
        foreach (var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
        foreach (var source in model.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
        foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        var sourceClips = model.GetComponentInChildren<WorkerAnimations>(true)?.Clips;
        var clips = characters != null ? characters.Clips(entry.id, sourceClips) :
            sourceClips ?? System.Array.Empty<WorkerAnimations.Motion>();
        var bindings = new AnimationPlayer.ClipBinding[clips.Length];
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null)
                bindings[i] = new AnimationPlayer.ClipBinding { action = clips[i].id, clip = clips[i].clip };
        animationPlayer = AnimationPlayer.Attach(gameObject, model.GetComponentInChildren<Animator>(true),
            model.transform, bindings, characterId: entry.id);
        animationPlayer.MarkLocal();
    }

    private void Update()
    {
        if (map == null)
            return;
        if (map.SoloRoundEnded)
        {
            torch.enabled = false;
            heldView.Show(map.ItemSettings, null);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            enabled = false;
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null)
            return;
        bool rightHeld=mouse!=null && mouse.rightButton.isPressed;
        if (!rightHeld) ignoreAimUntilRelease=false;
        var hud=map.HudOverlay;
        if(hud!=null && hud.IsBuilt)
        {
            if(keyboard.escapeKey.wasPressedThisFrame) hud.Open(Map003Hud.Page.Closed);
        }
        if (keyboard.escapeKey.wasPressedThisFrame || !Application.isFocused || condition.IsDead || map.HudIsOpen)
            ignoreAimUntilRelease=true;
        bool aiming=rightHeld&&!ignoreAimUntilRelease;
        Cursor.lockState=aiming?CursorLockMode.Locked:CursorLockMode.None;
        Cursor.visible=!aiming;

        if (aiming)
        {
            Vector2 delta = mouse.delta.ReadValue() * controls.MouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            eye.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(0f, delta.x, 0f);
        }
        if (!Application.isFocused) return;
        var loot=map.ItemSettings;
        var tuning=PlayerMovementCharaters.Current;
        if (!condition.IsDead && (!map.HudIsOpen || hud?.CurrentPage==Map003Hud.Page.Bag))
        {
            if(controls.Pressed(controls.stow)) loot.StowSoloItem(transform);
            else
            {
                if(controls.Pressed(controls.useItem)) loot.UseSoloItem(transform,eye.GetComponent<Camera>());
                if(controls.Pressed(controls.drop)) loot.DropSoloItem(transform,transform.position);
                if (controls.Pressed(controls.pickup))
                {
                    int keys = map.KeysCollected;
                    map.CollectNearby(transform);
                    if (map.KeysCollected > keys) animationPlayer.PlayAction("pick_up");
                }
            }
        }
        animationPlayer.SetCondition(condition.IsDead, false, condition.IsInjured);
        animationPlayer.SetEquipmentPose(loot.SoloUses(transform, "flashlight"), loot.SoloUses(transform, "phone"));
        torch.enabled=!condition.IsDead&&loot.SoloUses(transform,"flashlight");
        heldView.Show(loot,condition.IsDead?null:loot.SoloHeldKind(transform));
        if (hud?.CurrentPage == Map003Hud.Page.Phone && hud.Typing)
        {
            verticalSpeed=body.isGrounded?-1f:verticalSpeed-tuning.gravity*Time.deltaTime;
            body.Move(Vector3.up*verticalSpeed*Time.deltaTime);
            animationPlayer.Drive(body.isGrounded ? sitting ? "sit" : crawling ? "prone_idle" : "idle" : "jump_air");
            return;
        }
        if (condition.IsDead)
        {
            eye.localPosition = Vector3.up * 0.43f;
            animationPlayer.Drive("death", false);
            return;
        }

        if (!map.HudIsOpen && controls.Pressed(controls.interact) && map.TryStartPump(transform))
            animationPlayer.PlayAction("interact");

        float x = Axis(controls.Held(controls.right), controls.Held(controls.left));
        float z = Axis(controls.Held(controls.forward), controls.Held(controls.backward));
        if(body.isGrounded)
        {
            if(controls.Pressed(controls.crawl)) { crawling=!crawling; sitting=false; }
            if(controls.Pressed(controls.sit)) { sitting=!sitting; crawling=false; }
        }
        if(sitting && (Mathf.Abs(x)+Mathf.Abs(z)>.01f)) sitting=false;
        bool crouching = !crawling && !sitting && keyboard.leftCtrlKey.isPressed;
        bool low = crawling || sitting || crouching;
        float height = crawling ? map.PlayerSettings.crawlHeight :
            sitting || crouching ? controls.CrouchHeight : controls.StandHeight;
        if (!Mathf.Approximately(body.height, height))
        {
            body.height = height;
            body.center = Vector3.up * (height * 0.5f);
        }
        eye.localPosition = Vector3.up * (height - 0.16f);

        if (body.isGrounded)
        {
            verticalSpeed = -1f;
            if (!low && tuning.jumpHeight>0f && Time.time >= nextJumpTime && controls.Pressed(controls.jump))
            {
                nextJumpTime = Time.time + JumpCooldown;
                verticalSpeed = Mathf.Sqrt(2f*tuning.gravity*tuning.jumpHeight*condition.JumpHeightMultiplier);
            }
        }
        else
            verticalSpeed -= tuning.gravity * Time.deltaTime;

        var input=Vector2.ClampMagnitude(new Vector2(x,z),1f);
        float speed = crawling ? tuning.crawlSpeed : crouching ? tuning.crouchSpeed : z>=0 && controls.Held(controls.run) ? tuning.runSpeed : tuning.walkSpeed;
        float longitudinal = !low && z<0 ? tuning.backwardSpeed : speed;
        bool wet=map.IsWading(transform.position);
        float surface=wet?tuning.waterMultiplier:1f;
        if(loot.SoloUses(transform,"slippers")) surface*=map.ItemActions.SlippersSpeedMultiplier;
        Vector3 movement = transform.right*(input.x*speed)+transform.forward*(input.y*longitudinal);
        var collision = body.Move((movement*(surface*condition.MoveMultiplier)+Vector3.up*verticalSpeed)*Time.deltaTime);
        bool moving = input.sqrMagnitude > .001f;
        string motion = (collision & CollisionFlags.Below) == 0 || verticalSpeed > 0f ? "jump_air" :
            sitting ? "sit" : crawling ? moving ? "crawl" : "prone_idle" :
            crouching ? moving ? "crouch_walk" : "crouch" :
            !moving ? "idle" : z < 0f ? "backward" : controls.Held(controls.run) ? "run" : "walk";
        animationPlayer.Drive(motion);
        PlayerActionNoise.For(transform).SampleMovement(motion,wet,transform.position);
    }

    private static float Axis(bool a, bool b) => (a ? 1f : 0f) - (b ? 1f : 0f);
}
