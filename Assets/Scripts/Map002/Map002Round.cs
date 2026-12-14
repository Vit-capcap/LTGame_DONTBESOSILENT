using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Auth;
using PressurePump.Hub;
using PressurePump.Items;
using PressurePump.Navigation;
using PressurePump.Player;
using PressurePump.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PressurePump.MapTwo
{
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Map002Stage),typeof(Map002Rules),typeof(Map002Hud))]
    public sealed class Map002Round : MonoBehaviour
    {
        public Camera gameplayCamera;
        [SerializeField] private string previewAnimationCharacterId;
        private Map002Stage stage;
        private Map002Rules rules;
        private Map002Hud hud;
        private Map002Player player;
        private Map002Hunt hunt;
        private Map002TestBots bots;
        private Map002HeldView heldView;
        private Map002ActionAudio actionAudio;
        private readonly Dictionary<string,int> remoteSoundVersions=new Dictionary<string,int>();
        private readonly Dictionary<string,(RoomImpact impact,float begins)> flights=
            new Dictionary<string,(RoomImpact,float)>();
        private int impactSequence;
        private float nextStrike;
        private Map002Solo solo;
        private Transform actors;
        private Transform generatedItems;
        private float nextPickupLabels;
        private readonly Dictionary<string,(Vector3 plan, Vector3 visual)> pickupPositions =
            new Dictionary<string,(Vector3, Vector3)>();
        private bool busy,closing,initialized,online,resultDrawn;
        private float retryAt,nextSync,nextPlan,nextHud,nextExit,nextNavigation;
        private string status;
        private Map002Hud.Page page;
        private readonly Queue<RoomOrder> orders=new Queue<RoomOrder>();
        private readonly Dictionary<string,GameObject> items=new Dictionary<string,GameObject>();
        private readonly HashSet<string> renderedChests=new HashSet<string>();
        private readonly Dictionary<string,TextMesh> pickupLabels=new Dictionary<string,TextMesh>();
        private readonly Dictionary<string,Vector3> pickupCenters=new Dictionary<string,Vector3>();
        private readonly Dictionary<string,Map002Avatar> remote=new Dictionary<string,Map002Avatar>(StringComparer.OrdinalIgnoreCase);
        private readonly RaycastHit[] visibilityHits=new RaycastHit[16];
        private int lastPhoneSequence;
        private float phoneNoticeUntil;
        private string phoneNotice;
        private readonly Queue<string> goalNotices=new Queue<string>();
        private int announcedStations;
        private bool announcedDoor;
        private string goalNotice;
        private float goalNoticeUntil;
        private MainHubCharacterCatalog catalog;
        private Material markerMaterial;
        private RoomState State=>online?RoomFlow.State:solo?.State;
        private RoomMember Local=>(State?.players??Array.Empty<RoomMember>()).FirstOrDefault(p=>
            Map002Rules.Same(p?.id,online?RoomFlow.Me:"solo"));
        private bool Host=>!online || Map002Rules.Same(State?.host,RoomFlow.Me);
        private float nextVoiceNoise;
        internal Transform VoiceSource => Alive ? player.transform : null;

        private bool Alive=>player!=null&&player.isActiveAndEnabled&&Map002Rules.Active(Local)&&State?.phase=="playing";

        private void Start()
        {
            // RoomFlow của dự án có thể tạo bộ điều phối dùng chung khi sceneLoaded.
            foreach(var root in gameObject.scene.GetRootGameObjects())
                foreach(var old in root.GetComponentsInChildren<RoundWorld>(true))
                {
                    old.enabled=false;
                    Destroy(old);
                }

            stage=GetComponent<Map002Stage>(); rules=GetComponent<Map002Rules>(); hud=GetComponent<Map002Hud>();
            actionAudio=GetComponent<Map002ActionAudio>();
            if(actionAudio==null) actionAudio=gameObject.AddComponent<Map002ActionAudio>();
            hud.Build(this);
            Map002Input.CursorMode(false);
            const string mapId="Map002";
            online=RoomFlow.State?.map==mapId && RoomFlow.State.phase=="playing";
#if UNITY_EDITOR
            bool startPreviewRound=!online && rules.quickSoloInEditor;
#endif
            try
            {
                stage.Build();
#if UNITY_EDITOR
                if(startPreviewRound) solo=new Map002Solo(rules,stage);
#endif
                actors = Map002Stage.Group(transform, Map002Stage.PlayersMonstersName);
                generatedItems=Map002Hierarchy.ItemRoot(transform);
                Map002Hierarchy.CreatePickupGroups(generatedItems);
                Map002Hierarchy.DecorationGroup(generatedItems);
                catalog=AnimationPlayerCharacters.ResolveCharacterCatalog(rules.characterCatalog);
                if(gameplayCamera==null)
                {
                    gameplayCamera=new GameObject("Camera người chơi",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
                    gameplayCamera.transform.SetParent(transform,false);
                }
                UseOnlyGameplayCamera();
                gameplayCamera.clearFlags=CameraClearFlags.SolidColor;
                gameplayCamera.backgroundColor=stage.FogColor;
                gameplayCamera.nearClipPlane=.055f; gameplayCamera.farClipPlane=Mathf.Max(250,stage.Extent*1.5f);
                gameplayCamera.fieldOfView=67;
                heldView=gameplayCamera.gameObject.AddComponent<Map002HeldView>();
                gameplayCamera.orthographic=false;
                var fixedCamera=stage.Spawn(0)+Vector3.up*1.65f;
                gameplayCamera.transform.SetPositionAndRotation(fixedCamera,Quaternion.Euler(9,48,0));
                stage.BindRoundCamera(gameplayCamera);
                hunt=stage.Monsters;
                hunt.Initialize(stage,actors,State?.seed??rules.soloSeed);
                initialized=true;
                if(!online && solo==null) status=$"Vào {mapId} từ Lobby để bắt đầu trận.";
            }
            catch(Exception error)
            {
                status=$"{mapId} chưa dựng được. Xem lỗi đầu tiên trong Console.";
                Debug.LogException(error,this);
            }
            Redraw();
        }

        private void Update()
        {
            if(closing || !initialized) return;
            var state=State;
            if(state==null) { DeactivatePlayer(); RedrawLimited(); return; }
            GameAudioRuntime.ObserveRound(state, map003: false, solo: !online);
            if(state.phase=="result")
            {
                DeactivatePlayer();
                if(!resultDrawn)
                {
                    resultDrawn=true;
                    Redraw();
                }
                else RedrawLimited();
                if(online && !hud.DeathNoticeJustAppeared && Time.unscaledTime>=nextNavigation)
                {
                    nextNavigation=Time.unscaledTime+1.5f;
                    closing=SceneNavigation.TryGo(GameScene.Result,out status);
                }
                return;
            }
            if(online && state.phase=="waiting")
            {
                if(Time.unscaledTime>=nextNavigation)
                {
                    nextNavigation=Time.unscaledTime+1.5f;
                    closing=SceneNavigation.TryGo(GameScene.Lobby,out status);
                }
                RedrawLimited();
                return;
            }
            if(!state.planReady)
            {
                PrepareOnlineRound(state);
                RedrawLimited();
                return;
            }

            ReadPhoneNotice(state);
            TrackObjectiveNotices(state);
            stage.ApplyRoundClock(solo!=null?solo.ElapsedSeconds:state.seconds);
            PlayRoundSounds(state);
            RenderItems(state);
            var me=Local;
            if(me?.p!=null && Map002Rules.Active(me) && player==null && Time.unscaledTime>=retryAt)
            {
                retryAt=Time.unscaledTime+2;
                try { Spawn(me); }
                catch(Exception e) { status="Không tạo được nhân vật. Kiểm tra prefab hoặc Console."; Debug.LogException(e,this); }
            }
            if(Alive)
            {
                player.MovementBlocked=page==Map002Hud.Page.Phone&&hud.PhoneInputFocused;
                player.UiPointerActive=page!=Map002Hud.Page.Closed;
                player.Equipped=me.heldActive?me.held:null;
                HandleKeys(state);
                if(state.door && stage.GatePassable && Time.unscaledTime>=nextExit &&
                    Map002Rules.Near(Map002Rules.Vec(player.transform.position),state.exit,1.2f))
                {
                    nextExit=Time.unscaledTime+1.15f;
                    Queue(new RoomOrder{op="exit"});
                }
            }
            else if(me?.dead==true || me?.exited==true)
            {
                DeactivatePlayer();
                Spectate(state,me);
            }
            stage.ShowProgress(state.machineMask,state.door);
            if (player != null) player.GetComponent<AnimationPlayer>()?.ApplyMemberState(me);
            heldView.Show(stage,Alive?HeldItem():null);
            if(Host)
            {
                if(online&&(state.players?.Any(member=>member?.bot==true)??false))
                {
                    bots??=new Map002TestBots(stage,state.seed);
                    bots.Tick(state);
                }
                hunt.Host(state,Queue);
            }
            else
            {
                bots=null;
                hunt.Remote(state.monsters);
            }
            if(solo!=null)
            {
                solo.Update(Snapshot());
                if (orders.Count > 0)
                {
                    var action = orders.Dequeue();
                    string previous = Local?.heldItem ?? Local?.held;
                    status = solo.Act(action);
                    if (string.IsNullOrEmpty(status) && Alive)
                        AnimationPlayer.Local?.ApplyConfirmedItemOrder(action.op, previous, Local?.heldItem ?? Local?.held);
                }
            }
            else if(!busy && (orders.Count>0||Time.unscaledTime>=nextSync))
            {
                nextSync=Time.unscaledTime+.23f;
                bool hasAction=orders.Count>0;
                var order=hasAction?orders.Dequeue():Snapshot();
                StartCoroutine(Submit(order,hasAction));
            }
            RenderPlayers(state);
            RedrawLimited();
        }

        private void PrepareOnlineRound(RoomState state)
        {
            if(!online||busy) return;
            float now=Time.unscaledTime;
            if(Host&&now>=nextPlan)
            {
                nextPlan=now+2;
                try
                {
                    StartCoroutine(Submit(rules.Plan(stage,state.seed),false));
                }
                catch(Exception error)
                {
                    status=error.Message;
                    nextPlan=now+10;
                    Debug.LogException(error,stage);
                }
                return;
            }
            if(!Host&&now>=nextSync)
            {
                nextSync=now+.45f;
                StartCoroutine(Submit(new RoomOrder{op="sync"},false));
            }
        }

        private void UseOnlyGameplayCamera()
        {
            foreach(var root in gameObject.scene.GetRootGameObjects())
            {
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))
                    if(camera!=gameplayCamera) camera.enabled=false;
                foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))
                    listener.enabled=listener.gameObject==gameplayCamera.gameObject;
            }
            if(!gameplayCamera.TryGetComponent<AudioListener>(out _))
                gameplayCamera.gameObject.AddComponent<AudioListener>();
        }

        private void Spawn(RoomMember me)
        {
            var root=new GameObject("Người chơi · "+me.name);
            root.SetActive(false);
            try
            {
                root.transform.SetParent(actors,false);
                root.transform.position=Map002Rules.Vec(me.p);
                var neighbors=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
                var cell=stage.Cell(root.transform.position);
                var free=neighbors.FirstOrDefault(step=>stage.Open(cell+step));
                if(free!=Vector2Int.zero) root.transform.rotation=Quaternion.LookRotation(stage.Point(cell+free)-stage.Point(cell));
                var model=root.AddComponent<Map002Avatar>();
                string outfit = online ? me.outfit : AnimationPlayerCharacters.PreviewCharacterId(previewAnimationCharacterId);
                model.Build(stage,catalog,outfit,rules.fallbackPlayerPrefab,rules.outfitClips,rules.defaultClips,true);
                gameplayCamera.transform.SetPositionAndRotation(root.transform.position+Vector3.up*1.66f,root.transform.rotation);
                var motor=root.AddComponent<Map002Player>();
                motor.Setup(stage,rules,model,gameplayCamera);
                player=motor;
                root.GetComponent<AnimationPlayer>()?.MarkLocal(gameplayCamera);
                root.SetActive(true);
                status=null;
            }
            catch { Destroy(root); throw; }
        }

        private void DeactivatePlayer()
        {
            if(heldView!=null) heldView.Show(stage,null);
            if(player==null || !player.gameObject.activeSelf) return;
            player.gameObject.SetActive(false);
            page=Map002Hud.Page.Closed;
            Map002Input.CursorMode(false);
        }
        private void Spectate(RoomState state,RoomMember me)
        {
            var candidates=state.players.Where(p=>Map002Rules.Active(p)&&p.p!=null&&!Map002Rules.Same(p.id,me.id));
            RoomMember lead=candidates.FirstOrDefault(p=>Map002Rules.Same(p.id,state.host))??candidates.FirstOrDefault();
            if(lead==null) { status=me.exited?"Đã thoát. Đang chờ kết quả.":"Bạn đã bị loại. Đang chờ kết quả."; return; }
            status="Đang theo dõi "+lead.name;
            Vector3 at=lead.camera!=null?Map002Rules.Vec(lead.camera):Map002Rules.Vec(lead.p)+Vector3.up*1.6f;
            Vector3 facing=Map002Rules.Vec(lead.facing);
            gameplayCamera.transform.position=Vector3.Lerp(gameplayCamera.transform.position,at,Time.deltaTime*13);
            var rotation=facing.sqrMagnitude>.02f?Quaternion.LookRotation(facing):Quaternion.Euler(0,lead.yaw,0);
            gameplayCamera.transform.rotation=Quaternion.Slerp(gameplayCamera.transform.rotation,rotation,Time.deltaTime*13);
        }
        private RoomOrder Snapshot()
        {
            var order=new RoomOrder{op="sync",voiceReady=RoomVoice.Current?.Ready==true};
            if(Alive)
            {
                var camera=player.View;
                order.p=Map002Rules.Vec(player.transform.position);
                order.yaw=player.transform.eulerAngles.y;
                order.camera=Map002Rules.Vec(camera.transform.position);
                order.facing=Map002Rules.Vec(camera.transform.forward);
                order.noise=player.Noise;
                if(order.noise>0) order.noisePosition=Map002Rules.Vec(player.NoisePosition);
                order.soundCue=player.ActionSound;
                order.soundVersion=player.ActionSoundVersion;
                if(order.soundVersion>0) order.soundPosition=Map002Rules.Vec(player.ActionSoundPosition);
                order.verticalFov=camera.fieldOfView; order.aspect=camera.aspect; order.motion=player.Motion;
            }
            if(Host && hunt!=null)
            {
                order.monsters=hunt.Snapshot();
                order.bots=bots?.Snapshot();
            }
            return order;
        }
        private IEnumerator Submit(RoomOrder order,bool beforeSync)
        {
            busy=true;
            string error=null;
            if(beforeSync)
                yield return RoomFlow.Send(Snapshot(),message=>error=message);
            if(error==null)
                yield return RoomFlow.Send(order,message=>error=message);
            if(error!=null)
            {
                status=error;
                if(order.op=="plan") Debug.LogWarning("Map002: "+error,this);
            }
            else if(order.op=="plan"&&State?.planReady!=true)
            {
                status=$"Máy chủ chưa xác nhận bố trí {stage.MapId}. Hãy kiểm tra bản AuthServer và RoomProtocol.";
                Debug.LogWarning(status,this);
                nextPlan=Time.unscaledTime+5;
            }
            else if(order.op!="sync") status=null;
            busy=false;
        }
        private void Queue(RoomOrder order)
        {
            if(orders.Count<12 && (order.op=="hold" || !orders.Any(o=>o.op==order.op&&o.item==order.item&&o.machineIndex==order.machineIndex&&o.text==order.text)))
                orders.Enqueue(order);
        }
        private void HandleKeys(RoomState state)
        {
            if(!Application.isFocused||hud.PhoneInputFocused) return;
            if(page==Map002Hud.Page.Phone)
            {
                if(Map002Input.Down(KeyCode.F)) Use();
                if(Map002Input.Down(KeyCode.Z)) Unequip();
                return;
            }
            if(page!=Map002Hud.Page.Closed&&page!=Map002Hud.Page.Bag) return;
            if(Map002Input.Down(KeyCode.M)) Pick();
            if(page==Map002Hud.Page.Closed&&Map002Input.Down(KeyCode.R)) InstallKey(state);
            if(Map002Input.Down(KeyCode.N)) Drop();
            if(Map002Input.Down(KeyCode.F)) Use();
            if(Map002Input.Down(KeyCode.Z)) Unequip();

            if(!online || !state.test || !Host || !AuthSession.IsAdmin) return;
            if(Map002Input.Down(KeyCode.F6)) Queue(new RoomOrder{op="test_keys"});
            if(Map002Input.Down(KeyCode.F7)) Queue(new RoomOrder{op="test_door"});
            if(Map002Input.Down(KeyCode.F8)) Queue(new RoomOrder{op="test_win"});
            if(Map002Input.Down(KeyCode.F9)) hunt.Paused=!hunt.Paused;
            if(Map002Input.Down(KeyCode.F10)) Queue(new RoomOrder{op="test_lose"});
        }

        private int NearbyStation(RoomState state)
        {
            if(state?.machines==null||player==null) return -1;
            var at=Map002Rules.Vec(player.transform.position);
            for(int i=0;i<state.machines.Length;i++)
                if(Map002Rules.Near(at,state.machines[i],3.5f)) return i;
            return -1;
        }

        private void InstallKey(RoomState state)
        {
            int index=NearbyStation(state);
            if(index<0) { status="Hãy đứng cạnh trạm để lắp chìa."; return; }
            int number=index+1;
            if((state.machineMask&(1<<index))!=0) { status=$"Trạm {number:00} đã mở."; return; }
            if(!state.items.Any(item=>Owns(item)&&item.kind=="key"&&item.keyIndex==number))
            {
                status=$"Cần chìa {number:00} để mở trạm.";
                return;
            }
            Queue(new RoomOrder{op="install_key",machineIndex=number});
        }

        private void TrackObjectiveNotices(RoomState state)
        {
            int fresh=state.machineMask&~announcedStations;
            for(int i=0;i<3;i++)
                if((fresh&(1<<i))!=0) goalNotices.Enqueue($"ĐÃ LẮP CHÌA {i+1:00} · TRẠM {i+1:00} ĐÃ MỞ");
            announcedStations=state.machineMask;
            if(state.door&&!announcedDoor)
            {
                goalNotices.Enqueue("CỬA CHÍNH ĐÃ MỞ");
                announcedDoor=true;
            }

            if(Time.unscaledTime<goalNoticeUntil||goalNotices.Count==0) return;
            goalNotice=goalNotices.Dequeue();
            goalNoticeUntil=Time.unscaledTime+2.5f;
            nextHud=0;
        }

        public void Open(Map002Hud.Page desired)
        {
            page=page==desired?Map002Hud.Page.Closed:desired;
            if(player!=null)
            {
                player.MovementBlocked=page==Map002Hud.Page.Phone&&hud.PhoneInputFocused;
                player.UiPointerActive=page!=Map002Hud.Page.Closed;
            }
            if(page==Map002Hud.Page.Closed && UnityEngine.EventSystems.EventSystem.current!=null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            Map002Input.CursorMode(false);
            Redraw();
        }
        private bool Owns(RoomItem item)=>item!=null&&!item.used&&Map002Rules.Same(item.carrier,Local?.id);
        private RoomItem HeldItem()
        {
            string id=Local?.heldItem;
            return string.IsNullOrEmpty(id)?null:
                (State?.items??Array.Empty<RoomItem>()).FirstOrDefault(item=>Owns(item)&&item.id==id);
        }

        public void Select(string id)
        {
            if(!Alive||!(State.items??Array.Empty<RoomItem>()).Any(item=>Owns(item)&&item.id==id)) return;
            Queue(new RoomOrder{op="hold",item=id});
        }

        public void Use()
        {
            if(!Alive) return;
            var item=HeldItem();
            if(item==null) { status="Chọn một món trong túi để cầm trước."; return; }
            switch(item.kind)
            {
                case "stick":
                    Strike();
                    break;
                case "stone":
                    Throw();
                    break;
                case "flashlight":
                case "map":
                case "slippers":
                case "phone":
                    if(item.kind=="phone"&&!PlayerItemActionsCharaters.Current.allowPhoneChat)
                    { status="Điện thoại đã tắt chức năng nhắn tin."; return; }
                    Queue(new RoomOrder{op="activate",item=item.id,itemActive=!Local.heldActive});
                    if(item.kind=="phone")
                    {
                        if(!Local.heldActive&&page!=Map002Hud.Page.Phone) Open(Map002Hud.Page.Phone);
                        else if(Local.heldActive&&page==Map002Hud.Page.Phone) Open(Map002Hud.Page.Closed);
                    }
                    break;
                case "key":
                    status="Nhặt đủ ba chìa để mở cổng.";
                    break;
                default:
                    status="Món này dùng cho nhiệm vụ.";
                    break;
            }
        }

        public void Unequip()
        {
            if(!Alive) return;
            Queue(new RoomOrder{op="hold",item="none"});
            if(page==Map002Hud.Page.Phone) Open(Map002Hud.Page.Closed);
        }

        public void Drop()
        {
            if(!Alive) return;
            var item=HeldItem();
            if(item==null) { status="Chọn vật phẩm trong túi để cầm trước khi bỏ."; return; }
            Queue(new RoomOrder{op="drop",item=item.id,noise=PlayerAudioCharaters.Current.Noise("drop")});
        }
        public void Pick()
        {
            if(!Alive) return;
            var item=NearbyItem();
            if(item==null) { status="Không có vật phẩm trong tầm nhặt."; return; }
            if(item.chest) { status="Cầm gậy, ngắm rương rồi bấm F để đập."; return; }
            Queue(new RoomOrder{op="pick",item=item.id,noise=PlayerAudioCharaters.Current.Noise("pick_up")});
        }
        private void Strike()
        {
            if(!Alive||Time.time<nextStrike) return;
            if(HeldItem()?.kind!="stick") { status="Cầm gậy trước khi đập."; return; }
            nextStrike=Time.time+PlayerItemActionsCharaters.Current.StrikeCooldown;
            var position=RayEnd(gameplayCamera.transform.position,gameplayCamera.transform.forward,PlayerItemActionsCharaters.Current.StrikeRange,.08f);
            var chest=NearbyItem(chestOnly:true);
            if(chest!=null&&Vector3.Distance(stage.OnFloor(position),stage.OnFloor(Map002Rules.Vec(chest.p)))<1.45f)
            {
                Queue(new RoomOrder{op="pick",item=chest.id,noise=PlayerAudioCharaters.Current.Noise("strike")});
                return;
            }
            Vector3 feet=player.transform.position;
            position=feet+Vector3.ClampMagnitude(position-feet,3f);
            Queue(new RoomOrder{op="strike",p=Map002Rules.Vec(position),noise=PlayerAudioCharaters.Current.Noise("strike")});
        }

        private void Throw()
        {
            if(!Alive) return;
            var item=HeldItem();
            if(item?.kind!="stone") { status="Chọn đá trong túi để cầm trước khi ném."; return; }
            Vector3 start=player.transform.position;
            Vector3 forward=Vector3.ProjectOnPlane(gameplayCamera.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f) forward=player.transform.forward;
            float distance=PlayerItemActionsCharaters.Current.ThrowRange;
            Vector3 at=RayEnd(start+Vector3.up*.76f,forward,distance,.16f);
            Vector3 origin=stage.OnFloor(start);
            Vector3 landing=stage.OnFloor(at);
            // Tìm điểm đáp trước vách hoặc khối thấp.
            while(Vector3.Distance(origin,landing)>.45f&&!stage.Traverse(origin,landing,.18f))
                landing=Vector3.MoveTowards(landing,origin,.35f);
            if(Vector3.Distance(origin,landing)<=.45f)
            { status="Quá gần vật cản để ném."; return; }
            Queue(new RoomOrder{op="throw",item=item.id,p=Map002Rules.Vec(landing),noise=PlayerAudioCharaters.Current.Noise("throw")});
        }

        private Vector3 RayEnd(Vector3 origin,Vector3 direction,float distance,float radius)
        {
            foreach(var hit in Physics.SphereCastAll(origin,radius,direction,distance,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                if(hit.collider==null||hit.collider.transform.IsChildOf(actors)) continue;
                distance=Mathf.Min(distance,Mathf.Max(0,hit.distance-.1f));
            }
            return origin+direction*distance;
        }

        private void PlayRoundSounds(RoomState state)
        {
            foreach(var member in state.players??Array.Empty<RoomMember>())
            {
                if(member?.id==null||member.soundPosition==null||member.soundVersion<=0||Map002Rules.Same(member.id,Local?.id)) continue;
                if(remoteSoundVersions.TryGetValue(member.id,out int version)&&version==member.soundVersion) continue;
                remoteSoundVersions[member.id]=member.soundVersion;
                actionAudio.Play(member.soundCue,Map002Rules.Vec(member.soundPosition),
                    (member.motion is "crouch_walk" or "crawl") ? .48f : 1, member.id.GetHashCode());
            }
            foreach(var impact in state.impacts??Array.Empty<RoomImpact>())
            {
                if(impact==null||impact.sequence<=impactSequence||impact.p==null) continue;
                impactSequence=impact.sequence;
                if(impact.kind=="throw"&&impact.item!=null&&impact.start!=null)
                    flights[impact.item]=(impact,Time.time);
                else
                    PlayImpact(impact);
            }
            if(flights.Count==0) return;
            foreach(var flight in flights.Values.Where(f=>Time.time-f.begins>=Map002ActionAudio.FlightDuration).ToArray())
            {
                flights.Remove(flight.impact.item);
                PlayImpact(flight.impact);
            }
        }

        private void PlayImpact(RoomImpact impact)
        {
            Vector3 at=Map002Rules.Vec(impact.p);
            string sound = impact.kind == "throw" && stage.Wet(at) ? "throw_water" : impact.kind;
            if (sound != "voice_noise") actionAudio.Play(sound, at);
            if(impact.kind=="throw"&&stage.Wet(at)) stage.Ripple(at,.65f);
            if(Host) hunt.HearImpact(impact);
        }

        public void Phone()
        {
            if(!Alive) return;
            if(Local?.held!="phone" && (State?.chat?.Length??0)==0)
            {
                status="Cầm điện thoại để gửi tin cho đồng đội."; return;
            }
            Open(Map002Hud.Page.Phone);
        }
        public bool SendPhone(string message)
        {
            if(!Alive || !Local.heldActive || HeldItem()?.kind!="phone") { status="Cầm điện thoại rồi bấm F để bật gửi tin."; return false; }
            if(string.IsNullOrWhiteSpace(message)) return false;
            string text=message.Trim();
            if(text.Length>160||text.Any(char.IsControl)) { status="Tin nhắn phải từ 1 đến 160 ký tự."; return false; }
            if(!PlayerItemActionsCharaters.Current.allowPhoneChat) return false;
            Queue(new RoomOrder{op="phone_chat",text=text}); return true;
        }

        private void ReadPhoneNotice(RoomState state)
        {
            var chat=state.chat;
            if(chat==null||chat.Length==0) return;
            var latest=chat[chat.Length-1];
            if(latest==null||latest.sequence<=lastPhoneSequence) return;
            lastPhoneSequence=latest.sequence;
            phoneNotice=$"{latest.from} · {latest.text}";
            phoneNoticeUntil=Time.unscaledTime+7;
        }
        public void ReportVoiceActivity(float energy)
        {
            var source = VoiceSource;
            float now = Time.unscaledTime;
            if (!online || source == null || hunt == null || now < nextVoiceNoise) return;

            nextVoiceNoise = now + .8f;
            var at = Map002Rules.Vec(source.position);
            float noise = Mathf.Clamp(energy, .55f, 1f);
            if (Host)
                hunt.HearImpact(new RoomImpact { kind = "voice_noise", player = Local.id, p = at, noise = noise });
            else
                Queue(new RoomOrder { op = "voice_noise", p = at, noise = noise });
        }
        public void Retry() { status=null; nextSync=nextPlan=retryAt=nextNavigation=0; Redraw(); }
        public void RestartSolo()
        {
            if(solo==null) return;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(gameObject.scene.path);
#endif
        }
        public void Leave()
        {
            if(!closing) StartCoroutine(LeaveRoom());
        }
        private IEnumerator LeaveRoom()
        {
            closing=true;
            while(busy) yield return null;
            string reason=null;
            if(online && RoomFlow.State!=null && AuthSession.IsSignedIn)
                yield return RoomFlow.Send(new RoomOrder{op="leave"},error=>reason=error);
            if(reason!=null) { status=reason; closing=false; yield break; }
            RoomFlow.Forget();
            closing=SceneNavigation.TryGo(AuthSession.IsSignedIn?GameScene.MainHub:GameScene.Auth,out status);
        }
        private RoomItem NearbyItem(bool chestOnly=false)
        {
            Vector3 eye=gameplayCamera.transform.position;
            Vector3 forward=gameplayCamera.transform.forward;
            RoomVector feet=Map002Rules.Vec(player.transform.position);
            RoomItem nearest=null;
            float best=float.PositiveInfinity;
            foreach(var item in State?.items??Array.Empty<RoomItem>())
            {
                if(!IsGroundPickup(item)||item.chest!=chestOnly||
                    flights.ContainsKey(item.id)||!Map002Rules.PickupNear(feet,item.p)) continue;
                Vector3 anchor=stage.Items.VisualPosition(stage,item);
                Vector3 point=items.TryGetValue(item.id,out var node)&&pickupCenters.TryGetValue(item.id,out var center)?
                    node.transform.TransformPoint(center):anchor;
                if(!ClearView(eye,point)&&!ClearView(eye,anchor+stage.transform.up*.4f)) continue;
                Vector3 offset=point-eye;
                float aim=Vector3.Dot(forward,offset.normalized);
                float score=(Map002Rules.Vec(item.p)-Map002Rules.Vec(feet)).sqrMagnitude+
                    (aim>=.94f?-16f:0);
                if(score>=best) continue;
                best=score;
                nearest=item;
            }
            return nearest;
        }

        private static bool IsGroundPickup(RoomItem item)=>item!=null&&!item.used&&item.p!=null&&
            !string.IsNullOrEmpty(item.id)&&string.IsNullOrEmpty(item.carrier);

        private void RenderItems(RoomState state)
        {
            var me=Local;
            string missionId=Map002Rules.Active(me)?Map002Hud.MissionItemId(me):null;
            bool checkLabels=Time.unscaledTime>=nextPickupLabels;
            if(checkLabels) nextPickupLabels=Time.unscaledTime+.10f;
            Vector3 eye=gameplayCamera.transform.position;
            foreach(var item in state.items??Array.Empty<RoomItem>())
            {
                if(item==null||string.IsNullOrEmpty(item.id)) continue;
                bool visible=IsGroundPickup(item);
                if(items.TryGetValue(item.id,out var existing) && visible && renderedChests.Contains(item.id)!=item.chest)
                {
                    existing.SetActive(false); Destroy(existing); items.Remove(item.id); renderedChests.Remove(item.id);
                    pickupLabels.Remove(item.id); pickupCenters.Remove(item.id); pickupPositions.Remove(item.id);
                }
                if(!items.TryGetValue(item.id,out var node))
                {
                    if(!visible) continue;
                    node=new GameObject(Map002Hud.Name(stage,item));
                    node.transform.SetParent(Map002Hierarchy.PickupGroup(generatedItems,item.kind),false);
                    node.transform.position=PickupPosition(item);
                    try
                    {
                        stage.Items.CreatePickupVisual(stage,node.transform,item);
                    }
                    catch(Exception error)
                    {
                        Debug.LogWarning($"Map002: lỗi prefab của {item.kind}. Dùng nhãn vật phẩm. {error.Message}",stage);
                        foreach(Transform child in node.transform)
                        {
                            child.gameObject.SetActive(false);
                            Destroy(child.gameObject);
                        }
                    }
                    var visual=node.GetComponentsInChildren<Renderer>();
                    Vector3 center=node.transform.position;
                    if(visual.Length>0)
                    {
                        Bounds bounds=visual[0].bounds;
                        foreach(var renderer in visual) bounds.Encapsulate(renderer.bounds);
                        center=bounds.center;
                    }
                    pickupCenters[item.id]=node.transform.InverseTransformPoint(center);
                    var newLabel=Map002Stage.Text(node.transform,new Vector3(0,.72f,0),
                        Map002Hud.Name(stage,item),stage.Items.pickupLabelColor,.03f);
                    newLabel.gameObject.SetActive(false);
                    pickupLabels[item.id]=newLabel;
                    items.Add(item.id,node);
                    if(item.chest) renderedChests.Add(item.id);
                }
                if(node.activeSelf!=visible) node.SetActive(visible);
                if(!visible) continue;
                Vector3 landing=PickupPosition(item);
                if(node.transform.position!=landing) node.transform.position=landing;
                if(flights.TryGetValue(item.id,out var flight))
                {
                    float t=Mathf.Clamp01((Time.time-flight.begins)/Map002ActionAudio.FlightDuration);
                    Vector3 from=Map002Rules.Vec(flight.impact.start)+Vector3.up*1.05f;
                    node.transform.position=Vector3.Lerp(from,node.transform.position,t)+
                        Vector3.up*(4*t*(1-t)*Mathf.Max(0f,PlayerItemActionsCharaters.Current.stoneArcHeight));
                    node.transform.Rotate(420*Time.deltaTime,110*Time.deltaTime,0);
                    var flyingLabel=pickupLabels[item.id].gameObject;
                    if(flyingLabel.activeSelf) flyingLabel.SetActive(false);
                    continue;
                }
                if(item.kind=="coin") node.transform.Rotate(0,90*Time.deltaTime,0,Space.World);
                var label=pickupLabels[item.id];
                Vector3 labelPosition=node.transform.position+stage.transform.up*.72f;
                if(label.transform.position!=labelPosition) label.transform.position=labelPosition;
                Vector3 toLabel=labelPosition-eye;
                if(checkLabels)
                {
                    float range=Mathf.Min(SharedMapItems.PickupLabelDistance,stage.Items.pickupLabelRange);
                    bool showLabel=range>0&&toLabel.sqrMagnitude<=range*range&&ClearView(eye,labelPosition);
                    if(label.gameObject.activeSelf!=showLabel) label.gameObject.SetActive(showLabel);
                }
                if(label.gameObject.activeSelf)
                {
                    if(checkLabels)
                    {
                        string name=item.kind=="key"?Map002Hud.Name(stage,item):
                        SharedMapItems.PickupName(item.kind,Map002Hud.Name(stage,item));
                        bool target=Map002Rules.Same(missionId,item.kind);
                        Color color=target?hud.amber:stage.Items.pickupLabelColor;
                        if(label.text!=name) label.text=name;
                        if(label.color!=color) label.color=color;
                    }
                    if(toLabel.sqrMagnitude>.01f)
                        label.transform.rotation=Quaternion.LookRotation(toLabel,gameplayCamera.transform.up);
                }
            }
        }
        private Vector3 PickupPosition(RoomItem item)
        {
            Vector3 plan=Map002Rules.Vec(item.p);
            if(pickupPositions.TryGetValue(item.id,out var cached) && cached.plan==plan) return cached.visual;
            Vector3 visual=stage.Items.VisualPosition(stage,item);
            pickupPositions[item.id]=(plan,visual);
            return visual;
        }

        private void RenderPlayers(RoomState state)
        {
            var connected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var member in state.players??Array.Empty<RoomMember>())
            {
                if(member==null||string.IsNullOrEmpty(member.id)||Map002Rules.Same(member.id,Local?.id)||member.p==null) continue;
                connected.Add(member.id);
                if(!remote.TryGetValue(member.id,out var avatar))
                {
                    var go=new GameObject(member.name);
                    go.SetActive(false);
                    go.transform.SetParent(actors,false); go.transform.position=Map002Rules.Vec(member.p);
                    avatar=go.AddComponent<Map002Avatar>();
                    avatar.Build(stage,catalog,member.outfit,rules.fallbackPlayerPrefab,rules.outfitClips,rules.defaultClips,false);
                    remote.Add(member.id,avatar);
                }
                bool spectated=Local?.dead==true && (Map002Rules.Same(member.id,state.host) ||
                    (gameplayCamera.transform.position-avatar.transform.position).sqrMagnitude<3);
                avatar.gameObject.SetActive(!member.exited && (member.dead || (Map002Rules.Active(member) && !spectated)));
                avatar.transform.position=Vector3.Lerp(avatar.transform.position,Map002Rules.Vec(member.p),Time.deltaTime*12);
                avatar.transform.rotation=Quaternion.Slerp(avatar.transform.rotation,Quaternion.Euler(0,member.yaw,0),Time.deltaTime*12);
                avatar.Drive(member.motion??"idle");
                avatar.GetComponent<AnimationPlayer>()?.ApplyRemoteItemState(State, member);
                UpdateMarker(member,avatar);
            }
            foreach(string id in remote.Keys.Where(id=>!connected.Contains(id)).ToArray())
            {
                Destroy(remote[id].gameObject); remote.Remove(id);
            }
        }
        private void UpdateMarker(RoomMember member,Map002Avatar avatar)
        {
            var silhouette=avatar.GetComponent<Map002TeamSilhouette>();
            bool show=Alive&&Local.heldActive&&Local.held=="map"&&Map002Rules.Active(member);
            if(show)
            {
                Vector3 at=avatar.transform.position;
                show=!IsVisible(at+Vector3.up*1.32f)&&!IsVisible(at+Vector3.up*.7f);
            }

            if(show&&silhouette==null)
            {
                var shader=Resources.Load<Shader>("Map002TeamMarker");
                if(!shader) return;
                if(!markerMaterial) markerMaterial=new Material(shader);
                silhouette=avatar.gameObject.AddComponent<Map002TeamSilhouette>();
                silhouette.Build(markerMaterial);
            }
            if(silhouette==null) return;
            var colors=PlayerItemActionsCharaters.Current;
            bool targeted=State?.monsters?.Any(monster=>monster?.target==member.id)==true;
            silhouette.SetVisible(show,member.down?colors.downColor:targeted?colors.targetedColor:colors.normalColor);
        }

        private bool IsVisible(Vector3 point)
        {
            var view=gameplayCamera.WorldToViewportPoint(point);
            if(view.z<=0||view.x<0||view.x>1||view.y<0||view.y>1) return false;
            return ClearView(gameplayCamera.transform.position,point);
        }

        private bool ClearView(Vector3 origin,Vector3 point)
        {
            Vector3 delta=point-origin;
            if(delta.sqrMagnitude<.0001f) return true;
            int count=Physics.RaycastNonAlloc(origin,delta.normalized,visibilityHits,delta.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==visibilityHits.Length)
                return !Physics.RaycastAll(origin,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore).Any(hit=>BlocksTeamView(hit.collider));
            for(int i=0;i<count;i++)
                if(BlocksTeamView(visibilityHits[i].collider)) return false;
            return true;
        }

        private bool BlocksTeamView(Collider collider)=>collider!=null&&!collider.transform.IsChildOf(actors);

        private void RedrawLimited()
        {
            if(Time.unscaledTime<nextHud) return;
            nextHud=Time.unscaledTime+.08f; Redraw();
        }
        private void Redraw()
        {
            if(hud==null||stage==null) return;
            var state=State;
            var me=Local;
            bool waiting=!initialized||state==null||!state.planReady||
                Map002Rules.Active(me)&&state.phase=="playing"&&player==null;
            var hint="";
            var note=status;
            if(Alive)
            {
                int station=NearbyStation(state);
                var item=NearbyItem();
                if(station>=0)
                    hint=(state.machineMask&(1<<station))!=0?$"Trạm {station+1:00} đã mở":$"R · Lắp chìa {station+1:00}";
                else if(stage.ExitProtected(player.transform.position)) hint="Khu vực an toàn";
                else if(item!=null) hint="M · Nhặt "+Map002Hud.Name(stage,item);
                if(state.test && online && Host && AuthSession.IsAdmin && string.IsNullOrEmpty(note))
                    note="PHÒNG TEST   F6 nhận đồ   F7 mở cổng   F8 thắng   F9 dừng quái   F10 thua";
            }
            else if(waiting && string.IsNullOrEmpty(note)) note=state==null&&online?
                "Đã mất phiên phòng. Hãy quay về MainHub để vào lại.":"Đang chuẩn bị điểm sinh và kết nối trận…";
            string teammates=Alive&&me.heldActive&&me.held=="map"?
                string.Join("\n",state.players.Where(p=>Map002Rules.Active(p)&&p.p!=null&&!Map002Rules.Same(me.id,p.id))
                    .Select(p=>$"{p.name} · {Vector3.Distance(player.transform.position,Map002Rules.Vec(p.p)):0} m")):"";
            // No send controls are needed for spectators; only an equipped phone can submit a message.
            hud.Draw(stage,state,me,page,hint,note,waiting,solo!=null&&state?.phase=="result",solo?.Coins??0,teammates,
                Time.unscaledTime<phoneNoticeUntil?phoneNotice:null,
                Time.unscaledTime<goalNoticeUntil?goalNotice:null,
                Alive?stage.Objectives.SectorAt(stage,player.transform.position):null);
        }
        private void OnDestroy()
        {
            if(markerMaterial) Destroy(markerMaterial);
            if(Application.isPlaying) Map002Input.CursorMode(false);
        }
    }
}
