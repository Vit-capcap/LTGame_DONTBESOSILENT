using PressurePump.Player;
using UnityEngine;

namespace PressurePump.MapOne
{
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class Map001Player : MonoBehaviour
    {
        private CharacterController body;
        private Map001Stage stage;
        private Map001Avatar avatar;
        private Camera view;
        private Transform ridingBlock, contactedBlock, lastFootstepPlatform;
        private float lastPlatformContact;
        private Vector3 platformLocalFoot;
        private Quaternion previousPlatformRotation;
        private Light beam;
        private PlayerActionNoise extraNoise;
        private Vector3 stepPosition;
        private float yaw,pitch,vertical,nextStep,noiseUntil,stepNoise;
        private Map001ActionAudio actionAudio;
        public string ActionSound { get; private set; }
        public int ActionSoundVersion { get; private set; }
        public Vector3 ActionSoundPosition { get; private set; }
        private bool prone,sitting,ignoreUntilRelease;
        private float nextJumpTime;
        private bool quietJump;
        public string Motion { get; private set; } = "idle";
        public float Noise { get; private set; }
        public Vector3 NoisePosition { get; private set; }
        public Camera View => view;
        public bool MovementBlocked { get; set; }
        internal bool UiPointerActive { get; set; }
        public string Equipped { get; set; }

        internal void Setup(Map001Stage terrain,Map001Avatar model,Camera camera)
        {
            stage=terrain; avatar=model; view=camera;
            extraNoise=PlayerActionNoise.For(transform);
            actionAudio=terrain.GetComponent<Map001ActionAudio>();
            body=GetComponent<CharacterController>();
            body.radius=.31f; body.skinWidth=.035f; body.stepOffset=.23f;
            body.detectCollisions=true; body.enableOverlapRecovery=true; body.minMoveDistance=0;
#if UNITY_6000_0_OR_NEWER
            body.includeLayers=stage.PlayerSolidMask;
            body.layerOverridePriority=20;
#endif
            PlayerMotorPhysics.Resize(body, PlayerMovementCharaters.Current.standHeight); yaw=transform.eulerAngles.y; pitch=5;
            beam=new GameObject("Đèn pin",typeof(Light)).GetComponent<Light>();
            beam.transform.SetParent(view.transform,false);
            PlayerItemActionsCharaters.Current.ApplyFlashlight(beam);
            beam.enabled=false;
            PlayerSight.Attach(view, transform, () => beam, () => stage != null && stage.LightsOn);
            SharedPlayerInput.CursorMode(false);
        }

        private void Update()
        {
            if(body==null || view==null) return;
            var tuning=PlayerMovementCharaters.Current;
            bool groundedBeforePlatformMove=body.isGrounded;
            FollowRotatingBlock();
            bool right=SharedPlayerInput.Aim;
            if(!right) ignoreUntilRelease=false;
            if(!Application.isFocused || MovementBlocked || UiPointerActive) ignoreUntilRelease=true;
            bool looking=right&&!ignoreUntilRelease;
            var lockMode=looking?CursorLockMode.Locked:CursorLockMode.None;
            if(Cursor.lockState!=lockMode) SharedPlayerInput.CursorMode(looking);
            if(looking)
            {
                Vector2 delta=SharedPlayerInput.Look;
                yaw+=delta.x*tuning.mouseSensitivity; pitch=Mathf.Clamp(pitch-delta.y*tuning.mouseSensitivity,-79,79);
                transform.rotation=Quaternion.Euler(0,yaw,0);
            }
            bool control=Application.isFocused&&!MovementBlocked;
            float x=control?Axis(SharedPlayerInput.Bindings.right,SharedPlayerInput.Bindings.left):0;
            float z=control?Axis(SharedPlayerInput.Bindings.forward,SharedPlayerInput.Bindings.backward):0;
            var move=Vector2.ClampMagnitude(new Vector2(x,z),1);
            bool moving=move.sqrMagnitude>.001f;
            bool grounded=ridingBlock!=null?groundedBeforePlatformMove:body.isGrounded;
            if(control && grounded)
            {
                if(SharedPlayerInput.Down(SharedPlayerInput.Bindings.crawl)) { prone=!prone; sitting=false; }
                if(SharedPlayerInput.Down(SharedPlayerInput.Bindings.sit)) { sitting=prone||!sitting; prone=false; }
            }
            if(sitting) { move=Vector2.zero; moving=false; }
            float targetHeight=prone ? PlayerMovementCharaters.Current.crawlHeight : sitting ? 1f : PlayerMovementCharaters.Current.standHeight;
            if(targetHeight<=body.height || PlayerMotorPhysics.CanStand(body, targetHeight)) PlayerMotorPhysics.Resize(body, targetHeight);
            bool low=body.height<1.5f;
            bool run=control&&!low&&moving&&z>=0&&SharedPlayerInput.Held(SharedPlayerInput.Bindings.run);
            float speed = tuning.GroundSpeed(prone, low, run);
            float longitudinal=move.y<0&&!low?tuning.backwardSpeed:speed;
            bool wet=stage.Wet(transform.position);
            float surfaceFactor = tuning.GroundMultiplier(wet, Equipped == "slippers");
            if(grounded) vertical=-2f;
            bool jump=grounded&&!low&&control&&tuning.jumpHeight>0&&
                Time.time>=nextJumpTime&&SharedPlayerInput.Down(SharedPlayerInput.Bindings.jump);
            if (jump)
            {
                nextJumpTime = Time.time + PlayerMovementCharaters.Current.jumpCooldown;
                quietJump = !wet && SharedPlayerInput.Held(KeyCode.LeftAlt);
                lastFootstepPlatform = null;
            }
            vertical=jump?Mathf.Sqrt(2*tuning.gravity*tuning.jumpHeight):vertical-tuning.gravity*Time.deltaTime;
            Vector3 world=(transform.right*(move.x*speed)+transform.forward*(move.y*longitudinal))*surfaceFactor;
            Vector3 beforeMove=transform.position;
            contactedBlock = null;
            CollisionFlags flags=PlayerMotorPhysics.MoveWithCollisions(body, (world+Vector3.up*vertical)*Time.deltaTime);
            ridingBlock = !jump && (flags & CollisionFlags.Below) != 0 ? contactedBlock : null;
            if (ridingBlock != null)
            {
                platformLocalFoot = ridingBlock.InverseTransformPoint(transform.position);
                previousPlatformRotation = ridingBlock.rotation;
            }
            if((flags&CollisionFlags.Above)!=0) vertical=Mathf.Min(vertical,0);
            bool airborne=jump||(flags&CollisionFlags.Below)==0;
            Motion=airborne?"jump_air":sitting?"sit":prone?(moving?"crawl":"prone_idle"):low?
                (moving?"crouch_walk":"crouch"):run?"run":moving?(z<0?"backward":"walk"):"idle";
            avatar.Drive(Motion);
            Vector3 foot=transform.position;
            bool moved=moving&&Vector3.ProjectOnPlane(foot-beforeMove,Vector3.up).sqrMagnitude>1e-8f;
            bool restoredPlatformContact=!moving&&ridingBlock!=null&&ridingBlock==lastFootstepPlatform&&
                Time.time-lastPlatformContact<=.15f;
            bool landed=!grounded&&(flags&CollisionFlags.Below)!=0&&!restoredPlatformContact;
            if (ridingBlock!=null)
            {
                lastFootstepPlatform=ridingBlock;
                lastPlatformContact=Time.time;
            }
            bool inWater=stage.Wet(foot);
            if (jump)
            {
                if (!quietJump) StepSound(wet ? "water_jump" : "jump_start", beforeMove, true);
            }
            else if (landed || (quietJump && !airborne))
            {
                if (!quietJump || inWater) StepSound(inWater ? "water_land" : "jump_land", foot, true);
                else nextStep = Time.time + .25f;
                quietJump = false;
            }
            else if(!airborne && moved && !wet && inWater)
                StepSound("water_enter",foot,false);
            else if(!airborne&&moved&&Time.time>=nextStep)
                StepSound(inWater?(run?"water_run":low?"water_crawl":"water_walk"):Motion,foot,false);
            float step = Time.time<noiseUntil?stepNoise:0f;
            Noise=Mathf.Max(step,extraNoise.Noise);
            NoisePosition=extraNoise.Noise>step?extraNoise.Position:stepPosition;
            beam.enabled=Equipped=="flashlight";
        }
        private void StepSound(string kind,Vector3 position,bool oneShot)
        {
            var cue=actionAudio != null ? actionAudio.Get(kind) : null;
            if(cue==null) return;
            bool water=kind.StartsWith("water_",System.StringComparison.Ordinal);
            if (!oneShot) nextStep = Time.time + Mathf.Max(.08f, GameAudioRuntime.StepInterval(kind, cue.interval));
            stepNoise=cue.noise;
            stepPosition=position;
            noiseUntil=Time.time+.85f;
            ActionSound=kind;
            ActionSoundPosition=position;
            ActionSoundVersion++;
            actionAudio.Play(kind,position,emitter:GetEntityId().GetHashCode());
            if(water) stage.Water.Ripple(position,kind=="water_land"?1f:kind=="water_walk"?.57f:.84f,false);
        }

        private void FollowRotatingBlock()
        {
            if (ridingBlock == null) return;
            Vector3 offset = ridingBlock.TransformPoint(platformLocalFoot) - transform.position;
            PlayerMotorPhysics.MoveWithCollisions(body, Vector3.ProjectOnPlane(offset, Vector3.up));
            Quaternion turn = ridingBlock.rotation * Quaternion.Inverse(previousPlatformRotation);
            Vector3 direction = Vector3.ProjectOnPlane(turn * transform.forward, Vector3.up);
            if (direction.sqrMagnitude < .001f) return;
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (stage != null && Vector3.Dot(hit.normal, transform.up) > .62f &&
                stage.Blocks.TryPlatform(hit.collider, out var platform))
                contactedBlock = platform;
        }

        private void LateUpdate()
        {
            if(view==null || body==null) return;
            float eye=Mathf.Max(.43f,body.height-.14f);
            Vector3 target=transform.position+Vector3.up*eye;
            view.transform.position=Vector3.Lerp(view.transform.position,target,1-Mathf.Exp(-24*Time.deltaTime));
            view.transform.rotation=Quaternion.Euler(pitch,yaw,0);
            stage.SetTorch(beam);
        }
        private static float Axis(KeyCode positive,KeyCode negative) =>
            (SharedPlayerInput.Held(positive)?1:0)-(SharedPlayerInput.Held(negative)?1:0);
        private void OnDisable()
        {
            ridingBlock = contactedBlock = lastFootstepPlatform = null;
            if(beam!=null) beam.enabled=false;
            if(Application.isPlaying) { if(stage!=null) stage.SetTorch(null); SharedPlayerInput.CursorMode(false); }
        }
        private void OnDestroy() { if(beam!=null) Destroy(beam.gameObject); }
    }
}
