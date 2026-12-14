using System;
using System.Collections.Generic;
using PressurePump.Rooms;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PressurePump.Player
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class AnimationPlayer : MonoBehaviour
    {
        [Serializable]
        public sealed class ClipBinding
        {
            public string action;
            public AnimationClip clip;
        }

        [SerializeField] private Animator animator;
        [SerializeField] private Transform modelPivot;
        [SerializeField] private ClipBinding[] clips;
        [SerializeField, Min(0f)] private float blendSeconds = .12f;
        private static AnimationPlayer localPlayer;
        private ClipBinding[] importedClips;
        private string characterId;
        private RuntimeAnimatorController originalController;
        private Camera localView;
        private PlayerAnimationView animationView;
        private bool reportedPlayback;
        private int incompatibleCatalogClips;
        private int acceptedCatalogClips;
        private bool catalogRowFound;
        private readonly Dictionary<string, AnimationClip> byAction = new Dictionary<string, AnimationClip>();
        private readonly AnimationClipPlayable[] tracks = new AnimationClipPlayable[2];
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationLayerMixerPlayable layerMixer;
        private AnimationClipPlayable equipmentPlayable;
        private AvatarMask equipmentMask;
        private string equipmentPose, activeEquipmentPose;
        private bool dead, down, wounded;
        private int track = -1;
        private float blend;
        private string motion = "idle", gesture, playing;
        private float motionSpeed = 1f, gestureStart, gestureUntil, poseStart;
        private bool motionLoop = true, playingLoop, procedural, holding, restartRequested;
        private Vector3 pivotPosition;
        private Quaternion pivotRotation;
        private bool pivotChanged, representsLocal;
        private RoomState lastRemoteState;
        private string remoteRound, remoteId, remoteHeld;
        private int lastImpact;
        private readonly HashSet<string> remoteInventory = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> currentInventory = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<(Transform bone, Quaternion rotation)> posedBones = new List<(Transform, Quaternion)>();

        public static AnimationPlayer Local => localPlayer != null && localPlayer.isActiveAndEnabled &&
            localPlayer.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene() ? localPlayer : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLocal()
        {
            localPlayer = null;
            AnimationPlayerCharacters.ResetCache();
        }

        public static AnimationPlayer Attach(GameObject root, Animator animator, Transform pivot,
            ClipBinding[] clips = null, float blend = .12f, string characterId = null)
        {
            var player = root.GetComponent<AnimationPlayer>() ?? root.AddComponent<AnimationPlayer>();
            player.Configure(animator, pivot, clips, blend, characterId);
            return player;
        }

        private void Configure(Animator target, Transform pivot, ClipBinding[] bindings, float blend, string id)
        {
            RestorePose();
            StopGraph();
            if (target != null) animator = target;
            if (pivot != null && pivot != transform) modelPivot = pivot;
            importedClips = bindings;
            characterId = AnimationPlayerCharacters.NormalizeId(id);
            blendSeconds = Mathf.Max(0f, blend);
            if (isActiveAndEnabled) Setup();
        }

        private void OnEnable()
        {
            Setup();
            if (representsLocal) localPlayer = this;
        }

        private void Setup()
        {
            byAction.Clear();
            characterId = AnimationPlayerCharacters.NormalizeId(characterId);
            animator = ResolveAnimator();
            if (animator == null && representsLocal) AttachCatalogModel();
            if (animator != null) animator.enabled = true;
            if (modelPivot == null)
            {
                if (animator != null && animator.transform != transform) modelPivot = animator.transform;
                else
                    foreach (var child in GetComponentsInChildren<Renderer>(true))
                    {
                        if (child.transform == transform) continue;
                        modelPivot = child.transform;
                        break;
                    }
            }
            if (modelPivot != null)
            {
                pivotPosition = modelPivot.localPosition;
                pivotRotation = modelPivot.localRotation;
            }

            incompatibleCatalogClips = 0;
            var catalogEntry = AnimationPlayerCharacters.Find(characterId);
            catalogRowFound = catalogEntry != null;
            catalogEntry?.Bind((action, clip) =>
            {
                if (clip == null) return;
                int before = byAction.Count;
                AddClip(action, clip);
                if (before == byAction.Count) incompatibleCatalogClips++;
            });
            acceptedCatalogClips = byAction.Count;
            foreach (var binding in clips ?? Array.Empty<ClipBinding>())
                if (binding != null) AddClip(Normalize(binding.action), binding.clip);
            foreach (var binding in importedClips ?? Array.Empty<ClipBinding>())
                if (binding != null) AddClip(Normalize(binding.action), binding.clip);
            if (animator != null && animator.runtimeAnimatorController != null)
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    if (clip != null) AddClip(Normalize(clip.name), clip);
            if (animator == null || !animator.isActiveAndEnabled || byAction.Count == 0 || graph.IsValid()) return;

            originalController = animator.runtimeAnimatorController;
            if (originalController != null) animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("MapCommon Player Animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            var output = AnimationPlayableOutput.Create(graph, "Hoạt ảnh người chơi", animator);
            if (HasHumanoidAvatar(animator) && (byAction.ContainsKey("flashlight") || byAction.ContainsKey("phone")))
            {
                layerMixer = AnimationLayerMixerPlayable.Create(graph, 2);
                graph.Connect(mixer, 0, layerMixer, 0);
                layerMixer.SetInputWeight(0, 1f);
                equipmentMask = new AvatarMask();
                for (int part = 0; part < (int)AvatarMaskBodyPart.LastBodyPart; part++)
                    equipmentMask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)part, false);
                equipmentMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
                equipmentMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
                equipmentMask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
                layerMixer.SetLayerMaskFromAvatarMask(1, equipmentMask);
                output.SetSourcePlayable(layerMixer);
            }
            else output.SetSourcePlayable(mixer);
            output.SetWeight(1f);
            graph.Play();
        }

        private void AttachCatalogModel()
        {
            var source = AnimationPlayerCharacters.ResolveCharacterCatalog(null);
            var entry = source != null ? source.Find(characterId) : null;
            if (entry == null || entry.prefab == null ||
                entry.prefab.GetComponentInChildren<Animator>(true) == null)
                return;

            var holder = new GameObject("Model animation • " + characterId);
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var model = Instantiate(entry.prefab, holder.transform, false);
            model.transform.localPosition += entry.offset;
            model.transform.localRotation *= Quaternion.Euler(0, entry.yawOffset, 0);
            model.transform.localScale *= Mathf.Max(.01f, entry.scale);
            model.SetActive(true);
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            foreach (var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            holder.SetActive(true);
            animator = ResolveAnimator();
            if (animator == null)
            {
                holder.SetActive(false);
                Destroy(holder);
                return;
            }
            if (modelPivot != null && modelPivot != transform && !holder.transform.IsChildOf(modelPivot))
                modelPivot.gameObject.SetActive(false);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            modelPivot = model.transform;
        }

        private Animator ResolveAnimator()
        {
            if (HasHumanoidAvatar(animator) && animator.gameObject.activeInHierarchy) return animator;
            Animator fallback = null;
            foreach (var candidate in GetComponentsInChildren<Animator>(false))
            {
                if (HasHumanoidAvatar(candidate)) return candidate;
                if (fallback == null) fallback = candidate;
            }
            return animator != null && animator.gameObject.activeInHierarchy ? animator : fallback;
        }

        private static bool HasHumanoidAvatar(Animator target) =>
            target != null && target.avatar != null && target.avatar.isValid && target.isHuman;

        private void AddClip(string id, AnimationClip clip)
        {
            if (animator == null || string.IsNullOrEmpty(id) || clip == null || clip.legacy || clip.empty ||
                (clip.isHumanMotion && !HasHumanoidAvatar(animator)) || byAction.ContainsKey(id)) return;
            byAction.Add(id, clip);
        }

        public void MarkLocal(Camera view = null)
        {
            representsLocal = true;
            localPlayer = this;
            if (isActiveAndEnabled && animator == null) Setup();
            if (view != null)
            {
                localView = view;
                if (animationView == null)
                    animationView = GetComponent<PlayerAnimationView>() ?? gameObject.AddComponent<PlayerAnimationView>();
                animationView.Bind(view);
            }
        }

        internal void ReloadAnimationClips()
        {
            RestorePose();
            StopGraph();
            AnimationPlayerCharacters.ResetCache();
            Setup();
            reportedPlayback = false;
        }

        internal string ViewStatus
        {
            get
            {
                string clip = graph.IsValid() && track >= 0 && !procedural
                    ? $"{tracks[track].GetAnimationClip().name} ({tracks[track].GetTime():0.00}s)"
                    : "chuyển động dự phòng";
                string rig = animator == null ? "thiếu Animator" :
                    HasHumanoidAvatar(animator) ? "Humanoid" : "Generic hoặc Avatar chưa hợp lệ";
                string catalogStatus = catalogRowFound ? $"{acceptedCatalogClips} clip từ danh mục" : "không tìm thấy dòng ID";
                if (incompatibleCatalogClips > 0) catalogStatus += $", {incompatibleCatalogClips} clip bị bỏ qua";
                string status = $"ID {characterId ?? "001"} · {playing ?? motion} · {clip}\n{rig} · {catalogStatus}";
#if UNITY_EDITOR
                status += "\n" + (AnimationPlayerCharacters.ActiveCatalogPath() ?? "Không tìm được AnimationPlayerCharaters.asset");
#endif
                return status;
            }
        }

        public void SetHolding(bool held) => holding = held;

        public void Drive(string action, bool loop = true, float speed = 1f, bool restart = false)
        {
            string next = Normalize(action);
            string previous = motion;
            motion = string.IsNullOrEmpty(next) ? "idle" : next;
            motionLoop = loop;
            motionSpeed = speed;
            restartRequested |= restart;
            if (dead || down) return;
            if (representsLocal && previous != motion)
            {
                string cue=motion is "sit" or "prone_idle" or "crouch" or "idle" ? motion : null;
                if (motion=="idle" && (previous is "sit" or "prone_idle" or "crouch")) cue="stand_up";
                if (cue!=null) PlayerActionNoise.For(transform).Emit(cue,transform.position);
            }
            if (motion == "jump_air" && previous != "jump_air" && previous != "jump_start")
                StartGesture("jump_start", Mathf.Min(.24f, Length("jump_start")));
            else if (previous == "jump_air" && !IsPriority(motion))
                StartGesture("jump_land", Mathf.Min(.26f, Length("jump_land")));
            else if (IsPriority(motion) && gesture != "jump_start" && gesture != "hurt" && gesture != "get_up")
                gesture = null;
        }

        public bool PlayAction(string action)
        {
            string next = Normalize(action);
            float duration = Length(next);
            if (duration <= 0f || IsPriority(motion)) return false;
            if (dead || down) return false;
            StartGesture(next, duration);
            if (representsLocal && (next is "pick_up" or "hold" or "interact" or "assist"))
                PlayerActionNoise.For(transform).Emit(next,transform.position);
            return true;
        }

        private void StartGesture(string action, float duration)
        {
            gesture = action;
            gestureStart = Time.time;
            gestureUntil = gestureStart + duration;
            restartRequested = true;
        }

        public void SetEquipmentPose(bool flashlight, bool phone)
        {
            string pose = phone ? "phone" : flashlight ? "flashlight" : null;
            if (representsLocal && pose != equipmentPose && pose != null)
                PlayerActionNoise.For(transform).Emit(pose,transform.position);
            equipmentPose=pose;
        }

        public void SetCondition(bool isDead, bool isDown, bool isWounded)
        {
            bool recovered = down && !isDown && !isDead;
            bool justHurt = !wounded && isWounded && !isDown && !isDead;
            if (representsLocal)
            {
                string cue=isDead&&!dead?"death":isDown&&!down?"down":recovered?"get_up":justHurt?"hurt":null;
                if(cue!=null) PlayerActionNoise.For(transform).Emit(cue,transform.position);
            }
            if (dead != isDead || down != isDown) gesture = null;
            dead = isDead;
            down = isDown;
            wounded = isWounded;
            if (recovered) StartGesture("get_up", Length("get_up"));
            else if (justHurt) StartGesture("hurt", Length("hurt"));
        }

        public void ApplyMemberState(RoomMember member)
        {
            if (member == null) return;
            SetCondition(member.dead, member.down, member.wounded);
            SetEquipmentPose(member.held == "flashlight" && member.heldActive, member.held == "phone" && member.heldActive);
        }

        public bool ShowingRelease => (gesture is "drop" or "throw") && Time.time < gestureStart + .18f;

        public void AnimateHeldItem(Transform item, Vector3 origin, Quaternion rotation)
        {
            if (item == null) return;
            float progress = gesture != null ? Mathf.InverseLerp(gestureStart, gestureUntil, Time.time) : 0f;
            float pulse = Mathf.Sin(progress * Mathf.PI);
            Vector3 offset = gesture switch
            {
                "strike" => new Vector3(.06f, -.19f, .38f) * pulse,
                "throw" => new Vector3(.05f, .10f, progress * .36f) * pulse,
                "pick_up" or "drop" => new Vector3(0f, -.22f, .04f) * pulse,
                "hold" => new Vector3(0f, -.10f, -.08f) * (1f - progress),
                _ => Vector3.up * Mathf.Sin(Time.time * 3f) * .007f
            };
            item.localPosition = origin + offset;
            item.localRotation = rotation * Quaternion.Euler(-offset.y * 65f, offset.x * 140f, 0f);
        }

        public float Length(string action)
        {
            string id = Normalize(action);
            if (byAction.TryGetValue(id, out var clip)) return clip.length;
            return id switch
            {
                "strike" => .32f, "pick_up" => .58f, "drop" => .46f, "throw" => .65f, "hold" => .32f,
                "hurt" => .42f, "get_up" => .85f, "interact" => .55f, "assist" => .75f,
                "sit_down" or "stand_up" => .35f, "jump_start" => .16f, "jump_land" => .21f,
                _ => 0f
            };
        }

        public void ApplyConfirmedItemOrder(string operation, string previousHeld, string currentHeld)
        {
            SetHolding(IsHolding(currentHeld));
            switch (operation)
            {
                case "pick": PlayAction("pick_up"); break;
                case "throw": PlayAction("throw"); break;
                case "strike": PlayAction("strike"); break;
                case "drop": PlayAction("drop"); break;
                case "open":
                case "install_key": PlayAction("interact"); break;
                case "assist": PlayAction("assist"); break;
                case "hold" when previousHeld != currentHeld:
                    PlayAction(IsHolding(currentHeld) ? "hold" : "drop");
                    break;
            }
        }

        public void ApplyRemoteItemState(RoomState state, RoomMember member)
        {
            if (state == null || member == null) return;
            ApplyMemberState(member);
            if (ReferenceEquals(state, lastRemoteState)) return;
            lastRemoteState = state;
            string held = member.heldItem ?? member.held;
            bool first = remoteId != member.id || remoteRound != state.round || remoteId == null;
            if (first)
            {
                remoteRound = state.round;
                remoteId = member.id;
                lastImpact = 0;
                remoteInventory.Clear();
            }

            currentInventory.Clear();
            bool pickedUp = false;
            foreach (var item in state.items ?? Array.Empty<RoomItem>())
            {
                if (item == null || item.used || item.carrier != member.id || string.IsNullOrEmpty(item.id)) continue;
                currentInventory.Add(item.id);
                pickedUp |= !remoteInventory.Contains(item.id);
            }

            string release = null;
            int latest = lastImpact, latestRelease = lastImpact;
            foreach (var impact in state.impacts ?? Array.Empty<RoomImpact>())
            {
                if (impact == null || impact.sequence <= lastImpact) continue;
                latest = Math.Max(latest, impact.sequence);
                if (impact.sequence > latestRelease && impact.player == member.id && (impact.kind is "throw" or "drop" or "strike"))
                {
                    latestRelease = impact.sequence;
                    release = impact.kind;
                }
            }

            lastImpact = latest;
            SetHolding(IsHolding(held));
            if (!first && !member.dead && !member.down && !member.exited)
            {
                if (release != null) PlayAction(release);
                else if (remoteHeld != held && IsHolding(held)) PlayAction("hold");
                else if (remoteHeld != held) PlayAction("drop");
                else if (pickedUp) PlayAction("pick_up");
            }
            remoteHeld = held;
            remoteInventory.Clear();
            remoteInventory.UnionWith(currentInventory);
        }

        private static bool IsHolding(string item) => !string.IsNullOrEmpty(item) && item != "none";
        private static bool IsPriority(string action) => action is "death" or "jump_start" or "jump_air" or "jump_land";

        private void Update()
        {
            RestorePose();
            if (localView != null && !reportedPlayback)
            {
                reportedPlayback = true;
                if (!graph.IsValid())
                    Debug.LogWarning("Animation Player · " + ViewStatus, this);
                else if (incompatibleCatalogClips > 0)
                    Debug.LogWarning("Animation Player · Kiểm tra clip được gán. " + ViewStatus, this);
            }
            if (gesture != null && Time.time >= gestureUntil) gesture = null;
            string next = dead ? "death" : down ? "down" : gesture ??
                (holding && motion == "idle" && byAction.ContainsKey("hold_idle") ? "hold_idle" : motion);
            bool loop = !dead && (down || (gesture == null && motionLoop));
            float speed = dead || down ? 1f : gesture == null ? motionSpeed :
                gesture is "jump_start" or "jump_land"
                    ? Length(gesture) / Mathf.Max(.01f, gestureUntil - gestureStart)
                    : 1f;
            UpdateEquipmentLayer(!dead && !down && gesture == null && !IsPriority(next) &&
                next != "prone_idle" && next != "crawl");
            if (!byAction.TryGetValue(next, out var clip) && next == "backward" &&
                byAction.TryGetValue("walk", out clip))
                speed = -.65f;

            procedural = clip == null || !graph.IsValid();
            if (procedural)
            {
                // Keep a stable animated base when available, then apply the visual fallback.
                if (!byAction.TryGetValue("idle", out clip)) byAction.TryGetValue("walk", out clip);
                speed = 0f;
            }
            if (playing != next || restartRequested)
            {
                poseStart = Time.time;
                playing = next;
                restartRequested = false;
                if (clip != null && graph.IsValid()) SwitchTrack(clip, speed);
            }
            playingLoop = loop;

            if (!graph.IsValid()) return;
            if (track < 0)
            {
                graph.Evaluate(Time.deltaTime);
                return;
            }
            var playable = tracks[track];
            playable.SetSpeed(speed);
            double length = playable.GetAnimationClip().length;
            double time = playable.GetTime();
            double lastFrame = Math.Max(0, length - .0001);
            if (length > 0 && (time < 0 || (playingLoop ? time >= length : time > lastFrame)))
            {
                double clamped = playingLoop ? (time % length + length) % length : Math.Max(0, Math.Min(time, lastFrame));
                playable.SetTime(clamped);
                if (!playingLoop) playable.SetSpeed(0);
            }
            if (blend < 1f)
            {
                blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime / Mathf.Max(.001f, blendSeconds));
                mixer.SetInputWeight(track, blend);
                mixer.SetInputWeight(1 - track, 1f - blend);
            }
            graph.Evaluate(Time.deltaTime);
        }

        private void UpdateEquipmentLayer(bool allowed)
        {
            if (!layerMixer.IsValid()) return;
            string next = allowed && equipmentPose != null && byAction.ContainsKey(equipmentPose) ? equipmentPose : null;
            if (activeEquipmentPose != next)
            {
                if (equipmentPlayable.IsValid())
                {
                    graph.Disconnect(layerMixer, 1);
                    graph.DestroyPlayable(equipmentPlayable);
                }
                activeEquipmentPose = next;
                if (next != null)
                {
                    equipmentPlayable = AnimationClipPlayable.Create(graph, byAction[next]);
                    equipmentPlayable.SetApplyFootIK(false);
                    graph.Connect(equipmentPlayable, 0, layerMixer, 1);
                }
                layerMixer.SetInputWeight(1, next != null ? 1f : 0f);
            }
            if (next == null || !equipmentPlayable.IsValid()) return;
            float length = byAction[next].length;
            double time = equipmentPlayable.GetTime();
            if (length > 0f && time >= length) equipmentPlayable.SetTime(time % length);
        }

        private void SwitchTrack(AnimationClip clip, float speed)
        {
            int next = track < 0 ? 0 : 1 - track;
            if (tracks[next].IsValid())
            {
                graph.Disconnect(mixer, next);
                graph.DestroyPlayable(tracks[next]);
            }
            tracks[next] = AnimationClipPlayable.Create(graph, clip);
            tracks[next].SetApplyFootIK(false);
            if (speed < 0f) tracks[next].SetTime(Math.Max(0, clip.length - .0001));
            tracks[next].SetSpeed(speed);
            graph.Connect(tracks[next], 0, mixer, next);
            blend = track < 0 || blendSeconds <= 0f ? 1f : 0f;
            track = next;
            mixer.SetInputWeight(track, blend);
            mixer.SetInputWeight(1 - track, 1f - blend);
        }

        private void LateUpdate()
        {
            if (playing == null) return;
            if (!procedural)
            {
                if (!dead && !down && gesture == null && !IsPriority(playing) &&
                    playing != "hold_idle" && playing != "prone_idle" && playing != "crawl" &&
                    activeEquipmentPose == null)
                    PoseEquipmentOrCarry();
                return;
            }

            float age = Time.time - poseStart;
            float progress = gesture != null ? Mathf.InverseLerp(gestureStart, gestureUntil, Time.time) :
                motionLoop ? 0f : Mathf.Clamp01(age / Mathf.Max(.01f, Length(playing)));
            float pulse = Mathf.Sin(progress * Mathf.PI);
            switch (playing)
            {
                case "walk":
                case "run":
                case "backward":
                case "crawl":
                case "crouch_walk":
                    bool running = playing == "run";
                    bool crawling = playing == "crawl";
                    float swing = Mathf.Sin(age * (running ? 12f : 7f)) * (playing == "backward" ? -1f : 1f);
                    Tilt(crawling ? -pivotPosition.y * .5f : Mathf.Abs(swing) * .055f,
                        crawling ? 82f : running ? 8f : 2f, swing * 3f);
                    SwingLegs(swing * (running ? 37f : 25f));
                    if (!holding) SwingArms(swing * 24f);
                    break;
                case "sit":
                case "sit_down":
                case "stand_up":
                    float seated = playing == "sit" ? 1f : playing == "stand_up" ? 1f - progress : progress;
                    Tilt(-.38f * seated, 5f * seated, 0f);
                    Bone(HumanBodyBones.LeftUpperLeg, -60f * seated);
                    Bone(HumanBodyBones.RightUpperLeg, -60f * seated);
                    Bone(HumanBodyBones.LeftLowerLeg, 65f * seated);
                    Bone(HumanBodyBones.RightLowerLeg, 65f * seated);
                    break;
                case "prone_idle":
                case "down":
                case "death":
                    Tilt(-Mathf.Max(.24f, pivotPosition.y * .65f), playing == "prone_idle" ? 85f : -85f, 0f);
                    break;
                case "get_up":
                    Tilt(-.34f * (1f - progress), -82f * (1f - progress), 0f);
                    break;
                case "hurt":
                    Tilt(0f, -18f * pulse, 9f * pulse);
                    break;
                case "strike":
                    Tilt(-.06f * pulse, 27f * pulse, -10f * pulse);
                    Bone(HumanBodyBones.RightUpperArm, -108f * pulse);
                    Bone(HumanBodyBones.RightLowerArm, -24f * pulse);
                    break;
                case "assist":
                case "interact":
                    Tilt((playing == "assist" ? -.29f : -.04f) * pulse, 28f * pulse, 0f);
                    Bone(HumanBodyBones.RightUpperArm, -65f * pulse);
                    break;
                case "crouch":
                    Tilt(-.22f, 15f, 0f);
                    SwingLegs(12f);
                    break;
                case "jump_start":
                case "jump_air":
                case "jump_land":
                    Tilt(0f, -10f, 0f);
                    Bone(HumanBodyBones.LeftUpperLeg, -22f);
                    Bone(HumanBodyBones.RightUpperLeg, 13f);
                    SwingArms(22f);
                    break;
                case "pick_up":
                case "drop":
                    Tilt(-.22f * pulse, 28f * pulse, 0f);
                    Bone(HumanBodyBones.RightUpperArm, -48f * pulse);
                    Bone(HumanBodyBones.LeftUpperLeg, -21f * pulse);
                    Bone(HumanBodyBones.RightUpperLeg, -21f * pulse);
                    break;
                case "throw":
                    float throwPitch = progress < .42f ? Mathf.Lerp(0f, 36f, progress / .42f)
                        : Mathf.Lerp(-108f, 0f, (progress - .42f) / .58f);
                    Tilt(0f, 15f * pulse, -12f * pulse);
                    Bone(HumanBodyBones.RightUpperArm, throwPitch);
                    Bone(HumanBodyBones.RightLowerArm, 40f * pulse);
                    Bone(HumanBodyBones.Chest, 0f, -25f * pulse);
                    break;
                case "hold":
                    Tilt(0f, 4f * pulse, 0f);
                    PoseCarry(28f + 20f * pulse);
                    break;
                default:
                    Tilt(Mathf.Sin(age * 1.8f) * .012f, 0f, 0f);
                    break;
            }
            if (!dead && !down && gesture == null && !IsPriority(playing) &&
                playing != "prone_idle" && playing != "crawl" && activeEquipmentPose == null)
                PoseEquipmentOrCarry();
        }

        private void Tilt(float offset, float pitch, float roll)
        {
            if (modelPivot == null || modelPivot == transform) return;
            modelPivot.localPosition = pivotPosition + Vector3.up * offset;
            modelPivot.localRotation = pivotRotation * Quaternion.Euler(pitch, 0f, roll);
            pivotChanged = true;
        }

        private void SwingLegs(float swing)
        {
            Bone(HumanBodyBones.LeftUpperLeg, swing);
            Bone(HumanBodyBones.RightUpperLeg, -swing);
        }

        private void SwingArms(float swing)
        {
            Bone(HumanBodyBones.LeftUpperArm, -swing);
            Bone(HumanBodyBones.RightUpperArm, swing);
        }

        private void PoseEquipmentOrCarry()
        {
            if (equipmentPose == "phone")
            {
                Bone(HumanBodyBones.RightUpperArm, -37f);
                Bone(HumanBodyBones.RightLowerArm, -108f);
            }
            else if (equipmentPose == "flashlight") PoseCarry(61f);
            else if (holding) PoseCarry(24f);
        }

        private void PoseCarry(float lift)
        {
            Bone(HumanBodyBones.RightUpperArm, -lift, 0f, -10f);
            Bone(HumanBodyBones.RightLowerArm, -55f);
            Bone(HumanBodyBones.LeftUpperArm, -lift * .45f);
            Bone(HumanBodyBones.LeftLowerArm, -25f);
        }

        private void Bone(HumanBodyBones id, float pitch, float yaw = 0f, float roll = 0f)
        {
            if (!HasHumanoidAvatar(animator)) return;
            var bone = animator.GetBoneTransform(id);
            if (bone == null || bone == transform) return;
            posedBones.Add((bone, bone.localRotation));
            bone.localRotation *= Quaternion.Euler(pitch, yaw, roll);
        }

        private void RestorePose()
        {
            for (int i = posedBones.Count - 1; i >= 0; i--)
                if (posedBones[i].bone != null) posedBones[i].bone.localRotation = posedBones[i].rotation;
            posedBones.Clear();
            if (!pivotChanged || modelPivot == null) return;
            modelPivot.localPosition = pivotPosition;
            modelPivot.localRotation = pivotRotation;
            pivotChanged = false;
        }

        private void StopGraph()
        {
            if (graph.IsValid()) graph.Destroy();
            layerMixer = default;
            equipmentPlayable = default;
            activeEquipmentPose = null;
            if (equipmentMask != null) Destroy(equipmentMask);
            equipmentMask = null;
            if (animator != null && originalController != null)
                animator.runtimeAnimatorController = originalController;
            originalController = null;
            Array.Clear(tracks, 0, tracks.Length);
            track = -1;
            playing = null;
        }

        private void OnDisable()
        {
            RestorePose();
            StopGraph();
            gesture = null;
            lastRemoteState = null;
            remoteId = null;
            if (localPlayer == this) localPlayer = null;
        }

        public static string Normalize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            int separator = Math.Max(name.LastIndexOf('|'), name.LastIndexOf(':'));
            string id = name.Substring(separator + 1).Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
            return id switch
            {
                "stand" or "standing" or "standing_idle" => "idle",
                "walking" or "walk_forward" => "walk",
                "running" or "run_forward" => "run",
                "walk_backward" or "walking_backward" or "walking_backwards" or "walk_backwards" or "back_walk" => "backward",
                "jump" or "jump_loop" => "jump_air",
                "sitting" or "sit_idle" => "sit",
                "lying" or "lie" or "lie_down" or "idle_prone" => "prone_idle",
                "crawl_forward" => "crawl",
                "crouching" or "crouch_idle" => "crouch",
                "crouch_forward" => "crouch_walk",
                "pickup" or "pick" or "pick_up_object" => "pick_up",
                "throwing" or "throw_object" => "throw",
                "grab" or "take_in_hand" => "hold",
                "carrying" or "carry" => "hold_idle",
                "put_down" or "drop_item" or "drop_object" => "drop",
                _ => id
            };
        }
    }
}
