using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PressurePump.MapOne;

namespace PressurePump.Rooms
{
    [DisallowMultipleComponent]
    public sealed class MapMonsterRoster : MonoBehaviour
    {
        public enum Detection { Sound, Sight, SightAndSound, Watched }

        [Serializable]
        public sealed class Species
        {
            public string label="Quái vật";
            public GameObject prefab;
            [Range(0,24)] public int count=4;
            [Min(.05f)] public float scale=1;
            public Vector3 modelOffset;
            public float yawOffset;
            [Min(.05f)] public float patrolSpeed=2.2f,chaseSpeed=5.1f;
            [Header("Phát hiện người chơi")]
            public Detection detection=Detection.Sound;
            [Min(0)] public float hearingRange=65;
            [Range(.01f,1.5f)] public float noiseThreshold=.43f;
            [Min(.25f)] public float hearingMemory=8;
            [Min(0)] public float sightRange=45;
            [Range(5,360)] public float fieldOfView=115;
            [Min(.1f)] public float eyeHeight=1.15f;
            [Min(0)] public float watchedRange=100;
            [Range(.15f,2.2f)] public float attackRange=1.65f;
            [Min(.2f)] public float attackCooldown=1.2f;
            public Transform[] spawnPoints;
            [Header("Hoạt ảnh")]
            public Avatar avatar;
            public RuntimeAnimatorController animatorOverride;
            public AnimationClip idle,patrol,chase,attack,watched;
            [Range(.15f,3)] public float animationSpeed=1;
            [Header("Màu và vật liệu")]
            public Material materialOverride;
            public bool tintPrefab;
            public Color color=new Color(.26f,.12f,.16f);
            [NonSerialized] public float modelBrightness = 1f;
        }

        [Tooltip("Dùng danh sách của scene. Danh sách rỗng sẽ không tạo quái.")]
        public bool useSceneRoster=true;
        public Species[] species=Array.Empty<Species>();
        public LayerMask sightBlockers=Physics.DefaultRaycastLayers;
        [Header("Map003 · Phân bố phòng tối")]
        [Range(0,9)] public int darkRoomsWithMonsters=7;
        [Range(1,8)] public int monstersPerRoom=2;
        [Header("Xem và thử trong Unity")]
        public bool showScenePreview=true;
        public bool testAiWithoutLobby=true;
        public Transform testPlayer;
        public int previewSeed=3003;

        public const int MaxMonsters=24;
        internal readonly struct Slot
        {
            public readonly Species type;
            public readonly int typeIndex;
            public readonly Vector3 position;
            public readonly global::Map003.DarkRoom darkRoom;

            public Slot(Species type,int typeIndex,Vector3 position,global::Map003.DarkRoom room=null)
            {this.type=type;this.typeIndex=typeIndex;this.position=position;darkRoom=room;}
        }

        public static Species DefaultFor(string map)
        {
            if(map=="Map002") return new Species{label="Quái săn bằng mắt",detection=Detection.Sight,
                count=5,sightRange=72,fieldOfView=108,hearingRange=0,patrolSpeed=2.8f,chaseSpeed=5.8f};
            if(map=="Map003") return new Species{label="Quái Tượng",detection=Detection.Watched,
                count=14,sightRange=27,patrolSpeed=1.5f,chaseSpeed=2.35f,hearingRange=0};
            return new Species{label="Quái săn tiếng động"};
        }

        public static Species FromLegacy(RoundContent.Creature spec,string map,float watchDistance)
        {
            var result=DefaultFor(map);
            if(spec==null) return result;
            if(!string.IsNullOrWhiteSpace(spec.label)) result.label=spec.label;
            result.prefab=spec.prefab;
            result.count=spec.count;
            result.scale=spec.size;
            result.patrolSpeed=spec.pace;
            result.chaseSpeed=spec.pursuit;
            result.sightRange=spec.sight;
            result.hearingRange=spec.hearing;
            result.fieldOfView=spec.fieldOfView;
            result.watchedRange=watchDistance;
            result.materialOverride=spec.materialOverride;
            result.color=spec.color;
            result.tintPrefab=spec.tintPrefab;
            if(map!="Map002")
            {
                if(spec.huntRule==HuntRule.Sound) result.detection=Detection.Sound;
                else if(spec.huntRule==HuntRule.SightAndSound) result.detection=Detection.SightAndSound;
                else result.detection=Detection.Watched;
            }
            return result;
        }

        internal static Species[] Types(MapMonsterRoster roster,Species[] fallback)=>
            roster!=null&&roster.useSceneRoster?(roster.species??Array.Empty<Species>()):fallback;

        internal static List<Slot> Layout(Species[] types,int seed,IReadOnlyList<Vector3> points,
            global::Map003 map3,MapMonsterRoster roster,Transform[] legacyPoints=null,IReadOnlyList<Vector3> preferred=null)
        {
            if (map3 != null) return LayoutMap003(types, map3, roster, seed, legacyPoints);

            var random = new System.Random(seed ^ 731);
            var result = new List<Slot>();
            var choices = (preferred != null && preferred.Count > 0 ? preferred : points)
                .Distinct().OrderBy(_ => random.Next()).ToArray();
            int nextPoint = 0;
            for (int type = 0; type < types.Length; type++)
            {
                var species = types[type];
                if (species == null) continue;
                for (int index = 0; index < species.count && result.Count < MaxMonsters; index++)
                {
                    var manual = At(species.spawnPoints, index) ?? At(legacyPoints, result.Count);
                    if (manual == null && choices.Length == 0) continue;
                    Vector3 position = manual != null ? manual.position : choices[nextPoint++ % choices.Length];
                    result.Add(new Slot(species, type, position));
                }
            }
            return result;
        }

        private static List<Slot> LayoutMap003(Species[] types, global::Map003 map, MapMonsterRoster roster,
            int seed, Transform[] legacyPoints)
        {
            var slots = new List<Slot>();
            var available = types.Select((species, index) => (species, index))
                .Where(type => type.species != null && type.species.count > 0).ToArray();
            if (available.Length == 0)
            {
                var fallback = Types(roster, new[] { DefaultFor("Map003") });
                available = new[] { (species: fallback.FirstOrDefault(type => type != null) ?? DefaultFor("Map003"), index: 0) };
            }
            var appearance = available.SelectMany(type => Enumerable.Repeat(type, Mathf.Min(type.species.count, MaxMonsters))).ToArray();
            if (appearance.Length == 0) appearance = available;

            foreach (var room in map.PickMonsterRooms(seed))
                for (int index = 0; index < global::Map003Monster.MonstersInOccupiedRoom; index++)
                {
                    var type = appearance[slots.Count % appearance.Length];
                    var markers = (type.species.spawnPoints ?? Array.Empty<Transform>())
                        .Concat(legacyPoints ?? Array.Empty<Transform>());
                    var manual = markers.FirstOrDefault(marker => marker != null && room.Contains(marker.position) &&
                        slots.All(slot => (slot.position - marker.position).sqrMagnitude > .01f));
                    Vector3 position = manual != null ? manual.position : DarkSpawn(room, index);
                    slots.Add(new Slot(type.species, type.index, position, room));
                }
            return slots;
        }

        private static Transform At(Transform[] points,int index)=>points!=null&&index<points.Length?points[index]:null;

        private static Vector3 DarkSpawn(global::Map003.DarkRoom room,int index)
        {
            if (room.rearSpawns != null && index < room.rearSpawns.Length && room.rearSpawns[index] != null)
                return room.rearSpawns[index].position;
            Transform marker=index%2==0?room.monsterA:room.monsterB;
            if(marker!=null&&index<2) return marker.position;
            var box=room.bounds;
            float angle=index*2.4f;
            float x=Mathf.Cos(angle)*box.size.x*.24f;
            float z=Mathf.Sin(angle)*box.size.z*.24f;
            Vector3 p=box.transform.TransformPoint(box.center+new Vector3(x,0,z));
            if(marker!=null) p.y=marker.position.y;
            return p;
        }

        internal static IReadOnlyList<Vector3> MapPoints(global::Map002 map2,global::Map003 map3)
        {
            var points=new List<Vector3>();
            if(map2?.PatrolRoutes!=null)
            {
                foreach(var route in map2.PatrolRoutes)
                    if(route!=null) foreach(var marker in route)
                        if(marker!=null) points.Add(marker.position);
#if UNITY_EDITOR
                if(points.Count==0&&!Application.isPlaying)
                    foreach(var marker in map2.GetComponentsInChildren<Transform>(true))
                        if(marker.parent!=null&&marker.parent.name.StartsWith("Patrol ",StringComparison.Ordinal)
                            &&marker.name.StartsWith("Point ",StringComparison.Ordinal))
                            points.Add(marker.position);
#endif
                if(points.Count==0&&map2.SpawnPoints!=null)
                    foreach(var marker in map2.SpawnPoints) if(marker!=null) points.Add(marker.position);
            }
            if(map3?.MonsterSpawns!=null)
                foreach(var marker in map3.MonsterSpawns) if(marker.point!=null) points.Add(marker.point.position);
            return points;
        }

        private RoundContent temporaryContent;
        private RoundHunts localAi;
        private RoomState localState;
        private global::Map003 map003Runtime;
        private Vector3 previousPosition;
        private bool trackedPlayer;
        private IEnumerator Start()
        {
            if(RoomFlow.IsPlaying||GetComponent<Map001Stage>()!=null) yield break;
            yield return null;
            if(RoomFlow.IsPlaying) yield break;
            var map2=GetComponent<global::Map002>();
            var map3=GetComponent<global::Map003>();
            if(map2==null&&map3==null || map3!=null && !map3.Ready) yield break;
            if (!(map3?.MonsterSettings?.testWithoutLobby ?? testAiWithoutLobby)) yield break;
            if(testPlayer==null)
            {
                foreach(var root in gameObject.scene.GetRootGameObjects())
                {
                    Component player=map2!=null?(Component)root.GetComponentInChildren<global::Map002TestPlayer>():
                        root.GetComponentInChildren<global::Map003TestPlayer>();
                    if(player!=null) { testPlayer=player.transform; break; }
                }
            }
            if (testPlayer == null && map3 != null)
                testPlayer = map3.Players.FirstOrDefault(player => player != null);
            var content=Resources.Load<RoundContent>("RoundContent");
            if(content==null)
            {
                temporaryContent=ScriptableObject.CreateInstance<RoundContent>();
                content=temporaryContent;
            }
            map003Runtime=map3;
            localAi=new RoundHunts(content,GetComponent<RoundMapAnchors>(),map2,map3);
            localState=new RoomState{map=map2!=null?"Map002":"Map003",seed=map3!=null&&map3.Ready?map3.RoundSeed:previewSeed,
                players=new[]{new RoomMember{id="local-test"}}};
        }

        private void Update()
        {
            if(localAi==null||RoomFlow.IsPlaying) return;
            var player=localState.players[0];
            if(testPlayer!=null)
            {
                var condition = testPlayer.GetComponent<global::Map003PlayerCondition>();
                player.dead = condition?.IsDead == true;
                player.wounded = condition?.IsInjured == true;
                var items = map003Runtime?.ItemSettings;
                player.held = items?.SoloHeldKind(testPlayer);
                player.heldActive = items?.SoloUses(testPlayer, "flashlight") == true;
                Vector3 position=testPlayer.position;
                var eyes=map003Runtime?.MapView ?? testPlayer.GetComponentInChildren<Camera>();
                player.p=RoomFlow.Vec(position);
                player.camera=RoomFlow.Vec(eyes!=null?eyes.transform.position:position+Vector3.up*1.6f);
                player.facing=RoomFlow.Vec(eyes!=null?eyes.transform.forward:testPlayer.forward);
                player.verticalFov=eyes!=null?eyes.fieldOfView:65;
                player.aspect=eyes!=null?eyes.aspect:1.77f;
                player.noise=localState.map!="Map003"&&trackedPlayer?Mathf.Clamp01(Vector3.Distance(position,previousPosition)/Mathf.Max(.01f,Time.deltaTime)/5):0;
                previousPosition=position; trackedPlayer=true;
            }
            localAi.Tick(localState,order=>
            {
                if(localState.map=="Map003"&&order.op=="hit"&&testPlayer!=null)
                {
                    map003Runtime?.ApplySoloMonsterHit(testPlayer);
                    player.dead = testPlayer.GetComponent<global::Map003PlayerCondition>()?.IsDead == true;
                    localAi.CompleteMap003Hit(order, localState);
                }
            });
        }

        private void OnDestroy()
        {
            if(temporaryContent!=null) Destroy(temporaryContent);
        }

#if UNITY_EDITOR
        public void RebuildPreview()
        {
            ClearPreview();
            if(!showScenePreview||!useSceneRoster) return;
            var map1=GetComponent<Map001Stage>();
            var map2=GetComponent<global::Map002>();
            var map3=GetComponent<global::Map003>();
            if(map1==null&&map2==null&&map3==null) return;
            var points=map1!=null?map1.PatrolCells().Select(map1.Point).ToArray():MapPoints(map2,map3);
            string id=map1!=null?"Map001":map2!=null?"Map002":"Map003";
            var plan=Layout(map3?.MonsterSettings?.Types() ?? Types(this,new[]{DefaultFor(id)}),previewSeed,points,map3,this);
            var root=new GameObject("Xem trước quái vật");
            root.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
            root.transform.SetParent(transform,false);
            foreach(var slot in plan)
            {
                MonsterActor.Build(slot.type,root.transform,slot.position,true);
            }
        }

        public void ClearPreview()
        {
            var preview=transform.Find("Xem trước quái vật");
            if(preview!=null&&(preview.gameObject.hideFlags&HideFlags.DontSaveInEditor)!=0)
                DestroyImmediate(preview.gameObject);
        }
#endif
    }
}
