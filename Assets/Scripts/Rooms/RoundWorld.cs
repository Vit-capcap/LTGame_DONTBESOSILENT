using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Navigation;
using PressurePump.Player;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld : MonoBehaviour
    {
        private RoundContent content;
        private RoundMapAnchors anchors;
        private Map002 map2;
        private Map003 map3;
        private WorkerMotor motor;
        private Light torch;
        private Camera spectator;
        private RoundHunts hunt;
        private Map003TestBots map003Bots;
        private readonly Dictionary<string,GameObject> props=new Dictionary<string,GameObject>();
        private readonly HashSet<string> visibleProps = new HashSet<string>();
        private RoomItem[] lastPropsSnapshot;
        private string map003ItemProblem;
        private readonly Dictionary<string,GameObject> others=new Dictionary<string,GameObject>();
        private readonly Dictionary<Renderer,Material[]> avatarMaterials=new Dictionary<Renderer,Material[]>();
        private Material mapMarker;
        private readonly Dictionary<string,WorkerAnimations> anims=new Dictionary<string,WorkerAnimations>();
        private readonly Queue<RoomOrder> orders=new Queue<RoomOrder>();
        private bool started, busy, bag, terminal;
        private string status, selected;
        private int phoneMessageSequence;
        private string phoneNotice;
        private float phoneNoticeUntil;
        private float nextSend, nextExit, nextPlan, nextSpawn;
        internal Transform VoiceSource => motor != null && motor.isActiveAndEnabled ? motor.transform : null;
        internal Transform VoiceView => motor != null && motor.isActiveAndEnabled && motor.View != null
            ? motor.View.transform : spectator != null && spectator.isActiveAndEnabled ? spectator.transform : null;
        private RoomMember Local => RoomFlow.State?.players.FirstOrDefault(p => p != null && RoomFlow.IsMe(p.id));

        private IEnumerator Start()
        {
            content=RoundContent.Load();
            // Let the existing map finish its Start / procedural build.
            yield return null;
            anchors=InCurrentScene<RoundMapAnchors>().FirstOrDefault();
            map2=InCurrentScene<Map002>().FirstOrDefault();
            map3=InCurrentScene<Map003>().FirstOrDefault();
            if (map3 != null && (!RoomFlow.IsPlaying || RoomFlow.State?.map != "Map003")) yield break;
            foreach (var cam in InCurrentScene<Camera>())
            {
                cam.enabled=false;
                if(cam.TryGetComponent<AudioListener>(out var listener)) listener.enabled=false;
            }
            spectator=new GameObject("Camera theo dõi",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            spectator.transform.SetParent(transform, false);
            spectator.clearFlags=CameraClearFlags.SolidColor;
            spectator.backgroundColor=new Color(.08f,.1f,.12f);
            spectator.nearClipPlane=.08f;
            spectator.farClipPlane=650f;
            map3?.ConfigurePlayerVision(spectator);
            spectator.transform.SetPositionAndRotation(new Vector3(0, 3, -6), Quaternion.Euler(15, 0, 0));
            hunt=new RoundHunts(content,anchors,map2,map3);
            if(map3!=null)
            {
                var monsters = map3.transform.Find("Quái vật của trận");
                if (monsters != null) monsters.SetParent(map3.RuntimeActorGroup("Generated Monsters"), true);
                SetCursor(false);
                PrepareMap003Hud();
            }
            started=true;
        }

        private IEnumerable<T> InCurrentScene<T>() where T : Component
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (!root.activeInHierarchy) continue;
                foreach (var component in root.GetComponentsInChildren<T>())
                    yield return component;
            }
        }

        private void Update()
        {
            if (!started || terminal) return;
            var state = RoomFlow.State;
            if (state == null)
            {
                if (map3 != null && Time.unscaledTime >= nextSend)
                {
                    nextSend = Time.unscaledTime + 2f;
                    SetCursor(false);
                    terminal = SceneNavigation.TryGo(GameScene.MainHub, out status);
                }
                return;
            }
            if (map3 != null) GameAudioRuntime.ObserveRound(state, map003: true);
            if (state.phase is "result" or "waiting")
            {
                terminal=SceneNavigation.TryGo(state.phase=="result" ? GameScene.Result : GameScene.Lobby,out status);
                if (terminal && state.phase == "waiting" && map3 != null && motor == null && map003PreparationStarted > 0f)
                    Debug.LogWarning(map003StartupProblem ?? "Map003 chưa thể bắt đầu. Đã quay về phòng chờ.", this);
                SetCursor(false);
                return;
            }
            var me = Local;
            if (map3 != null && (!Map003PlanAccepted(state) || !map3.Ready ||
                (me == null || (!me.dead && !me.exited && !HasValidMap003Spawn(me)))))
            {
                PrepareMap003Plan(state);
                PollMap003Startup();
                DrawMap003Hud(state, me);
                return;
            }

            bool planReady = state.planReady || state.exit != null;
            if (map3 == null && RoomFlow.IsHost && !planReady && !busy && Time.unscaledTime >= nextPlan)
            {
                nextPlan = Time.unscaledTime + 2f;
                try
                {
                    var plan = BuildPlan();
                    if (plan != null) Queue(plan);
                    else if (string.IsNullOrEmpty(status)) status = "Chưa tìm được điểm sinh hoặc vị trí vật phẩm hợp lệ.";
                }
                catch (Exception error)
                {
                    nextPlan = Time.unscaledTime + 10f;
                    status = "Lỗi khi chuẩn bị điểm sinh. Kiểm tra Console.";
                    Debug.LogException(error, this);
                }
            }

            if (planReady && me?.p != null && motor == null && !me.dead && !me.exited &&
                Time.unscaledTime >= nextSpawn)
            {
                nextSpawn = Time.unscaledTime + 2f;
                try { Spawn(me); }
                catch (Exception error)
                {
                    status = "Không tạo được nhân vật. " + error.Message;
                    if (map3 != null) map003StartupProblem = status;
                    Debug.LogException(error, this);
                }
            }
            if (map3 != null && motor != null) map003StartupProblem = null;
            UpdateMap003Bots(state, planReady);
            if (!busy && (orders.Count > 0 || Time.unscaledTime >= nextSend))
            {
                nextSend = Time.unscaledTime + .25f;
                var order = orders.Count > 0 ? orders.Dequeue() : Snapshot();
                StartCoroutine(Send(order));
            }

            if (map3!=null && planReady)
            {
                map3.RefreshSharedKeyIndicators(state.keys);
                if (state.pump) map3.PlaySharedPump(state.map003PumpRemaining);
                map3.ApplyRoundLighting(state.seconds);
            }
            if (state.door)
            {
                if(anchors?.exitGate!=null) anchors.exitGate.SetActive(false);
                else if(map2!=null) map2.SetSharedDoor(true);
                if(map3!=null) map3.SetSharedDoor(true);
            }

            if(map3!=null)
            {
                ReceiveMap003Messages(state);
                PlayMap003Impacts(state);
            }
            UpdateProps(state);
            if (planReady)
            {
                if (RoomFlow.IsHost) hunt.Tick(state, Queue);
                else hunt.DrawRemote(state);
            }
            UpdateAvatars(state);
            if (me!=null)
            {
                if (me.dead || me.exited) Spectate(state,me);
                else Control(state,me);
            }
            if (motor != null) motor.GetComponent<AnimationPlayer>()?.ApplyMemberState(me);
            if(map3!=null) DrawMap003Hud(state,me);
        }

        private void Spawn(RoomMember me)
        {
            var position=RoomFlow.Vec(me.p);
            var prefab = content.playerPrefab;
            var prefabMotor = prefab != null ? prefab.GetComponent<WorkerMotor>() : null;
            if (map3 == null && prefab == null)
            {
                status = "Thiếu FactoryWorker_Player; chạy Tools > Pressure Pump > Chuẩn bị dự án.";
                return;
            }
            if (map3 == null && prefabMotor == null)
            {
                status = "Prefab thiếu WorkerMotor.";
                return;
            }
            Quaternion facing = Quaternion.identity;
            var spawns = map3?.SpawnPoints;
            if (spawns != null && me.slot >= 0 && me.slot < spawns.Count && spawns[me.slot] != null)
                facing = Quaternion.Euler(0f, spawns[me.slot].eulerAngles.y, 0f);
            WorkerMotor player = null;
            try
            {
                var selectedCharacter = map3?.CharacterSettings?.Find(me.outfit);
                bool useMapCharacter = map3 != null && (selectedCharacter?.prefab != null || prefabMotor == null ||
                    !prefabMotor.enabled || prefabMotor.View == null || !prefab.activeSelf);
                player = useMapCharacter ? CreateMap003Player(me, position, facing)
                    : Instantiate(prefab, position, facing).GetComponent<WorkerMotor>();
                if (map3 != null)
                {
                    if (player == null || player.View == null)
                        throw new InvalidOperationException("Nhân vật Map003 thiếu camera.");
                    player.transform.SetParent(map3.RuntimeActorGroup("Generated Players"), true);
                    foreach (var source in player.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
                    var animation = player.GetComponent<WorkerAnimations>() ??
                        player.gameObject.AddComponent<WorkerAnimations>();
                    animation.SetCharacter(selectedCharacter?.prefab != null ? selectedCharacter.id : me.outfit ?? "001");
                    player.ApplyMap003Controls(map3.Controls);
                    player.UseFirstPerson();
                    player.View.gameObject.SetActive(true);
                    player.View.enabled = true;
                    if (player.View.TryGetComponent(out AudioListener listener)) listener.enabled = true;
                    map3.ConfigurePlayerVision(player.View);
                }

                player.ResetView();
                player.InteractionPressed += Interact;
                var playerTorch = new GameObject("Đèn pin người chơi", typeof(Light)).GetComponent<Light>();
                playerTorch.transform.SetParent(player.View != null ? player.View.transform : player.transform, false);
                PlayerItemActionsCharaters.Current.ApplyFlashlight(playerTorch);
                playerTorch.enabled = false;
                map3?.SetPlayerLamp(playerTorch);
                map3?.SetMapCamera(player.View);
                if (map3 != null && player.View != null)
                    map003HeldView = player.View.gameObject.AddComponent<Map003HeldView>();
                motor = player;
                torch = playerTorch;
                SetSpectatorActive(false);
                if (map3 != null)
                {
                    bag = false;
                    map003Hud?.Open(Map003Hud.Page.Closed);
                    SetCursor(true);
                }
                status = null;
            }
            catch
            {
                if (player != null)
                {
                    player.gameObject.SetActive(false);
                    Destroy(player.gameObject);
                }
                map3?.SetPlayerLamp(null);
                SetSpectatorActive(true);
                SetCursor(false);
                throw;
            }
        }

        private void Control(RoomState state,RoomMember me)
        {
            if (motor==null) return;
            if (selected != null && !state.items.Any(item => item.id == selected && !item.used && item.carrier == me.id))
                selected = null;
            if (map3!=null)
            {
                if(map003Hud!=null)
                {
                    if(Pressed("closeGuide")) map003Hud.Open(Map003Hud.Page.Closed);
                }
                bag=map003Hud?.CurrentPage==Map003Hud.Page.Bag;
                motor.InputBlocked=map003Hud?.CurrentPage==Map003Hud.Page.Phone&&map003Hud.Typing;
                motor.UiPointerActive=map003Hud?.IsOpen==true;
            }
            else
            {
                if(Pressed("bag")) { bag=!bag; SetCursor(!bag); }
                motor.InputBlocked=bag;
            }
            motor.IsDown=me.down;
            if (map003HeldView != null)
            {
                int keyIndex = !me.down && me.held == "key" ? state.items.FirstOrDefault(item =>
                    item != null && !item.used && item.id == me.heldItem && item.carrier == me.id)?.keyIndex ?? 0 : 0;
                map003HeldView.Show(map3.ItemSettings, me.down ? null : me.held, keyIndex);
            }
            bool slippers=map3!=null?Map003ActiveEquipment(me,"slippers"):me.held=="slippers";
            float surface = PlayerMovementCharaters.Current.GroundMultiplier(
                map3 != null && map3.IsWading(motor.transform.position), slippers);
            motor.MoveMultiplier = (me.wounded ? (map3 != null ? Map003PlayerCondition.InjuryMultiplier : .68f) : 1f) * surface;
            motor.JumpHeightMultiplier=me.wounded ? (map3 != null ? Map003PlayerCondition.InjuryMultiplier : .6f) : 1f;
            if(map3!=null && !me.dead && !me.exited && !me.down)
                PlayerActionNoise.For(motor.transform).SampleMovement(motor.Motion,map3.IsWading(motor.transform.position),motor.transform.position);
            if(torch!=null) torch.enabled=!me.down&&(map3!=null?Map003ActiveEquipment(me,"flashlight"):me.held=="flashlight");
            bool closed=map003Hud?.IsOpen!=true;
            if(!me.down && map003Hud?.Typing!=true)
            {
                bool phonePage=map003Hud?.CurrentPage==Map003Hud.Page.Phone;
                if(map3!=null && (closed||bag||phonePage) && Pressed("stow"))
                    StowMap003Equipment();
                else
                {
                    if((bag&&Pressed("take")) || (!bag&&closed&&Pressed("interact"))) TakeNearest();
                    if((bag&&Pressed("use")) || (map3!=null&&(closed||phonePage)&&Pressed("quickUse"))) UseSelected();
                    if((bag||map3!=null&&closed) && Pressed("drop") && !string.IsNullOrEmpty(selected))
                        Queue(new RoomOrder{op="drop",item=selected,noise=PlayerAudioCharaters.Current.Noise("drop")});
                }
            }
            if (state.door && state.exit!=null && Time.unscaledTime>=nextExit &&
                Vector3.Distance(motor.transform.position,RoomFlow.Vec(state.exit))<2.7f)
            {
                nextExit=Time.unscaledTime+1;
                Queue(new RoomOrder{op="exit"});
            }
            if (RoomFlow.IsHost && state.test && map003Hud?.Typing!=true)
            {
                if (Pressed("testKeys")) Queue(new RoomOrder{op="test_keys"});
                if (Pressed("testDoor")) Queue(new RoomOrder{op="test_door"});
                if (Pressed("testWin")) Queue(new RoomOrder{op="test_win"});
                if (Pressed("testMonsters")) hunt.Paused=!hunt.Paused;
                if (Pressed("testLose")) Queue(new RoomOrder{op="test_lose"});
            }
        }

        private void Interact()
        {
            var s=RoomFlow.State;
            var self=Local;
            if(s==null || self==null || motor==null || bag || map003Hud?.IsOpen==true) return;
            Vector3 at=motor.transform.position;
            if (s.players.Any(p => p != null && p.down && p.p != null &&
                Vector3.Distance(RoomFlow.Vec(p.p), at) <= 2.5f))
            {
                Queue(new RoomOrder { op = "assist" });
                return;
            }
            if(map3!=null)
            {
                if(s.switchPoint!=null && Vector3.Distance(RoomFlow.Vec(s.switchPoint),at)<3.5f)
                {
                    if(!s.pump&&!s.door) Queue(new RoomOrder{op="open"});
                    return;
                }
                status="Đứng cạnh trạm bơm để lắp chìa.";
                return;
            }
            if(s.switchPoint!=null && Vector3.Distance(RoomFlow.Vec(s.switchPoint),at)<3.5f)
            {
                Queue(new RoomOrder{op="open"});
            }
            else TakeNearest();
        }

        private void TakeNearest()
        {
            if(motor==null) return;
            var at=motor.transform.position;
            var best=RoomFlow.State.items.Where(i=>RoomItem.IsOnGround(i) &&
                (map3 != null ? Map003PickupWithinReach(at, RoomFlow.Vec(i.p)) :
                    Vector3.Distance(at, RoomFlow.Vec(i.p)) < 2.4f)).OrderBy(i=>(at-RoomFlow.Vec(i.p)).sqrMagnitude).FirstOrDefault();
            if (best != null)
            {
                Queue(new RoomOrder { op = "pick", item = best.id, noise=PlayerAudioCharaters.Current.Noise("pick_up") });
            }
        }

        private static bool Map003PickupWithinReach(Vector3 player, Vector3 item)
        {
            Vector3 delta = player - item;
            return Mathf.Abs(delta.y) <= 2.5f && delta.x * delta.x + delta.z * delta.z <= 3.2f * 3.2f;
        }

        private void UseSelected()
        {
            if(map3!=null) UseMap003Equipment();
            else Queue(new RoomOrder{op="use",item=selected??"none"});
        }

        private void Queue(RoomOrder order)
        {
            if ((map3 == null || Map003PlanAccepted(RoomFlow.State)) &&
                orders.Count < 14 && !orders.Any(existing => existing.op == order.op && existing.item == order.item))
                orders.Enqueue(order);
            else if (map3 != null && order.op == "hit")
                hunt.CompleteMap003Hit(order, null);
        }

        private RoomOrder Snapshot()
        {
            var snap=new RoomOrder{op="sync"};
            if (motor!=null && Local!=null && !Local.dead && !Local.exited)
            {
                var at=motor.transform.position;
                string motion=motor.Motion;
                if (map3 == null)
                {
                    snap.noise = PlayerAudioCharaters.Current.Noise(motion);
                }
                else
                {
                    var noise=PlayerActionNoise.For(motor.transform);
                    snap.noise=noise.Noise;
                    if(snap.noise>0f) snap.noisePosition=RoomFlow.Vec(noise.Position);
                }
                snap.p=RoomFlow.Vec(at);
                snap.facing=RoomFlow.Vec(motor.View!=null?motor.View.transform.forward:motor.transform.forward);
                if(motor.View!=null)
                {
                    snap.camera=RoomFlow.Vec(motor.View.transform.position);
                    snap.verticalFov=motor.View.fieldOfView;
                    snap.aspect=motor.View.aspect;
                }
                snap.yaw=motor.transform.eulerAngles.y;
                snap.motion=motion;
            }
            if (RoomFlow.IsHost)
            {
                snap.monsters = hunt.Snapshot();
                if (map003Bots != null) snap.bots = map003Bots.Snapshot();
            }
            return snap;
        }

        private IEnumerator Send(RoomOrder order)
        {
            busy=true;
            string error = null;
            bool map003Hit = map3 != null && order.op == "hit";
            RoomState confirmedHit = null;
            try
            {
                if (order.op == "hit" && RoomFlow.IsHost)
                    yield return RoomFlow.Send(Snapshot(), value => error = value);
                if (map003Hit && RoomFlow.State?.players.Any(player =>
                    player != null && player.id == order.item && !player.dead && !player.exited) != true)
                    yield break;

                if (error == null)
                {
                    yield return RoomFlow.Send(order, value => error = value);
                    if (map003Hit && error == null) confirmedHit = RoomFlow.State;
                }
                if (error != null) status = error;
                else if (order.op != "sync") status = "";
            }
            finally
            {
                if (map003Hit) hunt.CompleteMap003Hit(order, confirmedHit);
                busy = false;
            }
        }

        private void Spectate(RoomState s,RoomMember me)
        {
            if(motor!=null && motor.gameObject.activeSelf)
            {
                motor.gameObject.SetActive(false);
                bag=false;
                map003Hud?.Open(Map003Hud.Page.Closed);
                SetCursor(false);
                SetSpectatorActive(true);
            }
            var target=s.players.FirstOrDefault(p=>p.id==s.host && !p.dead && !p.exited)
                ?? s.players.FirstOrDefault(p=>!p.dead && !p.exited);
            if(target?.p!=null)
            {
                var direction=target.facing!=null?RoomFlow.Vec(target.facing).normalized:Vector3.forward;
                if(direction.sqrMagnitude<.001f) direction=Vector3.forward;
                spectator.transform.SetPositionAndRotation(RoomFlow.Vec(target.p)+Vector3.up*1.58f,Quaternion.LookRotation(direction));
            }
        }

        private void SetSpectatorActive(bool on)
        {
            if(spectator==null) return;
            spectator.enabled=on;
            if(on) map3?.SetMapCamera(spectator);
            spectator.GetComponent<AudioListener>().enabled=on;
        }

        private void UpdateProps(RoomState s)
        {
            var items = s.items ?? Array.Empty<RoomItem>();
            if (lastPropsSnapshot != items)
            {
                lastPropsSnapshot = items;
                visibleProps.Clear();
                foreach (var item in items)
                    if (RoomItem.IsOnGround(item)) visibleProps.Add(item.id);
                foreach (var prop in props)
                    if (prop.Value != null && !visibleProps.Contains(prop.Key)) prop.Value.SetActive(false);

                if (map3 != null && items.Length == 0 && !s.pump && s.keys < 3)
                {
                    const string missingItems = "Máy chủ chưa gửi danh sách vật phẩm Map003.";
                    if (map003ItemProblem != missingItems) Debug.LogWarning(missingItems, this);
                    map003ItemProblem = missingItems;
                }
                else map003ItemProblem = null;
            }

            foreach (var item in items)
            {
                if (!RoomItem.IsOnGround(item)) continue;
                if (!props.TryGetValue(item.id, out var prop) || prop == null)
                {
                    if (map3 != null)
                    {
                        var itemSettings = map3.ItemSettings;
                        prop = itemSettings.CreateWorldPickup(item, itemSettings.RuntimeGroup(item.kind),
                            RoomFlow.Vec(item.p), map3).gameObject;
                    }
                    else
                    {
                        var spec = RoundItem(item.kind);
                        prop = spec?.prefab != null ? Instantiate(spec.prefab) :
                            Fallback(PrimitiveType.Cube, spec?.color ?? Color.yellow);
                        float size = spec?.size ?? .45f;
                        prop.transform.localScale *= item.chest ? size * 2f : size;
                        if (spec?.prefab != null) ApplyVisual(prop, spec.materialOverride, spec.tintPrefab, spec.color);
                    }
                    props[item.id] = prop;
                }

                Vector3 floor = RoomFlow.Vec(item.p);
                float lift = map3 != null ? map3.PickupLift(floor) : item.chest ? .43f : .26f;
                Vector3 at = floor + Vector3.up * lift;
                if (map3 != null && map003Throws.TryGetValue(item.id, out var flight))
                    at = PlayerItemActionsCharaters.Current.ThrowPosition(flight.origin, at,
                        Mathf.Clamp01((Time.unscaledTime - flight.started) / Map003ThrowSeconds));
                prop.transform.position = at;
                if (!prop.activeSelf) prop.SetActive(true);
            }
        }

        private void UpdateAvatars(RoomState s)
        {
            foreach(var p in s.players)
            {
                if(RoomFlow.IsMe(p.id) || p.p==null) continue;
                if(!others.TryGetValue(p.id,out var avatar))
                {
                    avatar=map3!=null?BuildMap003Avatar(p):null;
                    if (avatar == null)
                    {
                        if (content.avatarPrefab != null) avatar = Instantiate(content.avatarPrefab);
                        else if (map3 != null) avatar = CreateMap003StandIn(p);
                        else avatar = Fallback(PrimitiveType.Capsule, new Color(.56f, .43f, .28f));
                    }
                    if (map3 != null)
                    {
                        avatar.transform.SetParent(map3.RuntimeActorGroup("Generated Players"), true);
                        foreach (var source in avatar.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
                        avatar.transform.position = RoomFlow.Vec(p.p);
                        if (p.bot)
                        {
                            foreach (var control in avatar.GetComponentsInChildren<WorkerMotor>(true)) control.enabled = false;
                            foreach (var camera in avatar.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                            foreach (var listener in avatar.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                            foreach (var light in avatar.GetComponentsInChildren<Light>(true)) light.enabled = false;
                            foreach (var collider in avatar.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                        }
                    }
                    others[p.id]=avatar;
                    if (map3 != null) Map003RoomPropLighting.Attach(avatar.transform, map3, false, false, Color.white);
                    anims[p.id]=avatar.GetComponent<WorkerAnimations>();
                    if (map3 != null)
                    {
                        var character = map3.CharacterSettings?.Find(p.outfit);
                        anims[p.id]?.SetCharacter(character?.prefab != null ? character.id : p.outfit ?? "001");
                    }
                    if (map3 == null)
                        foreach(var renderer in avatar.GetComponentsInChildren<Renderer>(true))
                            avatarMaterials[renderer]=renderer.sharedMaterials;
                }
                avatar.SetActive(!p.exited);
                if(!avatar.activeSelf) continue;
                RoomBotMove localBot = p.bot ? map003Bots?.Preview(p.id) : null;
                Vector3 position = RoomFlow.Vec(localBot?.p ?? p.p);
                float yaw = localBot?.yaw ?? p.yaw;
                string motion = localBot?.motion ?? p.motion;
                avatar.transform.position = Vector3.Lerp(avatar.transform.position, position, Time.deltaTime * 12);
                avatar.transform.rotation = Quaternion.Euler(0, yaw, 0);
                if (map3 == null) SetMapOutline(avatar,p);
                var driver = anims[p.id];
                var animation = driver?.Driver ?? avatar.GetComponent<AnimationPlayer>();
                if (animation == null)
                    animation = AnimationPlayer.Attach(avatar, avatar.GetComponentInChildren<Animator>(true), null,
                        characterId: map3 != null ? p.outfit ?? "001" : null);
                animation.ApplyRemoteItemState(s, p);
                animation.Drive(motion ?? "idle");
                if(map3!=null && !p.dead && !p.down && !p.exited)
                    PlayerActionNoise.For(avatar.transform).SampleMovement(motion ?? "idle",
                        map3.IsWading(avatar.transform.position),avatar.transform.position);
            }
        }

        private void SetMapOutline(GameObject avatar, RoomMember player)
        {
            var me = Local;
            var view = motor != null ? motor.View : null;
            bool reveal = me != null && !me.dead && !me.exited && view != null &&
                me.held == "map" && !SeeNormally(view, RoomFlow.Vec(player.p) + Vector3.up);
            Material marker = reveal ? GetTeamMapMaterial(false, false) : null;
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
            {
                if (!avatarMaterials.TryGetValue(renderer, out var saved)) continue;
                var current = renderer.sharedMaterial;
                if (marker != null && current != marker)
                {
                    var silhouette = new Material[saved.Length];
                    for (int i = 0; i < silhouette.Length; i++) silhouette[i] = marker;
                    renderer.sharedMaterials = silhouette;
                }
                else if (marker == null && current != null && current == mapMarker)
                {
                    renderer.sharedMaterials = saved;
                }
            }
        }

        private bool SeeNormally(Camera view,Vector3 point)
        {
            Vector3 vp=view.WorldToViewportPoint(point);
            return vp.z>0 && vp.x>=0 && vp.x<=1 && vp.y>=0 && vp.y<=1 &&
                Vector3.Distance(view.transform.position,point)<content.mapRevealDistance &&
                !Physics.Linecast(view.transform.position,point,content.visibilityLayers,QueryTriggerInteraction.Ignore);
        }

        private void UpdateMap003Bots(RoomState state, bool planReady)
        {
            if (map3?.Ready != true || !planReady || !RoomFlow.IsHost)
            {
                map003Bots?.Dispose();
                map003Bots = null;
                return;
            }
            if (map003Bots == null && state.players.Any(player => player?.bot == true))
                map003Bots = new Map003TestBots(map3, transform, state.seed);
            map003Bots?.Tick(state);
        }

        private void OnDestroy()
        {
            map003Bots?.Dispose();
            if(mapMarker!=null)Destroy(mapMarker);
            ReleaseMap003Map();
        }

        private RoomOrder BuildPlan()
        {
            var s=RoomFlow.State;
            if (s.map=="Map003")
            {
                if (map3?.Ready!=true)
                {
                    status="Map003 chưa dựng đủ địa hình. Kiểm tra GameObject Map003 và Console.";
                    return null;
                }
                return map3.BuildSharedPlan(s.seed);
            }
            var rng=new System.Random(s.seed);
            Vector3 center = Vector3.zero;
            const float half = 24f;
            var spawns = BuildSpawnCandidates(center);
            if (spawns.Count < 4) return null;
            var locations = Anchors(anchors?.itemSpawns);
            if(locations.Count==0 && map2!=null)
            {
                locations.AddRange(map2.SharedItems.Where(x=>x!=null).Select(x=>x.position));
                locations.AddRange(map2.PatrolRoutes.SelectMany(route=>route.Where(p=>p!=null)).Select(p=>p.position));
            }
            if(locations.Count==0 && map3!=null)
                locations.AddRange(map3.Rooms.Where(x=>x!=null&&x.keyPoint!=null).Select(x=>x.keyPoint.position));
            if (locations.Count == 0)
                for (int i = 0; i < 24; i++)
                    locations.Add(Ground(center+new Vector3((float)(rng.NextDouble()*2-1)*half,0,(float)(rng.NextDouble()*2-1)*half)));
            locations=locations.OrderBy(_=>rng.Next()).ToList();
            var exit=anchors?.exit ?? map3?.SharedExit ?? map2?.SharedExit;
            var button=anchors?.switchPoint ?? map3?.SharedSwitch ?? map2?.SharedSwitch;
            var request=new RoomOrder{op="plan",spawns=spawns.Select(RoomFlow.Vec).ToArray(),
                exit=RoomFlow.Vec(exit!=null?exit.position:Ground(center+Vector3.forward*half)),
                switchPoint=RoomFlow.Vec(button!=null?button.position:Ground(center+Vector3.forward*(half-5)+Vector3.right*2)),
                pumpSeconds=anchors!=null && anchors.pumpSeconds>=0 ? anchors.pumpSeconds : map3?.SharedPumpDuration??0};
            var items=new List<RoomItem>();
            for (int i = 0; i < 3; i++) Add("key", content.keysInChests);
            for(int i=1;i<=6;i++)
            {
                string id="mission"+i;
                for(int k=0;k<Mathf.Clamp(RoundItem(id)?.count??1,1,6)&&items.Count<70;k++) Add(id);
            }
            foreach(string kind in new[]{"coin","flashlight","phone","stick","slippers","map"})
                for(int k=0;k<Mathf.Clamp(RoundItem(kind)?.count??1,0,12)&&items.Count<80;k++) Add(kind);
            request.items=items.ToArray();
            return request;

            void Add(string id, bool chest = false)
            {
                Vector3 position=locations[items.Count%locations.Count];
                if(items.Count>=locations.Count) position+=new Vector3(.55f*(items.Count/locations.Count),0,.65f);
                items.Add(new RoomItem{kind=id,p=RoomFlow.Vec(position),chest=chest,amount=RoundItem(id)?.value??5});
            }
        }

        private List<Vector3> BuildSpawnCandidates(Vector3 center)
        {
            var points = new List<Vector3>();
            foreach (var position in Anchors(anchors?.playerSpawns)) Add(position);
            if (points.Count < 4 && map2?.SpawnPoints != null)
                foreach (var position in map2.SpawnPoints.Where(p => p != null)) Add(position.position);
            if (points.Count < 4 && map3?.SpawnPoints != null)
                foreach (var position in map3.SpawnPoints.Where(p => p != null)) Add(position.position);

            // Map003 dùng cụm điểm an toàn trên cùng tầng. Bổ sung điểm quanh cụm nếu có sàn và đủ chỗ đứng.
            if (points.Count < 4 || map3 != null && Anchors(anchors?.playerSpawns).Count == 0)
            {
                Vector3[] origins = points.Count == 0 ? new[] { center } : points.ToArray();
                const float spacing = 2f;
                foreach (var origin in origins)
                {
                    for (int i = 0; i < 16 && points.Count < 12; i++)
                    {
                        float angle = i * Mathf.PI * .25f;
                        float radius = spacing * (i < 8 ? 1f : 2f);
                        Vector3 probe = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                        if (!Physics.Raycast(probe + Vector3.up * 1.1f, Vector3.down, out var hit, 2.4f,
                            ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .65f) continue;
                        Vector3 position = hit.point + Vector3.up * .075f;
                        if (Physics.CheckCapsule(position + Vector3.up * .42f, position + Vector3.up * 1.48f,
                            .33f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        Add(position);
                    }
                }
            }
            return points;

            void Add(Vector3 position)
            {
                if (points.Count < 16 && points.All(other => (other - position).sqrMagnitude > .75f * .75f))
                    points.Add(position);
            }
        }

        private RoundContent.Item RoundItem(string id) =>
            map3?.ItemSettings.Find(id) ?? Array.Find(anchors?.itemsOverride??Array.Empty<RoundContent.Item>(),p=>p!=null&&p.id==id)??content.Find(id);
        private static List<Vector3> Anchors(Transform[] list) =>
            (list??Array.Empty<Transform>()).Where(p=>p!=null).Select(p=>p.position).ToList();

        private static Vector3 Ground(Vector3 target)
        {
            return Physics.Raycast(target+Vector3.up*1.6f,Vector3.down,out var hit,4f,
                ~0,QueryTriggerInteraction.Ignore)
                ? hit.point+Vector3.up*.06f : target+Vector3.up*.07f;
        }

        internal static GameObject Fallback(PrimitiveType shape,Color color)
        {
            var g=GameObject.CreatePrimitive(shape);
            var collider=g.GetComponent<Collider>(); if(collider!=null) collider.enabled=false;
            var block=new MaterialPropertyBlock(); block.SetColor("_BaseColor",color);block.SetColor("_Color",color);
            g.GetComponent<Renderer>().SetPropertyBlock(block);
            return g;
        }

        internal static void ApplyVisual(GameObject root,Material material,bool tint,Color color)
        {
            var block=new MaterialPropertyBlock();
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if(material!=null)
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++) materials[i]=material;
                    renderer.sharedMaterials=materials;
                }
                if(!tint) continue;
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor",color);
                block.SetColor("_Color",color);
                renderer.SetPropertyBlock(block);
                block.Clear();
            }
        }

        private static void SetCursor(bool locked)
        {
            Cursor.lockState=locked?CursorLockMode.Locked:CursorLockMode.None; Cursor.visible=!locked;
        }

        private bool Pressed(string action)
        {
            if (map3 != null)
            {
                var keys = SharedPlayerInput.Bindings;
                KeyCode mapKey = action switch
                {
                    "take" or "interact" => keys.pickup,
                    "use" or "quickUse" => keys.useItem,
                    "drop" => keys.drop,
                    "stow" => keys.stow,
                    _ => KeyCode.None
                };
                if (action is "take" or "interact" or "use" or "quickUse" or "drop" or "stow")
                    return SharedPlayerInput.Down(mapKey);
            }
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            return action switch
            {
                "bag"=>k.tabKey.wasPressedThisFrame,"take"=>k.cKey.wasPressedThisFrame,
                "interact"=>k.eKey.wasPressedThisFrame,"use"=>k.aKey.wasPressedThisFrame,"drop"=>k.bKey.wasPressedThisFrame,
                "controls"=>k.f1Key.wasPressedThisFrame,"rules"=>k.f2Key.wasPressedThisFrame,
                "mission"=>k.f3Key.wasPressedThisFrame,"mic"=>k.mKey.wasPressedThisFrame,
                "closeGuide"=>k.escapeKey.wasPressedThisFrame || (map3==null && k.backspaceKey.wasPressedThisFrame),"quickUse"=>k.fKey.wasPressedThisFrame,
                "testKeys"=>k.f6Key.wasPressedThisFrame,"testDoor"=>k.f7Key.wasPressedThisFrame,
                "testWin"=>k.f8Key.wasPressedThisFrame,"testMonsters"=>k.f9Key.wasPressedThisFrame,"testLose"=>k.f10Key.wasPressedThisFrame,_=>false
            };
#elif ENABLE_LEGACY_INPUT_MANAGER
            var key=action switch
            {
                "bag"=>KeyCode.Tab,"take"=>KeyCode.C,"interact"=>KeyCode.E,
                "use"=>KeyCode.A,"drop"=>KeyCode.B,"controls"=>KeyCode.F1,"rules"=>KeyCode.F2,
                "mission"=>KeyCode.F3,"mic"=>KeyCode.M,"quickUse"=>KeyCode.F,"testKeys"=>KeyCode.F6,"testDoor"=>KeyCode.F7,
                "testWin"=>KeyCode.F8,"testMonsters"=>KeyCode.F9,"testLose"=>KeyCode.F10,_=>KeyCode.None
            };
            if (action == "closeGuide") return Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Escape);
            return key!=KeyCode.None&&Input.GetKeyDown(key);
#else
            return false;
#endif
        }

        private void ReceiveMap003Messages(RoomState state)
        {
            var latest=state.chat?.LastOrDefault(message=>message!=null);
            if(latest==null || latest.sequence<=phoneMessageSequence) return;
            phoneMessageSequence=latest.sequence;
            phoneNotice=$"{latest.from} · {latest.text}";
            phoneNoticeUntil=Time.unscaledTime+7f;
        }

        private void OnGUI()
        {
            if(!started || RoomFlow.State==null) return;
            var s=RoomFlow.State;var me=Local;
            if(map3!=null)
            {
                if(Map003ActiveEquipment(me,"map") && !me.dead && !me.exited && motor?.View!=null && map003Hud?.IsOpen!=true)
                    DrawMap003TeamMap(s,me);
                return;
            }
            GUILayout.BeginArea(new Rect(14,14,Mathf.Min(540,Screen.width-28),Screen.height-28));
            string gate=s.door?"Cửa đã mở":s.pump?"Đang chạy bơm":"Cửa chưa mở";
            GUILayout.Box($"Phòng {s.code} ·  Chìa khóa {s.keys}/3 · {gate}");
            if(me!=null && !me.dead && !me.exited)
            {
                if(s.test && RoomFlow.IsHost) GUILayout.Box("TEST: F6 thu đồ · F7 mở cửa · F8 thắng · F9 tạm dừng quái · F10 thua");
                if(me.mission?.Length>0)
                    GUILayout.Box("Nhiệm vụ: " + string.Join(" · ",me.mission.Select(id=>
                        content.NameOf(id)+(s.items.Any(i=>i.carrier==me.id&&i.kind==id)?" ✓":""))));
                GUILayout.Label("E: nhặt    R: công tắc / đỡ    Tab: túi đồ");
                if(RoomVoice.Current!=null && RoomVoice.Current.Available) GUILayout.Label(RoomVoice.Current.Status);
                if(bag)
                {
                    var stacks = s.items.Where(item => !item.used && item.carrier == me.id).GroupBy(item => item.kind);
                    GUILayout.Label("TÚI ĐỒ · A dùng/tắt · B thả · C nhặt");
                    if (GUILayout.Button("None")) { selected = null; UseSelected(); }
                    foreach (var stack in stacks)
                    {
                        var item = stack.FirstOrDefault(copy => copy.id == selected) ?? stack.First();
                        var icon = RoundItem(item.kind)?.icon;
                        string label = $"{(RoundItem(item.kind)?.label ?? content.NameOf(item.kind))} ×{stack.Count()}" +
                            (me.held == item.kind ? " · đang dùng" : "");
                        var caption = icon != null ? new GUIContent(label, icon.texture) : new GUIContent(label);
                        if (GUILayout.Toggle(selected == item.id, caption)) selected = item.id;
                    }
                    GUILayout.BeginHorizontal();
                    if(GUILayout.Button("Dùng / tắt"))UseSelected();
                    if(GUILayout.Button("Thả")&&selected!=null)Queue(new RoomOrder{op="drop",item=selected,noise=PlayerAudioCharaters.Current.Noise("drop")});
                    if(GUILayout.Button("Nhặt"))TakeNearest();
                    GUILayout.EndHorizontal();
                }
            }
            else if(me!=null) GUILayout.Box(me.dead?"Đã chết · Theo dõi đồng đội":"Đã tới cửa · Chờ đồng đội");
            if(!string.IsNullOrEmpty(status)) GUILayout.Box(status);
            GUILayout.EndArea();
            if(me?.held=="map" && !me.dead && !me.exited && motor?.View!=null) DrawMap(s,me);
        }

        private void DrawMap(RoomState s,RoomMember me)
        {
            var view=motor.View;
            foreach(var p in s.players)
            {
                if(p.id==me.id||p.p==null||p.dead||p.exited)continue;
                var target=RoomFlow.Vec(p.p)+Vector3.up*1.3f;
                var pt=view.WorldToScreenPoint(target);
                bool seen=SeeNormally(view,target);
                if(pt.z>0 && pt.x>=0 && pt.x<=Screen.width && pt.y>=0 && pt.y<=Screen.height)
                {
                    if(seen || mapMarker!=null) continue;
                    Color old=GUI.color;GUI.color=Color.white;
                    GUI.Label(new Rect(pt.x-40,Screen.height-pt.y-18,100,24),"◆ "+p.name);
                    GUI.color=old;
                }
                else
                {
                    var direction=(RoomFlow.Vec(p.p)-motor.transform.position).normalized;
                    float side=Vector3.Dot(direction,view.transform.right);
                    float front=Vector3.Dot(direction,view.transform.forward);
                    float angle=Mathf.Atan2(side,front);
                    GUI.Label(new Rect(Screen.width-104+Mathf.Sin(angle)*65,105-Mathf.Cos(angle)*60,72,22),"◆ "+p.slot);
                }
            }
        }
    }
}
