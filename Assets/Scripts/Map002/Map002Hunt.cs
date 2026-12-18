using PressurePump.Player;
using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;
using Detection=PressurePump.Rooms.MapMonsterRoster.Detection;
using Motion=PressurePump.MapTwo.Map002MonsterActor.Motion;

namespace PressurePump.MapTwo
{
    [DisallowMultipleComponent]
    public sealed class Map002Hunt : MonoBehaviour
    {
        public GameObject monsterPrefab;
        public Transform[] monsterMarkers;
        [Min(.01f)] public float monsterScale = 1;
        public float monsterYawOffset;
        [Range(0,24)] public int monsterCount = 4;
        [Min(.1f)] public float monsterPatrolSpeed = 2.2f, monsterChaseSpeed = 5.1f;
        [Header("Phát hiện người chơi")]
        private const float MaxHearingRadius=200f;
        private const float NoiseThreshold=.5f;
        private const float LostSightSeconds=15f;
        [Range(0,MaxHearingRadius)] public float hearingRadius=MaxHearingRadius;
        [SerializeField,HideInInspector] private bool hearingRadiusMigrated;
        [Min(0)] public float extraSightRange=25;
        [Range(0,180)] public float extraFieldOfView=20;
        private const float SightRangeIncrease = 8f;
        private const float FieldOfViewIncrease = 12f;
        [Header("Hoạt ảnh quái Map002")]
        [Tooltip("Idle: đứng yên. Patrol: đi tuần. Chase: chạy đuổi. Attack: tấn công.")]
        public AnimationClip idleClip, patrolClip, chaseClip, attackClip;
        public RuntimeAnimatorController animatorController;
        public Avatar rigAvatar;
        public Material monsterMaterial;
        [Header("Đèn nhận diện quanh quái")]
        public Map002MonsterHalo.Settings redGlow = new Map002MonsterHalo.Settings();

        private static readonly Vector2Int[] Steps={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
        [Tooltip("Ghi tọa độ tiếng nói và số quái nhận tiếng vào Console.")]
        public bool debugVoiceNoise;

        private const float RaisedAttackHeight = 1.65f;
        private const float RaisedAttackReach = 2.3f;

        private const float RouteRefreshSeconds = 4f;
        private const float BlockedRouteRetrySeconds = .5f;

        private sealed class Agent
        {
            public Map002MonsterActor visual;
            public MapMonsterRoster.Slot slot;
            public readonly Queue<Vector2Int> route=new Queue<Vector2Int>();
            public Vector3 soundPosition,lastSeenPosition,searchGoal;
            public string heardId,targetId;
            public Vector3 detourPoint;
            public float detourUntil, blockedRetryAt;
            public int audioIndex;
            public float soundRetryUntil,nextSoundUpdate,impactPriorityUntil,hitAfter,attackUntil,repickAt,routeAt;
            public float sightExpiresAt;
            public float voicePriorityUntil;
            public string voiceSpeaker;
            public Vector3? soundApproach;
            public MonsterPlatformPursuit platform;
            public float nextPlatformPlan, platformRouteAt, platformDeadline;
            public bool searching;
            public int attack;
            public Motion motion;
            public Transform Actor=>visual.transform;
        }
        private AnimatorOverrideController generatedOverride;
        private Map002Stage stage;
        private Transform container;
        private MapMonsterRoster roster;
        private MapMonsterRoster.Species[] types;
        private readonly List<Agent> agents=new List<Agent>();
        private readonly Map002RemoteMonsters remote=new Map002RemoteMonsters();
        private readonly RaycastHit[] lineHits=new RaycastHit[20];
        private Vector2Int[] routes;
        private System.Random rng;
        private int seed;
        private bool created,hosting;
        public bool Paused { get; set; }

        private void Awake()=>MigrateHearingRadius();
        private void OnValidate()=>MigrateHearingRadius();

        private void MigrateHearingRadius()
        {
            if(hearingRadiusMigrated) return;
            if(Mathf.Approximately(hearingRadius,100)) hearingRadius=MaxHearingRadius;
            hearingRadiusMigrated=true;
        }

        internal void Initialize(Map002Stage stage,Transform parent,int seed)
        {
            this.stage=stage; container=parent; this.seed=seed; rng=new System.Random(seed^731);
            roster=GetComponent<MapMonsterRoster>();
            types=MapMonsterRoster.Types(roster,new[]{Legacy()});
            routes=stage.PatrolCells().Where(stage.MonsterOpen).ToArray();
        }

        private MapMonsterRoster.Species Legacy()
        {
            var sight=GetComponent<Map002Visibility>();
            var spec=MapMonsterRoster.DefaultFor("Map002");
            spec.detection=Detection.SightAndSound;
            if(sight!=null)
            {
                spec.sightRange=sight.RoundSightRange;
                spec.fieldOfView=sight.RoundFieldOfView;
            }
            spec.prefab=monsterPrefab; spec.count=monsterCount; spec.scale=monsterScale;
            spec.yawOffset=monsterYawOffset;
            spec.patrolSpeed=monsterPatrolSpeed; spec.chaseSpeed=monsterChaseSpeed;
            spec.noiseThreshold=NoiseThreshold;
            spec.idle=idleClip; spec.patrol=patrolClip; spec.chase=chaseClip; spec.attack=attackClip;
            spec.animatorOverride=ResolveAnimatorOverride();
            spec.avatar=rigAvatar;
            spec.materialOverride=monsterMaterial;
            return spec;
        }

        private AnimatorOverrideController ResolveAnimatorOverride()
        {
            if(animatorController==null || animatorController is AnimatorOverrideController)
            {
                ReleaseAnimatorOverride();
                return animatorController as AnimatorOverrideController;
            }
            if(generatedOverride!=null&&generatedOverride.runtimeAnimatorController==animatorController)
                return generatedOverride;

            ReleaseAnimatorOverride();
            generatedOverride=new AnimatorOverrideController(animatorController){hideFlags=HideFlags.DontSave};
            return generatedOverride;
        }

        private void ReleaseAnimatorOverride()
        {
            if(generatedOverride==null) return;
            if(Application.isPlaying) Destroy(generatedOverride);
            else DestroyImmediate(generatedOverride);
            generatedOverride=null;
        }

        private void OnDestroy()=>ReleaseAnimatorOverride();

        private bool CanHear(Vector3 origin, Vector3 source, float noise, bool voice = false)
        {
            float radius = Mathf.Clamp(hearingRadius, 0, MaxHearingRadius);
            bool audible = voice ? noise >= RoomVoice.Map002VoiceThreshold : noise > NoiseThreshold;
            return radius > 0f && audible &&
                (source - origin).sqrMagnitude <= radius * radius && !stage.ExitProtected(source);
        }

        private static Vector3 SoundPosition(RoomMember player)=>Map002Rules.Vec(player.noisePosition??player.p);

        internal RoomMonster[] Snapshot()=>agents.Select(agent=>new RoomMonster
        {
            p=Map002Rules.Vec(agent.Actor.position),yaw=agent.Actor.eulerAngles.y,
            species=agent.slot.typeIndex,motion=(int)agent.motion,attack=agent.attack,
            target=agent.targetId??agent.heardId
        }).ToArray();

        internal void Host(RoomState state,Action<RoomOrder> send)
        {
            var members=state.players??Array.Empty<RoomMember>();
            var untargetable=new HashSet<string>(members.Where(p=>p!=null&&
                (!Map002Rules.Active(p)||p.p!=null&&stage.ExitProtected(Map002Rules.Vec(p.p)))).Select(p=>p.id));
            var players=members.Where(p=>p!=null&&!p.down&&p.p!=null&&!untargetable.Contains(p.id)).ToArray();
            if(routes.Length==0) return;
            if(!hosting)
            {
                remote.Hide();
                if(!created)
                {
                    created=true;
                    var points=routes.Select(stage.Point).ToArray();
                    var far=points.Where(at=>players.All(p=>Vector3.Distance(at,Map002Rules.Vec(p.p))>20)).ToArray();
                    foreach(var slot in MapMonsterRoster.Layout(types,seed,points,null,roster,monsterMarkers,far))
                        agents.Add(new Agent{slot=slot,audioIndex=agents.Count,visual=Map002MonsterActor.Build(slot.type,container,
                            SafePoint(slot.position),inferClips:true,halo:redGlow)});
                }
                var saved=state.monsters??Array.Empty<RoomMonster>();
                for(int i=0;i<agents.Count;i++)
                {
                    var agent=agents[i];
                    agent.visual.gameObject.SetActive(true);
                    if(i>=saved.Length||saved[i]?.p==null) continue;
                    agent.Actor.SetPositionAndRotation(Map002Rules.Vec(saved[i].p),Quaternion.Euler(0,saved[i].yaw,0));
                    agent.attack=saved[i].attack;
                    ResetRoute(agent);
                }
                hosting=true;
            }
            foreach(var agent in agents)
            {
                if(Paused) { Pose(agent,Motion.Watched); continue; }
                if(untargetable.Contains(agent.targetId)||untargetable.Contains(agent.heardId)||
                    untargetable.Contains(agent.voiceSpeaker))
                {
                    ForgetSight(agent);
                    agent.heardId = agent.voiceSpeaker = null;
                    agent.voicePriorityUntil = 0f;
                    agent.soundApproach = null;
                    agent.platform = null;
                    agent.nextSoundUpdate = agent.attackUntil = 0f;
                }
                Step(agent,players,send);
            }
        }

        private Vector3 SafePoint(Vector3 at)
        {
            var ground=stage.OnFloor(at);
            if(stage.MonsterTraverse(ground,ground,.72f)) return ground;
            var cell=stage.Cell(ground);
            return stage.Point(routes.OrderBy(candidate=>(candidate-cell).sqrMagnitude).First());
        }

        private void Step(Agent agent,RoomMember[] players,Action<RoomOrder> send)
        {
            var spec=agent.slot.type;
            Vector3 here=agent.Actor.position;
            float now=Time.time;
            var detected=players.Where(p=>Sees(agent,p))
                .OrderBy(p=>(Map002Rules.Vec(p.p)-here).sqrMagnitude).FirstOrDefault();
            if(detected==null&&agent.targetId!=null)
            {
                if(now>=agent.sightExpiresAt||!players.Any(p=>p.id==agent.targetId))
                {
                    if (agent.heardId == null) ForgetSight(agent);
                    else
                    {
                        agent.targetId = null;
                        agent.searching = false;
                        agent.sightExpiresAt = 0f;
                    }
                }
                else if(!agent.searching)
                {
                    agent.searching=true;
                    agent.searchGoal=agent.lastSeenPosition;
                }
            }

            if(now<agent.attackUntil) { Pose(agent,Motion.Attack); return; }

            if(detected==null&&hearingRadius>0&&now>=agent.nextSoundUpdate && (agent.platform == null || agent.platform.Approaching))
                Listen(agent,players,here,now);

            if(detected!=null)
            {
                if(agent.targetId!=detected.id || agent.heardId!=null) ResetRoute(agent);
                agent.searching=false;
                agent.targetId=detected.id;
                agent.lastSeenPosition=stage.OnFloor(Map002Rules.Vec(detected.p));
                agent.sightExpiresAt=now+LostSightSeconds;
                agent.heardId=null;
                agent.soundApproach=null;
                if (agent.voiceSpeaker != detected.id) agent.voicePriorityUntil=0f;
            }

            if (TryPlatformStep(agent, players, detected, send)) return;

            if(detected!=null)
            {
                if(now>=agent.routeAt)
                {
                    agent.routeAt=now+RouteRefreshSeconds;
                    Vector3 goal=Map002Rules.Vec(detected.p);
                    goal.y=here.y;
                    if(CanTravel(here,goal)) agent.route.Clear();
                    else Route(agent,here,goal);
                }
            }
            else if(agent.searching&&agent.heardId==null)
                SearchLastSight(agent,here,now);
            else if(agent.heardId==null&&agent.route.Count==0&&now>=agent.repickAt)
            {
                agent.repickAt=now+.9f;
                var target=routes[rng.Next(routes.Length)];
                for(int i=0;i<7&&Vector3.Distance(here,stage.Point(target))>150;i++) target=routes[rng.Next(routes.Length)];
                Route(agent,here,stage.Point(target));
            }

            Vector3 exactSoundGoal = stage.OnFloor(agent.soundPosition);
            if (agent.heardId != null && agent.soundApproach.HasValue &&
                (agent.soundApproach.Value - here).sqrMagnitude <= .1225f &&
                !CanReachRaised(here, agent.soundPosition) && CanTravel(here, exactSoundGoal))
            {
                agent.soundApproach = null;
                agent.route.Clear();
            }
            Vector3 soundGoal = agent.soundApproach ?? exactSoundGoal;
            float distanceToSound=Vector3.Distance(here,soundGoal);
            bool followingSound=detected==null&&agent.heardId!=null;
            bool reachedSound=followingSound&&distanceToSound<=spec.attackRange;
            var victim=detected;
            bool raisedReach = false;
            if (followingSound)
            {
                var speaker = players.FirstOrDefault(p => p.id == agent.heardId &&
                    Vector3.Distance(Map002Rules.Vec(p.p), agent.soundPosition) <= spec.attackRange);
                if (speaker != null)
                {
                    raisedReach = now < agent.voicePriorityUntil &&
                        CanReachRaised(here, Map002Rules.Vec(speaker.p));
                    if (reachedSound || raisedReach)
                        victim = speaker;
                }
            }
            else if (victim != null && victim.id == agent.voiceSpeaker &&
                now < agent.voicePriorityUntil)
                raisedReach = CanReachRaised(here, Map002Rules.Vec(victim.p));
            else if (agent.searching && agent.targetId == agent.voiceSpeaker &&
                now < agent.voicePriorityUntil)
            {
                var speaker = players.FirstOrDefault(p => p.id == agent.voiceSpeaker &&
                    Vector3.Distance(Map002Rules.Vec(p.p), agent.soundPosition) <= spec.attackRange);
                if (speaker != null && CanReachRaised(here, Map002Rules.Vec(speaker.p)))
                {
                    victim = speaker;
                    raisedReach = true;
                }
            }

            if(victim!=null&&now>=agent.hitAfter)
            {
                Vector3 target=Map002Rules.Vec(victim.p);
                if(raisedReach || (Vector3.Distance(here,target)<=Mathf.Clamp(spec.attackRange,.15f,2.2f)&&
                    ClearShot(here+Vector3.up*.8f,target+Vector3.up*.8f)))
                {
                    Vector3 facing=Vector3.ProjectOnPlane(target-here,Vector3.up);
                    if(facing.sqrMagnitude>.001f) agent.Actor.rotation=Quaternion.LookRotation(facing);
                    agent.attackUntil=now+agent.visual.AttackPoseSeconds;
                    agent.hitAfter=Mathf.Max(agent.attackUntil,now+Mathf.Max(.2f,spec.attackCooldown));
                    agent.attack++;
                    Pose(agent,Motion.Attack);
                    send(new RoomOrder{op="hit",item=victim.id});
                    return;
                }
            }
            if(followingSound&&distanceToSound<=.35f)
            {
                agent.route.Clear();
                if (!raisedReach)
                {
                    agent.voicePriorityUntil=0f;
                    agent.heardId=null;
                    ResetRoute(agent);
                }
                Pose(agent,Motion.Idle);
                return;
            }
            bool chasing=agent.targetId!=null||agent.heardId!=null;
            Vector3 goalPosition=detected!=null?Map002Rules.Vec(detected.p):followingSound?soundGoal:
                agent.searching?agent.searchGoal:here;
            MoveAlongRoute(agent, here, goalPosition, chasing);
        }

        private static void ForgetSight(Agent agent)
        {
            agent.targetId=null;
            agent.searching=false;
            agent.sightExpiresAt=0;
            ResetRoute(agent);
            agent.repickAt=0;
        }

        private void SearchLastSight(Agent agent,Vector3 here,float now)
        {
            if(now<agent.routeAt) return;
            agent.routeAt=now+RouteRefreshSeconds;
            if((agent.searchGoal-here).sqrMagnitude<2.25f)
            {
                var candidates=routes.Select(stage.Point)
                    .Where(point=>(point-agent.lastSeenPosition).sqrMagnitude<=18f*18f&&
                        (point-here).sqrMagnitude>4f&&stage.MonsterTraverse(here,point)).ToArray();
                if(candidates.Length==0)
                {
                    agent.Actor.Rotate(Vector3.up,45f,Space.World);
                    return;
                }
                agent.searchGoal=candidates[rng.Next(candidates.Length)];
            }
            if(CanTravel(here,agent.searchGoal)) agent.route.Clear();
            else Route(agent,here,agent.searchGoal);
        }

        private static void ResetRoute(Agent agent)
        {
            agent.route.Clear();
            agent.routeAt = agent.detourUntil = agent.blockedRetryAt = 0f;
        }

        private static readonly float[] DetourAngles = { 45f, -45f, 75f, -75f };

        private void MoveAlongRoute(Agent agent, Vector3 here, Vector3 goal, bool chasing)
        {
            float now = Time.time;
            while (agent.route.Count > 0)
            {
                Vector3 offset = stage.Point(agent.route.Peek()) - here;
                offset.y = 0f;
                if (offset.sqrMagnitude > .0225f)
                {
                    if (offset.sqrMagnitude > 4f || agent.route.Count < 2 ||
                        !CanTravel(here, stage.Point(agent.route.ElementAt(1)))) break;
                }
                agent.route.Dequeue();
            }
            Vector3 next = agent.route.Count > 0 ? stage.Point(agent.route.Peek()) : goal;
            next.y = here.y;
            if (now < agent.detourUntil && (agent.detourPoint - here).sqrMagnitude > .09f &&
                CanTravel(here, agent.detourPoint))
                next = agent.detourPoint;
            else if ((next - here).sqrMagnitude > .0025f && !CanTravel(here, next))
            {
                // A new obstruction invalidates the route. Try to keep moving while waiting for the solver.
                if (now >= agent.blockedRetryAt)
                {
                    agent.blockedRetryAt = now + BlockedRouteRetrySeconds;
                    agent.routeAt = Mathf.Min(agent.routeAt, now + BlockedRouteRetrySeconds);
                    Vector3 forward = (next - here).normalized;
                    foreach (float angle in DetourAngles)
                    {
                        Vector3 probe = here + Quaternion.AngleAxis(angle, Vector3.up) * forward * 2f;
                        if (!CanTravel(here, probe)) continue;
                        agent.detourPoint = probe;
                        agent.detourUntil = now + .85f;
                        break;
                    }
                }
                next = now < agent.detourUntil && CanTravel(here, agent.detourPoint) ? agent.detourPoint : here;
            }
            Vector3 direction = next - here;
            if (direction.sqrMagnitude <= .0025f)
            {
                Pose(agent, Motion.Idle);
                return;
            }
            agent.Actor.rotation = Quaternion.RotateTowards(agent.Actor.rotation, Quaternion.LookRotation(direction),
                540f * Time.deltaTime);
            var spec = agent.slot.type;
            float speed = chasing ? spec.chaseSpeed : spec.patrolSpeed;
            if (stage.Wet(here)) speed *= PlayerMovementCharaters.Current.waterMultiplier;
            Vector3 step = Vector3.MoveTowards(here, next, speed * Time.deltaTime);
            agent.Actor.position = stage.OnFloor(step);
            Pose(agent, chasing ? Motion.Chase : Motion.Patrol);
        }

        internal void HearImpact(RoomImpact impact)
        {
            if (Paused || impact?.p == null) return;
            Vector3 at = Map002Rules.Vec(impact.p);
            bool voice = impact.kind == "voice_noise";
            int heardCount = 0;
            foreach(var agent in agents)
            {
                var spec=agent.slot.type;
                if (!CanHear(agent.Actor.position, at, impact.noise, voice)) continue;
                if (agent.targetId != null && !agent.searching && Time.time < agent.sightExpiresAt)
                {
                    if (voice && agent.targetId == impact.player)
                    {
                        agent.voiceSpeaker = impact.player;
                        agent.soundPosition = at;
                        agent.voicePriorityUntil = Time.time + 2f;
                        heardCount++;
                    }
                    continue;
                }
                string sourceId = impact.kind == "throw" ? "#ném-" + impact.sequence : impact.player;
                bool investigating = agent.heardId != null && Time.time < agent.soundRetryUntil;
                bool sameSource = investigating && sourceId == agent.heardId;
                if (sameSource && !voice) continue;
                if (investigating && !sameSource &&
                    (Time.time < agent.routeAt ||
                     (at - agent.Actor.position).sqrMagnitude >= (agent.soundPosition - agent.Actor.position).sqrMagnitude))
                    continue;
                agent.heardId=sourceId;
                agent.soundPosition=at;
                agent.soundRetryUntil=Time.time+SoundMemory(agent.Actor.position,at,spec);
                agent.voicePriorityUntil=voice?agent.soundRetryUntil:0f;
                agent.voiceSpeaker=voice?impact.player:null;
                agent.impactPriorityUntil=Time.time+.9f;
                if (!sameSource)
                {
                    agent.nextSoundUpdate=Time.time;
                    agent.soundApproach = null;
                    ResetRoute(agent);
                }
                heardCount++;
            }
            if (voice && debugVoiceNoise)
            {
                Debug.Log($"[Map002 Noise mic] Vị trí {at:F2}, Noise {impact.noise:F2}, quái nhận {heardCount}/{agents.Count}.", this);
                Debug.DrawLine(at, at + Vector3.up * 2f, Color.cyan, 3f);
            }
        }

        private void Listen(Agent agent,RoomMember[] players,Vector3 here,float now)
        {
            var spec=agent.slot.type;
            agent.nextSoundUpdate=now+.5f;
            if (agent.heardId != null && now >= agent.soundRetryUntil)
            {
                agent.heardId = null;
                agent.soundApproach = null;
                ResetRoute(agent);
                agent.repickAt = 0f;
            }
            if (now >= agent.impactPriorityUntil && now >= agent.voicePriorityUntil &&
                (agent.heardId == null || now >= agent.routeAt))
            {
                var heard = players.Where(p => CanHear(here,SoundPosition(p),p.noise))
                    .OrderBy(p => (SoundPosition(p) - here).sqrMagnitude)
                    .ThenByDescending(p => p.noise).FirstOrDefault();
                if (heard != null && heard.id != agent.heardId)
                {
                    Vector3 source = SoundPosition(heard);
                    if (agent.heardId == null ||
                        (source - here).sqrMagnitude < (agent.soundPosition - here).sqrMagnitude)
                    {
                        agent.heardId = heard.id;
                        agent.soundPosition = source;
                        agent.soundRetryUntil = now + SoundMemory(here,source,spec);
                        agent.soundApproach = null;
                        ResetRoute(agent);
                    }
                }
            }
            if (agent.heardId == null || agent.platform != null || now < agent.routeAt) return;
            agent.routeAt = now + RouteRefreshSeconds;
            Vector3 floor = stage.OnFloor(agent.soundPosition);
            bool voice = now < agent.voicePriorityUntil;
            if (!voice && CanTravel(here, floor)) agent.route.Clear();
            else Route(agent, here, floor, investigateVoice: voice);
        }

        private static float SoundMemory(Vector3 start,Vector3 source,MapMonsterRoster.Species spec)=>
            Mathf.Max(spec.hearingMemory,Vector3.Distance(start,source)*2.5f/Mathf.Max(.5f,spec.chaseSpeed)+5f);

        private bool TryPlatformStep(Agent agent, RoomMember[] players, RoomMember detected,
            Action<RoomOrder> send)
        {
            float now = Time.time;
            int layers = Physics.DefaultRaycastLayers | stage.PlayerSolidMask;
            Vector3 here = agent.Actor.position;
            var spec = agent.slot.type;
            var platform = agent.platform;
            if (platform == null)
            {
                bool heard = agent.heardId != null && now < agent.soundRetryUntil;
                bool talking = detected != null && detected.id == agent.voiceSpeaker &&
                    now < agent.voicePriorityUntil;
                bool heardVisible = detected != null && (talking ||
                    (CanHear(here, SoundPosition(detected), detected.noise)));
                if ((!heard && !heardVisible) || now < agent.nextPlatformPlan) return false;

                agent.nextPlatformPlan = now + .75f;
                Vector3 source = heardVisible
                    ? talking ? Map002Rules.Vec(detected.p) : SoundPosition(detected)
                    : agent.soundPosition;
                if (stage.ExitProtected(source)) return false;
                platform = MonsterPlatformPursuit.Find(here, source, layers,
                    stage.OnFloor, CanTravel, PlatformPathClear, Blocks);
                if (platform == null) return false;

                agent.platform = platform;
                agent.platformDeadline = now + Mathf.Max(8f, Vector3.Distance(here, platform.Entry) /
                    Mathf.Max(.5f, spec.chaseSpeed) * 3f + 5f);
                agent.platformRouteAt = 0f;
                agent.route.Clear();
            }

            if (!platform.Valid)
            {
                agent.platform = null;
                agent.route.Clear();
                return false;
            }

            if (platform.Approaching)
            {
                bool leftSurface = detected != null &&
                    !platform.IsOnSurface(Map002Rules.Vec(detected.p));
                if (leftSurface || now >= agent.platformDeadline)
                {
                    agent.platform = null;
                    agent.route.Clear();
                    return false;
                }
                Vector3 entry = platform.Entry;
                if ((here - entry).sqrMagnitude <= .0625f)
                {
                    agent.route.Clear();
                    platform.StartClimbing();
                }
                else
                {
                    if (now >= agent.platformRouteAt)
                    {
                        agent.platformRouteAt = now + RouteRefreshSeconds;
                        if (CanTravel(here, entry)) agent.route.Clear();
                        else Route(agent, here, entry);
                    }
                    Vector3 next = agent.route.Count > 0 ? stage.Point(agent.route.Peek()) : entry;
                    if (CanTravel(here, next))
                    {
                        Vector3 direction = Vector3.ProjectOnPlane(next - here, Vector3.up);
                        if (direction.sqrMagnitude > .001f)
                            agent.Actor.rotation = Quaternion.Slerp(agent.Actor.rotation,
                                Quaternion.LookRotation(direction), Time.deltaTime * 11f);
                        agent.Actor.position = Vector3.MoveTowards(here, next,
                            spec.chaseSpeed * Time.deltaTime);
                        if (agent.route.Count > 0 && (agent.Actor.position - next).sqrMagnitude < .0064f)
                            agent.route.Dequeue();
                        Pose(agent, Motion.Chase);
                    }
                    else
                    {
                        agent.route.Clear();
                        agent.platformRouteAt = Mathf.Min(agent.platformRouteAt, now + BlockedRouteRetrySeconds);
                        Pose(agent, Motion.Idle);
                    }
                    return true;
                }
            }

            RoomMember victim = null;
            Vector3? target = null;
            if (platform.OnTop)
            {
                victim = detected ?? players.FirstOrDefault(member => member.id == agent.heardId &&
                    Vector3.Distance(Map002Rules.Vec(member.p), agent.soundPosition) <= 1.4f);
                if (victim != null)
                {
                    Vector3 position = Map002Rules.Vec(victim.p);
                    if (platform.IsOnSurface(position)) target = position;
                }

                if (target.HasValue && now >= agent.hitAfter &&
                    Vector3.Distance(here, target.Value) <= Mathf.Clamp(spec.attackRange, .15f, 2.2f) &&
                    PlatformPathClear(here, target.Value))
                {
                    Vector3 facing = Vector3.ProjectOnPlane(target.Value - here, Vector3.up);
                    if (facing.sqrMagnitude > .001f) agent.Actor.rotation = Quaternion.LookRotation(facing);
                    agent.attackUntil = now + agent.visual.AttackPoseSeconds;
                    agent.hitAfter = Mathf.Max(agent.attackUntil, now + Mathf.Max(.2f, spec.attackCooldown));
                    agent.attack++;
                    Pose(agent, Motion.Attack);
                    send(new RoomOrder { op = "hit", item = victim.id });
                    return true;
                }
            }

            if (!platform.Advance(agent.Actor, now, spec.chaseSpeed, target, PlatformPathClear, out bool moving))
            {
                agent.platform = null;
                agent.route.Clear();
                agent.heardId = null;
                agent.voicePriorityUntil = 0f;
                agent.repickAt = 0f;
                agent.nextPlatformPlan = now + 1f;
            }
            Pose(agent, moving ? Motion.Chase : Motion.Idle);
            return true;
        }

        private bool PlatformPathClear(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < .001f) return true;
            int layers = Physics.DefaultRaycastLayers | stage.PlayerSolidMask;
            return PlatformSweepClear(from + Vector3.up * .28f, delta / distance, distance, layers) &&
                PlatformSweepClear(from + Vector3.up * 1.4f, delta / distance, distance, layers);
        }

        private bool PlatformSweepClear(Vector3 origin, Vector3 direction, float distance, int layers)
        {
            int count = Physics.SphereCastNonAlloc(origin, .21f, direction, lineHits, distance, layers,
                QueryTriggerInteraction.Ignore);
            if (count == lineHits.Length)
                return !Physics.SphereCastAll(origin, .21f, direction, distance, layers,
                    QueryTriggerInteraction.Ignore).Any(hit => Blocks(hit.collider));
            for (int i = 0; i < count; i++)
                if (Blocks(lineHits[i].collider)) return false;
            return true;
        }

        private void Pose(Agent agent,Motion motion)
        {
            agent.motion=motion;
            agent.visual.Drive(motion,agent.attack);
            bool chasing = motion == Motion.Chase;
            bool detected = motion != Motion.Watched && (agent.targetId != null || agent.heardId != null);
            GameAudioRuntime.Monster(2, agent.audioIndex, agent.Actor.position, detected, chasing, host: true, walking: motion == Motion.Patrol);
        }

        private bool Sees(Agent agent,RoomMember player)
        {
            var spec=agent.slot.type;
            Vector3 origin=agent.Actor.position+Vector3.up*spec.eyeHeight;
            Vector3 target=Map002Rules.Vec(player.p)+Vector3.up*.85f;
            Vector3 offset=target-origin;
            float range=(spec.sightRange+extraSightRange+SightRangeIncrease)*stage.Layout.SightMultiplier(target);
            float angle=Mathf.Min(360,spec.fieldOfView+extraFieldOfView+FieldOfViewIncrease);
            return offset.sqrMagnitude<=range*range&&
                (offset.sqrMagnitude<.01f||Vector3.Dot(agent.Actor.forward,offset.normalized)>=
                Mathf.Cos(angle*.5f*Mathf.Deg2Rad))&&ClearShot(origin,target);
        }

        private bool ClearShot(Vector3 from,Vector3 to)
        {
            var delta=to-from;
            if(delta.sqrMagnitude<.001f) return true;
            LayerMask layers=roster!=null?roster.sightBlockers:(LayerMask)Physics.DefaultRaycastLayers;
            int count=Physics.RaycastNonAlloc(from,delta.normalized,lineHits,delta.magnitude,layers,QueryTriggerInteraction.Ignore);
            if(count==lineHits.Length)
            {
                foreach(var hit in Physics.RaycastAll(from,delta.normalized,delta.magnitude,layers,QueryTriggerInteraction.Ignore))
                    if(Blocks(hit.collider)) return false;
                return true;
            }
            for(int i=0;i<count;i++) if(Blocks(lineHits[i].collider)) return false;
            return true;
        }

        private static bool Blocks(Collider collider)=>collider!=null&&collider.GetComponentInParent<Map002Player>()==null;

        internal void Remote(RoomMonster[] data)
        {
            hosting=false;
            foreach(var agent in agents) agent.visual.gameObject.SetActive(false);
            remote.Draw(data,types,container,inferClips:true,halo:redGlow);
            if (data == null) return;
            for (int index = 0; index < data.Length; index++)
            {
                var enemy = data[index];
                if (enemy?.p == null) continue;
                var motion = (Motion)enemy.motion;
                GameAudioRuntime.Monster(2, index, Map002Rules.Vec(enemy.p),
                    motion != Motion.Watched && !string.IsNullOrEmpty(enemy.target), motion == Motion.Chase, host: false, walking: motion == Motion.Patrol);
            }
        }

        internal void BuildPreview(Map002Stage previewStage,Transform parent,RoomOrder plan,int previewSeed,string pose)
        {
            var previewRoster=GetComponent<MapMonsterRoster>();
            var previewTypes=MapMonsterRoster.Types(previewRoster,new[]{Legacy()});
            var points=previewStage.PatrolCells().Where(previewStage.MonsterOpen).Select(previewStage.Point).ToArray();
            var far=points.Where(at=>plan.spawns.All(p=>Vector3.Distance(at,Map002Rules.Vec(p))>20)).ToArray();
            foreach(var slot in MapMonsterRoster.Layout(previewTypes,previewSeed,points,null,previewRoster,monsterMarkers,far))
            {
                Vector3 position=previewStage.OnFloor(slot.position);
                if(!previewStage.MonsterTraverse(position,position,.72f))
                {
                    if(points.Length==0) continue;
                    position=points.OrderBy(at=>(at-position).sqrMagnitude).First();
                }
                var actor=Map002MonsterActor.Build(slot.type,parent,position,preview:true,halo:redGlow);
                actor.PosePreview(pose);
                Map002Stage.Text(actor.transform,Vector3.up*(2.9f*slot.type.scale+.15f),
                    actor.name,new Color(1,.43f,.38f),.055f);
            }
        }

        internal static void CreateVisual(Map002Stage stage,Transform root)
        {
            Map002MonsterActor.Build(stage.Monsters.Legacy(),root,root.position,true);
        }

        private bool CanReachRaised(Vector3 from, Vector3 target)
        {
            Vector3 delta = target - from;
            if (delta.y <= .2f || delta.y > RaisedAttackHeight ||
                delta.sqrMagnitude > RaisedAttackReach * RaisedAttackReach) return false;

            Vector3 chest = from + Vector3.up * 1.05f;
            Vector3 hand = from + Vector3.up * (delta.y + .45f);
            Vector3 contact = target + Vector3.up * .45f;
            return ClearShot(chest, contact) ||
                (ClearShot(chest, hand) && ClearShot(hand, contact));
        }

        private Vector3? RaisedAttackPoint(Vector3 here, Vector3 target)
        {
            Vector3? best = null;
            float bestDistance = float.PositiveInfinity;
            Vector3 flatTarget = stage.OnFloor(target);
            if (target.y - flatTarget.y <= .2f) return null;
            foreach (float radius in RaisedAttackOffsets)
            {
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI / 8f;
                    Vector3 candidate = stage.OnFloor(target + new Vector3(
                        Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                    float distance = (candidate - here).sqrMagnitude;
                    if (distance >= bestDistance || !CanReachRaised(candidate, target) ||
                        !CanTravel(candidate, candidate)) continue;
                    best = candidate;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static readonly float[] RaisedAttackOffsets = { 1.15f, 1.65f, 2f };

        private bool CanTravel(Vector3 from, Vector3 to) =>
            stage.MonsterTraverse(from, to) && stage.MonsterTraverse(to, to) &&
            WallClear(from, to, .28f);

        private bool WallClear(Vector3 from, Vector3 to, float radius)
        {
            Vector3 origin = stage.OnFloor(from) + Vector3.up * 1.05f;
            Vector3 delta = stage.OnFloor(to) + Vector3.up * 1.05f - origin;
            float distance = delta.magnitude;
            if (distance < .001f) return true;
            int layers = Physics.DefaultRaycastLayers | stage.PlayerSolidMask;
            Vector3 direction = delta / distance;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, lineHits, distance,
                layers, QueryTriggerInteraction.Ignore);
            if (count == lineHits.Length)
                return !Physics.SphereCastAll(origin, radius, direction, distance, layers,
                    QueryTriggerInteraction.Ignore).Any(hit => Blocks(hit.collider));

            for (int i = 0; i < count; i++)
                if (Blocks(lineHits[i].collider)) return false;
            return true;
        }

        private Vector2Int? NearestFrom(Vector3 at)
        {
            var node = stage.Cell(at);
            if (stage.MonsterOpen(node) && CanTravel(at, stage.Point(node))) return node;
            foreach (var candidate in routes.OrderBy(c => (stage.Point(c) - at).sqrMagnitude).Take(32))
                if (CanTravel(at, stage.Point(candidate))) return candidate;
            return null;
        }

        private void Route(Agent agent,Vector3 here,Vector3 destination,bool investigateVoice=false)
        {
            var startNode = NearestFrom(here);
            if (startNode == null) return;
            var start = startNode.Value;

            // A point next to a wall may fit a player but leave no room for a monster.
            // Try nearby open nodes with a clear line to the sound, on its side of the wall.
            Vector2Int[] goals;
            Vector3? raisedApproach = investigateVoice ? RaisedAttackPoint(here, agent.soundPosition) : null;
            if (raisedApproach.HasValue && CanTravel(here, raisedApproach.Value))
            {
                agent.soundApproach = raisedApproach;
                agent.route.Clear();
                return;
            }
            if (raisedApproach.HasValue)
            {
                Vector3 point = raisedApproach.Value;
                goals = routes.OrderBy(cell => (stage.Point(cell) - point).sqrMagnitude)
                    .Take(24)
                    .Where(cell => CanTravel(stage.Point(cell), point))
                    .Take(4)
                    .ToArray();
                if (goals.Length == 0) raisedApproach = null;
            }
            else goals = Array.Empty<Vector2Int>();

            if (investigateVoice && !raisedApproach.HasValue)
            {
                goals = routes.OrderBy(cell => (stage.Point(cell) - destination).sqrMagnitude)
                    .Take(24)
                    .Where(cell => WallClear(stage.Point(cell), destination, .03f))
                    .Take(4)
                    .ToArray();
            }
            else if (!investigateVoice)
            {
                var node = NearestFrom(destination);
                goals = node.HasValue ? new[] { node.Value } : routes
                    .OrderBy(cell => (stage.Point(cell) - destination).sqrMagnitude)
                    .Take(16).Where(cell => WallClear(stage.Point(cell), destination, .03f))
                    .Take(3).ToArray();
            }
            if (goals.Length == 0) return;

            int Estimate(Vector2Int cell) => goals.Min(goal => Distance(cell, goal));
            var open=new SortedSet<(int score,int sequence,Vector2Int node)>(
                Comparer<(int score,int sequence,Vector2Int node)>.Create((a,b)=>{
                    int compare=a.score.CompareTo(b.score);
                    return compare==0?a.sequence.CompareTo(b.sequence):compare;
                }));
            var previous=new Dictionary<Vector2Int,Vector2Int>{{start,start}};
            var cost=new Dictionary<Vector2Int,int>{{start,0}};
            int sequence=0;
            open.Add((Estimate(start),sequence++,start));
            Vector2Int? reached = null;
            while(open.Count>0)
            {
                var current=open.Min;
                open.Remove(current);
                if (goals.Contains(current.node)) { reached = current.node; break; }
                int price=cost[current.node]+1;
                foreach(var step in Steps)
                {
                    var next=current.node+step;
                    if(cost.TryGetValue(next,out var old)&&old<=price || !stage.MonsterOpen(next)||
                       !CanTravel(stage.Point(current.node),stage.Point(next))) continue;
                    cost[next]=price; previous[next]=current.node;
                    open.Add((price+Estimate(next),sequence++,next));
                }
            }
            if (!reached.HasValue) return;
            Vector2Int end = reached.Value;
            agent.route.Clear();
            if (investigateVoice)
            {
                agent.soundApproach = raisedApproach ?? stage.Point(end);
                if (debugVoiceNoise)
                    Debug.DrawLine(agent.soundApproach.Value + Vector3.up, destination + Vector3.up, Color.magenta, 3f);
            }
            var path=new Stack<Vector2Int>();
            for(var cell=end;cell!=start;cell=previous[cell]) path.Push(cell);
            if((stage.Point(start)-here).sqrMagnitude>.0064f) agent.route.Enqueue(start);
            foreach(var p in path) agent.route.Enqueue(p);
        }
        private static int Distance(Vector2Int a,Vector2Int b)=>Mathf.Abs(a.x-b.x)+Mathf.Abs(a.y-b.y);
    }
}
