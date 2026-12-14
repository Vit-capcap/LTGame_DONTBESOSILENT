using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PressurePump.Player;
using Detection=PressurePump.Rooms.MapMonsterRoster.Detection;
using Motion=PressurePump.Rooms.MonsterActor.Motion;

namespace PressurePump.Rooms
{
    internal sealed class RoundHunts
    {
        private sealed class Agent
        {
            public MapMonsterRoster.Slot slot;
            public MonsterActor actor;
            public Vector3 point,noisePoint;
            public float nextTarget,soundUntil,hitAfter,attackUntil;
            public string target, heardId, lastHitPlayer, lastSeenPlayer;
            public bool awake;
            public Vector3 lastSeenPoint;
            public float investigateUntil;
            public int attackVersion,route,waypoint,lastImpact;
            public int formationIndex;
            public Vector3[] chaseRoute = Array.Empty<Vector3>();
            public int chaseWaypoint;
            public Vector3 localDetour;
            public float nextChaseRoute, detourUntil, stuckSince;
            public Motion motion;
        }

        private const float Map003SightMemory = 4f;
        private const float RouteRefreshSeconds = 4f;
        private static readonly int[] DetourAngles = { 45, -45, 75, -75, 105, -105, 140, -140 };
        private static readonly float[] AvoidAngles={0,35,-35,70,-70,105,-105};
        private readonly RoundContent content;
        private readonly RoundMapAnchors anchors;
        private readonly Map002 map2;
        private readonly Map003 map3;
        private readonly MapMonsterRoster roster;
        private readonly GameObject root;
        private readonly List<Agent> agents=new List<Agent>();
        private readonly RemoteMonsters remote=new RemoteMonsters();
        private readonly List<Vector3[]> routes=new List<Vector3[]>();
        private readonly RaycastHit[] hits=new RaycastHit[24];
        private MapMonsterRoster.Species[] types;
        private bool initialized,hosting;
        public bool Paused { get; set; }

        public RoundHunts(RoundContent content,RoundMapAnchors anchors,Map002 map2,Map003 map3)
        {
            this.content=content;this.anchors=anchors;this.map2=map2;this.map3=map3;
            Component map=map2!=null?(Component)map2:map3;
            roster=map?.GetComponent<MapMonsterRoster>();
            root=new GameObject("Quái vật của trận");
            if(map!=null) root.transform.SetParent(map.transform,false);
        }

        public RoomMonster[] Snapshot()=>agents.Select(agent=>new RoomMonster
        {
            p=RoomFlow.Vec(agent.actor.transform.position),yaw=agent.actor.transform.eulerAngles.y,
            species=agent.slot.typeIndex,motion=(int)agent.motion,attack=agent.attackVersion,
            target=map3!=null?agent.target:null
        }).ToArray();

        internal bool HasTarget(string playerId) =>
            !string.IsNullOrEmpty(playerId) && agents.Any(agent => agent.target == playerId);

        public void DrawRemote(RoomState state)
        {
            foreach(var agent in agents) agent.actor.gameObject.SetActive(false);
            hosting=false;
            remote.Draw(state.monsters,Types(state.map),root.transform,inferClips:map3!=null);
        }

        public void Tick(RoomState state,Action<RoomOrder> send)
        {
            if (map3 != null) Physics.SyncTransforms();
            if(!hosting)
            {
                remote.Hide();
                if(!initialized) Init(state);
                var saved=state.monsters??Array.Empty<RoomMonster>();
                for(int i=0;i<agents.Count;i++)
                {
                    var agent=agents[i];
                    agent.actor.gameObject.SetActive(true);
                    if(i>=saved.Length||saved[i]?.p==null) continue;
                    agent.actor.transform.SetPositionAndRotation(RoomFlow.Vec(saved[i].p),Quaternion.Euler(0,saved[i].yaw,0));
                    agent.attackVersion=saved[i].attack;
                    if (map3 != null)
                    {
                        agent.target = null;
                        agent.investigateUntil = 0f;
                        ResetMap003Route(agent);
                    }
                }
                hosting=true;
            }

            var members = state.players ?? Array.Empty<RoomMember>();
            var protectedPlayers = new HashSet<string>(members.Where(p => map3 != null && p?.p != null &&
                (p.exited || map3.MonsterExitProtected(RoomFlow.Vec(p.p)))).Select(p => p.id));
            var alive=members.Where(p=>p!=null&&!p.dead&&!p.exited&&!p.down&&p.p!=null&&!protectedPlayers.Contains(p.id)).ToArray();
            foreach(var agent in agents)
            {
                if(Paused)
                {
                    Pose(agent,Motion.Watched);
                    continue;
                }
                if (map3 != null && (protectedPlayers.Contains(agent.target) || protectedPlayers.Contains(agent.lastSeenPlayer)))
                {
                    agent.target = agent.lastSeenPlayer = null;
                    agent.investigateUntil = agent.attackUntil = 0f;
                    ResetMap003Route(agent);
                }
                Step(agent,alive,state.impacts,send);
            }
        }

        private void Step(Agent agent,RoomMember[] players,RoomImpact[] impacts,Action<RoomOrder> send)
        {
            var spec=agent.slot.type;
            Vector3 here=agent.actor.transform.position;
            float now=Time.time;
            Vector3 destination=here;
            RoomMember victim=null;
            bool pursuit=false;
            if (map3 != null)
            {
                if (now < agent.attackUntil) { Pose(agent, Motion.Attack); return; }

                victim = NearestMap003Player(agent, players, here);
                if (victim != null)
                {
                    if (agent.lastSeenPlayer != victim.id) ResetMap003Route(agent);
                    agent.target = victim.id;
                    agent.lastSeenPlayer = victim.id;
                    agent.lastSeenPoint = RoomFlow.Vec(victim.p);
                    agent.investigateUntil = now + Map003SightMemory;
                }
                else
                {
                    agent.target = null;
                }

                if (players.Any(player => LooksAt(player, here, spec)))
                {
                    Pose(agent, Motion.Watched);
                    return;
                }

                if (victim == null)
                {
                    if (now >= agent.investigateUntil || (here - agent.lastSeenPoint).sqrMagnitude < .64f)
                    {
                        agent.investigateUntil = 0f;
                        ResetMap003Route(agent);
                        Pose(agent, Motion.Idle);
                        return;
                    }
                    pursuit = true;
                    destination = RouteTowards(agent, agent.lastSeenPoint, approachPlayer: false);
                }
            }
            else if(spec.detection==Detection.Watched)
            {
                if(!agent.awake)
                    agent.awake=players.Any(p=>(agent.slot.darkRoom==null||agent.slot.darkRoom.Contains(RoomFlow.Vec(p.p)))&&
                        Vector3.Distance(here,RoomFlow.Vec(p.p))<=spec.sightRange);
                if(!agent.awake) { Pose(agent,Motion.Idle); return; }
                if(players.Any(p=>LooksAt(p,here,spec)))
                { Pose(agent,Motion.Watched); return; }
                victim=players.Where(p=>(agent.slot.darkRoom==null||agent.slot.darkRoom.Contains(RoomFlow.Vec(p.p)))&&
                    Mathf.Abs(RoomFlow.Vec(p.p).y-here.y)<2.7f)
                    .OrderBy(p=>(RoomFlow.Vec(p.p)-here).sqrMagnitude).FirstOrDefault();
            }
            else if(spec.detection==Detection.Sight||spec.detection==Detection.SightAndSound)
            {
                var visible=players.Where(p=>Sees(agent,p));
                victim=visible.OrderBy(p=>(RoomFlow.Vec(p.p)-here).sqrMagnitude).FirstOrDefault();
                agent.target=victim?.id;
                if (victim != null) agent.heardId = null;
            }

            if(victim!=null)
            {
                pursuit=true;
                destination=RoomFlow.Vec(victim.p);
                if (map3 != null) destination = RouteTowards(agent, destination);
            }
            else if(map3==null&&spec.detection!=Detection.Watched)
            {
                destination=PatrolGoal(agent);
                if(spec.detection==Detection.Sound||spec.detection==Detection.SightAndSound)
                {
                    if(now>=agent.soundUntil) agent.heardId=null;
                    if (impacts != null)
                    {
                        float closest = agent.heardId == null ? float.PositiveInfinity : (agent.noisePoint - here).sqrMagnitude;
                        foreach (var impact in impacts)
                        {
                            if (impact?.p == null || impact.sequence <= agent.lastImpact) continue;
                            agent.lastImpact = impact.sequence;
                            Vector3 source = RoomFlow.Vec(impact.p);
                            float distance = (source - here).sqrMagnitude;
                            float hearingRange = spec.hearingRange * Mathf.Clamp01(impact.noise);
                            if (impact.noise < spec.noiseThreshold || Mathf.Abs(source.y - here.y) >= 3f ||
                                distance > hearingRange * hearingRange || distance >= closest) continue;
                            closest = distance;
                            agent.heardId = impact.kind == "throw" ? "" : impact.player ?? "";
                            agent.noisePoint = source;
                            agent.soundUntil = now + spec.hearingMemory;
                        }
                    }
                    if(agent.heardId==null)
                    {
                        var heard=players.Where(p=>Mathf.Abs(RoomFlow.Vec(p.p).y-here.y)<3&&p.noise>=spec.noiseThreshold&&
                            Vector3.Distance(here,RoomFlow.Vec(p.p))<=spec.hearingRange*Mathf.Clamp01(p.noise))
                            .OrderBy(p=>(RoomFlow.Vec(p.p)-here).sqrMagnitude)
                            .ThenByDescending(p=>p.noise).FirstOrDefault();
                        if(heard!=null)
                        {
                            agent.heardId=heard.id; agent.noisePoint=RoomFlow.Vec(heard.p);
                            agent.soundUntil=now+spec.hearingMemory;
                        }
                    }
                    if(agent.heardId!=null)
                    {
                        pursuit=true; destination=agent.noisePoint;
                        if(Vector3.Distance(here,destination)<Mathf.Clamp(spec.attackRange,.15f,2.2f))
                        {
                            victim=players.FirstOrDefault(p=>p.id==agent.heardId&&
                                Vector3.Distance(RoomFlow.Vec(p.p),destination)<spec.attackRange);
                            agent.heardId=null;
                        }
                    }
                }
            }

            float range=Mathf.Clamp(spec.attackRange,.15f,2.2f);
            if(victim!=null && now>=agent.hitAfter&&Vector3.Distance(here,RoomFlow.Vec(victim.p))<=range&&
                Clear(here+Vector3.up*.8f,RoomFlow.Vec(victim.p)+Vector3.up*.8f))
            {
                agent.hitAfter=now+Mathf.Max(.2f,spec.attackCooldown);
                agent.attackUntil=now+agent.actor.AttackPoseSeconds;
                agent.attackVersion++;
                send(new RoomOrder{op="hit",item=victim.id});
                if (map3 != null)
                {
                    agent.lastHitPlayer = victim.id;
                    agent.target = null;
                    agent.investigateUntil = 0f;
                    ResetMap003Route(agent);
                }
            }
            if(now<agent.attackUntil) { Pose(agent,Motion.Attack); return; }
            bool moved=Walk(agent,destination,pursuit?spec.chaseSpeed:spec.patrolSpeed);
            if (map3 != null)
                agent.stuckSince = moved ? 0f : agent.stuckSince == 0f ? Time.time : agent.stuckSince;
            Pose(agent,moved?(pursuit&&map3==null?Motion.Chase:Motion.Patrol):Motion.Idle);
        }

        private RoomMember NearestMap003Player(Agent agent, RoomMember[] players, Vector3 here)
        {
            var room = map3.Rooms?.FirstOrDefault(candidate => candidate != null && candidate.Contains(here + Vector3.up * .1f));
            var settings = map3.MonsterSettings;
            float range = room != null
                ? (settings != null ? agent.slot.type.sightRange : Map003Monster.DefaultRoomDetectionRadius)
                : (settings != null ? settings.hallwayDetectionRadius : Map003Monster.DefaultHallwayDetectionRadius);
            bool pursuing = agent.investigateUntil > Time.time;
            Vector3 eye = here + Vector3.up * Mathf.Max(.5f, agent.slot.type.eyeHeight);
            RoomMember nearest = null;
            float bestDistance = float.PositiveInfinity;
            foreach (var player in players)
            {
                if (player.id == agent.lastHitPlayer) continue;
                Vector3 feet = RoomFlow.Vec(player.p);
                float distance = (feet - here).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bool inSameRoom = room != null && room.Contains(feet + Vector3.up * .1f);
                if (room != null && !inSameRoom && !pursuing) continue;
                if (distance > range * range || !Clear(eye, feet + Vector3.up * .85f)) continue;

                bestDistance = distance;
                nearest = player;
            }
            return nearest;
        }

        private static void ResetMap003Route(Agent agent)
        {
            agent.chaseRoute = Array.Empty<Vector3>();
            agent.chaseWaypoint = 0;
            agent.nextChaseRoute = agent.detourUntil = agent.stuckSince = 0f;
        }

        private void Pose(Agent agent,Motion motion)
        {
            agent.motion=motion;
            agent.actor.Drive(motion,agent.attackVersion);
        }

        private Vector3 PatrolGoal(Agent agent)
        {
            if(routes.Count==0) return agent.slot.position;
            var nodes=routes[agent.route];
            if(Vector3.Distance(agent.actor.transform.position,agent.point)<1.1f||Time.time>=agent.nextTarget)
            {
                agent.waypoint=(agent.waypoint+1)%nodes.Length;
                agent.point=nodes[agent.waypoint];
                agent.nextTarget=Time.time+18;
            }
            return agent.point;
        }

        private Vector3 ApproachPosition(Agent agent, Vector3 target)
        {
            float range = Mathf.Clamp(agent.slot.type.attackRange, .15f, 2.2f);
            float offset = Mathf.Min(range * .75f, Mathf.Max(.4f, SeparationSetting()));
            var side = Quaternion.Euler(0f, agent.formationIndex * 137.508f, 0f) * Vector3.forward;
            var desired = target + side * offset;
            return desired;
        }

        private Vector3 RouteTowards(Agent agent, Vector3 target, bool approachPlayer = true)
        {
            Vector3 here = agent.actor.transform.position;
            float now = Time.time;
            bool onStairs = map3.OnMonsterStairs(here);
            Vector3 approach = approachPlayer ? ApproachPosition(agent, target) : target;
            if (!CanPlanMap003Edge(agent, target, approach)) approach = target;

            while (agent.chaseWaypoint < agent.chaseRoute.Length &&
                Vector3.Distance(here, agent.chaseRoute[agent.chaseWaypoint]) < (onStairs ? .35f : .7f))
                agent.chaseWaypoint++;

            if (now >= agent.nextChaseRoute)
            {
                bool direct = map3.ShareMonsterStairs(here, target) ||
                    !onStairs && Mathf.Abs(here.y - approach.y) < .65f &&
                    CanPlanMap003Edge(agent, here, approach);
                var route = direct ? Array.Empty<Vector3>() :
                    map3.FindMonsterRoute(here, target, (from, to) => CanPlanMap003Edge(agent, from, to));
                if (direct || route.Length > 0)
                {
                    agent.chaseRoute = route;
                    agent.chaseWaypoint = 0;
                }
                agent.nextChaseRoute = now + RouteRefreshSeconds;
            }

            if (now < agent.detourUntil && Vector3.Distance(here, agent.localDetour) > .45f &&
                CanPlanMap003Edge(agent, here, agent.localDetour)) return agent.localDetour;

            Vector3 step = here;
            if (agent.chaseWaypoint < agent.chaseRoute.Length)
                step = agent.chaseRoute[agent.chaseWaypoint];
            else if (map3.ShareMonsterStairs(here, target) ||
                Mathf.Abs(here.y - approach.y) < .65f && CanPlanMap003Edge(agent, here, approach))
                step = approach;
            if (!onStairs && agent.stuckSince > 0f && now - agent.stuckSince > .45f &&
                (step - here).sqrMagnitude > .09f)
            {
                if (agent.detourUntil <= now)
                {
                    agent.detourUntil = now + .5f;
                    agent.nextChaseRoute = Mathf.Min(agent.nextChaseRoute, now + .5f);
                    if (TryLocalDetour(agent, step)) return agent.localDetour;
                    agent.localDetour = here;
                }
            }
            return step;
        }

        private bool CanPlanMap003Edge(Agent agent, Vector3 from, Vector3 to)
        {
            var delta = Vector3.ProjectOnPlane(to - from, Vector3.up);
            float length = delta.magnitude;
            if (length < .05f) return true;
            return !map3.BlocksMonsterAtExit(from, to, BodyRadius(agent.slot.type.scale)) &&
                CanSweepBody(from, delta / length, length, agent.slot.type.scale);
        }

        private bool TryLocalDetour(Agent agent, Vector3 goal)
        {
            Vector3 here = agent.actor.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(goal - here, Vector3.up).normalized;
            if (forward.sqrMagnitude < .001f) forward = agent.actor.transform.forward;
            foreach (int turn in DetourAngles)
            {
                int chosen = agent.formationIndex % 2 == 0 ? turn : -turn;
                var direction = Quaternion.Euler(0f, chosen, 0f) * forward;
                var probe = here + direction * 3f;
                if (!map3.TryGetChaseGround(probe, out float y)) continue;
                probe.y = y;
                if (!CanPlanMap003Edge(agent, here, probe) ||
                    !CanPassOtherMonsters(agent, here, Vector3.MoveTowards(here, probe, .35f))) continue;
                agent.localDetour = probe;
                agent.detourUntil = Time.time + 1.6f;
                return true;
            }
            return false;
        }

        private static bool IsInsideRoom(Agent agent, Vector3 point) =>
            agent.slot.darkRoom == null || agent.slot.darkRoom.Contains(point);

        private float SeparationSetting() => Mathf.Max(.3f, map3.MonsterSettings?.minimumSeparation ?? 1f);

        private bool CanPassOtherMonsters(Agent agent, Vector3 start, Vector3 next)
        {
            foreach (var other in agents)
            {
                if (other == agent || !other.actor.gameObject.activeInHierarchy) continue;
                Vector3 point = other.actor.transform.position;
                if (Mathf.Abs(point.y - start.y) >= 2f) continue;
                point.y = start.y;
                float separate = RequiredSeparation(agent, other);
                float before = (start - point).sqrMagnitude;
                Vector3 step = next - start;
                float t = Mathf.Clamp01(Vector3.Dot(point - start, step) / step.sqrMagnitude);
                float nearest = (start + step * t - point).sqrMagnitude;
                if (nearest >= separate * separate) continue;
                // Cho quái đang chồng nhau lùi ra, nhưng cấm bước lấn sâu thêm.
                if (before < separate * separate && t <= .001f && (next - point).sqrMagnitude > before) continue;
                return false;
            }
            return true;
        }

        private float RequiredSeparation(Agent a, Agent b) =>
            Mathf.Max(SeparationSetting(), BodyRadius(a.slot.type.scale) + BodyRadius(b.slot.type.scale) + .08f);

        private static float BodyRadius(float scale) => Mathf.Clamp(.3f * scale, .22f, .65f);

        private bool Walk(Agent agent,Vector3 target,float speed)
        {
            var t=agent.actor.transform;
            Vector3 start=t.position;
            Vector3 delta=Vector3.ProjectOnPlane(target-start,Vector3.up);
            float distance=delta.magnitude;
            if(distance<.06f) return false;
            Vector3 direction=delta/distance;
            float length=Mathf.Min(speed*Time.deltaTime,distance);
            if (map3 != null) length = Mathf.Min(length, .35f);
            if (length <= .0001f) return false;
            foreach(float turn in AvoidAngles)
            {
                float angle = map3 != null && agent.formationIndex % 2 != 0 ? -turn : turn;
                var forward=Quaternion.Euler(0,angle,0)*direction;
                Vector3 next=start+forward*length;
                if (map3 == null && !IsInsideRoom(agent, next)) continue;
                Vector3 sweep = start;
                if (map3 != null)
                {
                    if (!map3.TryGetChaseGround(next, out float y)) continue;
                    next.y = y;
                    if (map3.BlocksMonsterAtExit(start, next, BodyRadius(agent.slot.type.scale))) continue;
                    sweep.y = Mathf.Max(start.y, y);
                }
                bool clear = map3 != null
                    ? CanPassOtherMonsters(agent, start, next) && CanSweepBody(sweep, forward, length, agent.slot.type.scale)
                    : Clear(start + Vector3.up * .72f, start + Vector3.up * .72f + forward * (length + .45f), movement: true);
                if (!clear) continue;
                t.position=next;
                t.rotation=Quaternion.RotateTowards(t.rotation,Quaternion.LookRotation(forward),540*Time.deltaTime);
                return true;
            }
            return false;
        }

        private bool CanSweepBody(Vector3 feet, Vector3 direction, float distance, float scale)
        {
            float radius = BodyRadius(scale);
            float height = Mathf.Clamp(1.65f * scale, 1.15f, 2.75f);
            Vector3 bottom = feet + Vector3.up * (radius + .06f);
            Vector3 top = feet + Vector3.up * Mathf.Max(radius + .06f, height - radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, hits, distance + .04f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
                return !Physics.CapsuleCastAll(bottom, top, radius, direction, distance + .04f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(BlocksStep);
            for (int i = 0; i < count; i++)
                if (BlocksStep(hits[i])) return false;
            return true;

            bool BlocksStep(RaycastHit hit) => Blocks(hit.collider) &&
                (map3 == null || !map3.IsMonsterStepCollider(hit.collider) ||
                    hit.collider.bounds.max.y > feet.y + .23f);
        }

        private bool LooksAt(RoomMember player,Vector3 here,MapMonsterRoster.Species spec)
        {
            if(player.facing==null) return false;
            Vector3 eye=player.camera!=null?RoomFlow.Vec(player.camera):RoomFlow.Vec(player.p)+Vector3.up*1.55f;
            Vector3 forward=RoomFlow.Vec(player.facing).normalized;
            Vector3 right=Vector3.Cross(Vector3.up,forward).normalized;
            if(right.sqrMagnitude<.001f) right=Vector3.right;
            Vector3 up=Vector3.Cross(forward,right);
            Vector3 feet = RoomFlow.Vec(player.p);
            bool torch = !player.down && player.heldActive && player.held == "flashlight";
            bool cloaked = map3?.MonsterSettings?.hideUntilFlashlight == true && map3.IsVisionDarkRoom(here);
            float slope = Mathf.Tan(Mathf.Clamp(player.verticalFov > 0f ? player.verticalFov : 65f, 10f, 150f) * Mathf.Deg2Rad * .5f);
            float aspect = player.aspect > 0f ? player.aspect : 1.77f;
            Vector3 sample = here + Vector3.up * Mathf.Clamp(spec.eyeHeight, .4f, 3f);
            if (Visible(sample)) return true;
            // When a corner hides the centre, a visible shoulder or head is enough to freeze a Map003 monster.
            if (map3 == null) return false;
            float radius = BodyRadius(spec.scale);
            return Visible(sample + right * radius) || Visible(sample - right * radius) ||
                Visible(sample + Vector3.up * radius);

            bool Visible(Vector3 point)
            {
                Vector3 offset = point - eye;
                float range = map3 != null ? map3.VisionLimitAt(feet, forward, offset, torch) : spec.watchedRange;
                if (cloaked && (!torch || map3.ItemActions == null ||
                    Vector3.Dot(forward, offset.normalized) < Mathf.Cos(map3.ItemActions.TorchAngle * .5f * Mathf.Deg2Rad))) return false;
                float depth = Vector3.Dot(offset, forward);
                if (depth <= 0f || offset.sqrMagnitude > range * range) return false;
                float height = depth * slope;
                return Mathf.Abs(Vector3.Dot(offset, right)) <= height * aspect &&
                    Mathf.Abs(Vector3.Dot(offset, up)) <= height && Clear(eye, point);
            }
        }

        private bool Sees(Agent agent,RoomMember player)
        {
            var spec=agent.slot.type;
            var t=agent.actor.transform;
            Vector3 eye=t.position+Vector3.up*spec.eyeHeight;
            Vector3 target=RoomFlow.Vec(player.p)+Vector3.up*.85f;
            Vector3 offset=target-eye;
            return offset.sqrMagnitude<=spec.sightRange*spec.sightRange&&
                (offset.sqrMagnitude<.01f||Vector3.Dot(offset.normalized,t.forward)>=Mathf.Cos(spec.fieldOfView*.5f*Mathf.Deg2Rad))&&
                Clear(eye,target);
        }

        private bool Clear(Vector3 a,Vector3 b,bool movement=false)
        {
            Vector3 delta=b-a;
            if(delta.sqrMagnitude<.001f) return true;
            int mask = movement ? Physics.DefaultRaycastLayers :
                map3?.MonsterSettings?.sightBlockers.value ?? (roster != null ? roster.sightBlockers.value : content.visibilityLayers.value);
            int count=Physics.RaycastNonAlloc(a,delta.normalized,hits,delta.magnitude,mask,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)
            {
                foreach(var hit in Physics.RaycastAll(a,delta.normalized,delta.magnitude,mask,QueryTriggerInteraction.Ignore))
                    if(Blocks(hit.collider)) return false;
                return true;
            }
            for(int i=0;i<count;i++) if(Blocks(hits[i].collider)) return false;
            return true;
        }

        private bool Blocks(Collider collider)=>collider!=null&&!collider.transform.IsChildOf(root.transform)&&
            (map3 == null || !Map003TestBots.IsBotBody(collider)) &&
            collider.GetComponentInParent<WorkerMotor>()==null&&collider.GetComponentInParent<Map002TestPlayer>()==null&&
            collider.GetComponentInParent<Map003TestPlayer>()==null;

        private MapMonsterRoster.Species[] Types(string map)
        {
            if(types!=null) return types;
            if (map3 != null && map3.MonsterSettings != null) return types = map3.MonsterSettings.Types();
            var old=anchors!=null&&anchors.monstersOverride?.Length>0?anchors.monstersOverride:content.FindLevel(map)?.creatures;
            var fallback=old?.Where(spec=>spec!=null).Select(spec=>MapMonsterRoster.FromLegacy(spec,map,content.watchDistance)).ToArray();
            if(fallback==null||fallback.Length==0) fallback=new[]{MapMonsterRoster.DefaultFor(map)};
            return types=MapMonsterRoster.Types(roster,fallback);
        }

        private void SpreadInitialPosition(Agent agent)
        {
            Vector3 start = agent.actor.transform.position;
            bool crowded = agents.Any(other =>
            {
                Vector3 delta = other.actor.transform.position - start;
                float clearance = RequiredSeparation(agent, other);
                return Mathf.Abs(delta.y) < 2f && delta.x * delta.x + delta.z * delta.z < clearance * clearance;
            });
            if (!crowded) return;

            float step = SeparationSetting();
            for (int ring = 1; ring <= 3; ring++)
            for (int i = 0; i < 8; i++)
            {
                var direction = Quaternion.Euler(0f, agent.formationIndex * 137.508f + i * 45f, 0f) * Vector3.forward;
                var candidate = start + direction * (step * ring);
                if (!IsInsideRoom(agent, candidate) || map3.BlocksMonsterAtExit(start, candidate, BodyRadius(agent.slot.type.scale)) ||
                    !CanSweepBody(start, direction, step * ring, agent.slot.type.scale) ||
                    !CanPassOtherMonsters(agent, start, candidate) ||
                    agents.Any(other =>
                    {
                        Vector3 delta = other.actor.transform.position - candidate;
                        float clearance = RequiredSeparation(agent, other);
                        return Mathf.Abs(delta.y) < 2f && delta.x * delta.x + delta.z * delta.z < clearance * clearance;
                    })) continue;

                agent.actor.transform.position = candidate;
                return;
            }
        }

        private void Init(RoomState state)
        {
            initialized=true;
            var points=MapMonsterRoster.MapPoints(map2,map3).ToList();
            var old=anchors?.monsterSpawns;
            if(points.Count==0)
                points.AddRange((state.items??Array.Empty<RoomItem>()).Where(item=>item?.p!=null).Select(item=>RoomFlow.Vec(item.p)));
            if(map2?.PatrolRoutes!=null)
                foreach(var route in map2.PatrolRoutes)
                {
                    var nodes=route?.Where(p=>p!=null).Select(p=>p.position).ToArray();
                    if(nodes!=null&&nodes.Length>0) routes.Add(nodes);
                }
            if(routes.Count==0&&points.Count>0) routes.Add(points.ToArray());
            foreach(var slot in MapMonsterRoster.Layout(Types(state.map),state.seed,points,map3,roster,old))
            {
                var actor=MonsterActor.Build(slot.type,root.transform,slot.position,inferClips:map3!=null);
                var agent=new Agent{slot=slot,actor=actor,point=slot.position,formationIndex=agents.Count};
                if (map3 != null) SpreadInitialPosition(agent);
                if(routes.Count>0)
                {
                    agent.route=Enumerable.Range(0,routes.Count).OrderBy(i=>
                        routes[i].Min(point=>(point-slot.position).sqrMagnitude)).First();
                    var path=routes[agent.route];
                    agent.waypoint=Enumerable.Range(0,path.Length).OrderBy(i=>(path[i]-slot.position).sqrMagnitude).First();
                    agent.point=path[agent.waypoint];
                }
                agent.nextTarget=Time.time+18;
                agents.Add(agent);
            }
        }
    }
}
