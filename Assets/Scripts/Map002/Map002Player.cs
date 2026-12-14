using PressurePump.Player;
using UnityEngine;

namespace PressurePump.MapTwo
{
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class Map002Player : MonoBehaviour
    {
        private CharacterController body;
        private Map002Stage stage;
        private Map002Avatar avatar;
        private Camera view;
        private Light beam;
        private PlayerActionNoise extraNoise;
        private Vector3 stepPosition;
        private float yaw,pitch,vertical,nextStep,noiseUntil,stepNoise;
        private Map002ActionAudio actionAudio;
        public string ActionSound { get; private set; }
        public int ActionSoundVersion { get; private set; }
        public Vector3 ActionSoundPosition { get; private set; }
        private bool prone,sitting,ignoreUntilRelease;
        private const float JumpCooldown = 1.5f;
        private float nextJumpTime;
        private bool quietJump;
        public string Motion { get; private set; } = "idle";
        public float Noise { get; private set; }
        public Vector3 NoisePosition { get; private set; }
        public Camera View => view;
        public bool MovementBlocked { get; set; }
        internal bool UiPointerActive { get; set; }
        public string Equipped { get; set; }
        private Map002Rules settings;

        internal void Setup(Map002Stage terrain,Map002Rules tuning,Map002Avatar model,Camera camera)
        {
            stage=terrain; settings=tuning; avatar=model; view=camera;
            extraNoise=PlayerActionNoise.For(transform);
            actionAudio=terrain.GetComponent<Map002ActionAudio>();
            body=GetComponent<CharacterController>();
            body.radius=.31f; body.skinWidth=.035f; body.stepOffset=.42f;
            body.detectCollisions=true; body.enableOverlapRecovery=true; body.minMoveDistance=0;
#if UNITY_6000_0_OR_NEWER
            body.includeLayers=stage.PlayerSolidMask;
            body.layerOverridePriority=20;
#endif
            Resize(1.8f); yaw=transform.eulerAngles.y; pitch=5;
            beam=new GameObject("Đèn pin",typeof(Light)).GetComponent<Light>();
            beam.transform.SetParent(view.transform,false);
            PlayerItemActionsCharaters.Current.ApplyFlashlight(beam);
            beam.enabled=false;
            var layout = stage.GetComponent<global::Map002>();
            PlayerSight.Attach(view, transform, () => beam, () => layout != null && layout.RoundVisionLightsOn);
            Map002Input.CursorMode(false);
        }

        private void Update()
        {
            if(body==null || view==null) return;
            var tuning=PlayerMovementCharaters.Current;
            bool right=Map002Input.Aim;
            if(!right) ignoreUntilRelease=false;
            if(!Application.isFocused || MovementBlocked || UiPointerActive) ignoreUntilRelease=true;
            bool looking=right&&!ignoreUntilRelease;
            var lockMode=looking?CursorLockMode.Locked:CursorLockMode.None;
            if(Cursor.lockState!=lockMode) Map002Input.CursorMode(looking);
            if(looking)
            {
                Vector2 delta=Map002Input.Look;
                yaw+=delta.x*settings.mouseSensitivity; pitch=Mathf.Clamp(pitch-delta.y*settings.mouseSensitivity,-79,79);
                transform.rotation=Quaternion.Euler(0,yaw,0);
            }
            bool control=Application.isFocused&&!MovementBlocked;
            float x=control?Axis(KeyCode.D,KeyCode.A):0;
            float z=control?Axis(KeyCode.W,KeyCode.S):0;
            var move=Vector2.ClampMagnitude(new Vector2(x,z),1);
            bool moving=move.sqrMagnitude>.001f;
            bool grounded=body.isGrounded;
            if(control && grounded)
            {
                if(Map002Input.Down(KeyCode.C)) { prone=!prone; sitting=false; }
                if(Map002Input.Down(KeyCode.X)) { sitting=prone||!sitting; prone=false; }
            }
            if(sitting) { move=Vector2.zero; moving=false; }
            float targetHeight=prone?.66f:sitting?1f:1.8f;
            if(targetHeight<=body.height || CanStand(targetHeight)) Resize(targetHeight);
            bool low=body.height<1.5f;
            bool run=control&&!low&&moving&&z>=0&&Map002Input.Held(KeyCode.E);
            float speed=prone?tuning.crawlSpeed:low?tuning.crouchSpeed:run?tuning.runSpeed:tuning.walkSpeed;
            float longitudinal=move.y<0&&!low?tuning.backwardSpeed:speed;
            bool wet=stage.Wet(transform.position);
            float surfaceFactor=wet?tuning.waterMultiplier:1;
            if(Equipped=="slippers") surfaceFactor*=PlayerItemActionsCharaters.Current.SlippersMultiplier;
            if(grounded) vertical=-2f;
            bool jump=grounded&&!low&&control&&tuning.jumpHeight>0&&
                Time.time>=nextJumpTime&&Map002Input.Down(KeyCode.Q);
            if (jump)
            {
                nextJumpTime = Time.time + JumpCooldown;
                quietJump = !wet && Map002Input.Held(KeyCode.LeftAlt);
            }
            vertical=jump?Mathf.Sqrt(2*tuning.gravity*tuning.jumpHeight):vertical-tuning.gravity*Time.deltaTime;
            Vector3 world=(transform.right*(move.x*speed)+transform.forward*(move.y*longitudinal))*surfaceFactor;
            Vector3 beforeMove=transform.position;
            CollisionFlags flags=MoveWithCollisions((world+Vector3.up*vertical)*Time.deltaTime);
            if((flags&CollisionFlags.Above)!=0) vertical=Mathf.Min(vertical,0);
            bool airborne=jump||(flags&CollisionFlags.Below)==0;
            Motion=airborne?"jump_air":sitting?"sit":prone?(moving?"crawl":"prone_idle"):low?
                (moving?"crouch_walk":"crouch"):run?"run":moving?(z<0?"backward":"walk"):"idle";
            avatar.Drive(Motion);
            Vector3 foot=transform.position;
            bool moved=Vector3.ProjectOnPlane(foot-beforeMove,Vector3.up).sqrMagnitude>1e-8f;
            bool landed=!grounded&&(flags&CollisionFlags.Below)!=0;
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
            var cue=actionAudio.Get(kind);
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
            if(water) stage.Ripple(position,kind=="water_land"?1f:kind=="water_walk"?.57f:.84f);
        }

        private CollisionFlags MoveWithCollisions(Vector3 displacement)
        {
            // Giữ mỗi lượt quét ngắn kể cả khi tốc độ cao hoặc có một khung hình chậm.
            const float maxStep=.15f;
            const int maxSteps=32;
            displacement=Vector3.ClampMagnitude(displacement,maxStep*maxSteps);
            int steps=Mathf.Max(1,Mathf.CeilToInt(displacement.magnitude/maxStep));
            Vector3 step=displacement/steps;
            CollisionFlags flags=CollisionFlags.None;
            for(int i=0;i<steps;i++)
            {
                CollisionFlags hit=body.Move(step);
                flags|=hit;
                if(step.y>0&&(hit&CollisionFlags.Above)!=0) step.y=0;
            }
            return flags;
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
        private void Resize(float height) { body.height=height; body.center=Vector3.up*height*.5f; }
        private bool CanStand(float height)
        {
            Vector3 at=transform.position;
            return !Physics.SphereCast(at+Vector3.up*(body.height-body.radius),body.radius*.85f,
                Vector3.up,out _,height-body.height,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        private static float Axis(KeyCode positive,KeyCode negative) =>
            (Map002Input.Held(positive)?1:0)-(Map002Input.Held(negative)?1:0);
        private void OnDisable()
        {
            if(beam!=null) beam.enabled=false;
            if(Application.isPlaying) { if(stage!=null) stage.SetTorch(null); Map002Input.CursorMode(false); }
        }
        private void OnDestroy() { if(beam!=null) Destroy(beam.gameObject); }
    }
}
