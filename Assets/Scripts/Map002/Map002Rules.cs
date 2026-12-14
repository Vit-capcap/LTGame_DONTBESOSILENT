using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Hub;
using PressurePump.Rooms;
using UnityEngine;

namespace PressurePump.MapTwo
{
    [DisallowMultipleComponent]
    public sealed class Map002Rules : MonoBehaviour
    {
        [Header("Nhân vật dự phòng")]
        [Tooltip("Có thể để trống để dùng danh mục nhân vật chung trong Characters.")]
        public MainHubCharacterCatalog characterCatalog;
        public GameObject fallbackPlayerPrefab;
        public Map002Avatar.MotionClip[] defaultClips;
        public Map002Avatar.OutfitClips[] outfitClips;
        [Header("Điều khiển riêng Map002")]
        [HideInInspector] public float walkSpeed=3.4f;
        [HideInInspector] public float backwardSpeed;
        [HideInInspector] public float runSpeed=6.1f;
        [HideInInspector] public float crawlSpeed=1.05f;
        [Min(.01f)] public float mouseSensitivity=.14f;
        [SerializeField, HideInInspector] private float reverseMultiplier=.55f;
        [HideInInspector] public float waterSpeedMultiplier=.82f;
        internal float BackwardSpeed => backwardSpeed>0?backwardSpeed:walkSpeed*reverseMultiplier;
        [HideInInspector] public float jumpHeight=1.15f;
        [HideInInspector] public float gravity=22;
        [HideInInspector] public float slippersMultiplier=1.32f;
        [HideInInspector] public float flashlightRange=21;
        [HideInInspector] public float flashlightPower=7;
        [HideInInspector] public Color flashlightColor=new Color(.76f,.9f,1);
        [Header("Chơi trực tiếp trong Unity")]
        public bool quickSoloInEditor = true;
        [Min(60)] public int soloSeconds=1200;
        [Tooltip("Khi vào một mình trong Editor, kho và tiền dùng dữ liệu của lần chơi thử.")]
        public int soloSeed=3612;
        [Tooltip("Chọn bốn điểm sinh từ các ô trống, ưu tiên bốn khu khác nhau. Tắt để dùng các mốc trong Map002Stage.")]
        public bool randomizePlayerSpawns=true;
        internal static readonly string[] MissionKinds={"mission1","mission2","mission3","mission4","mission5","mission6"};
        internal static readonly string[] EquipKinds={"flashlight","phone","stick","slippers","map"};

        internal RoomOrder Plan(Map002Stage stage,int seed)
        {
            var rng=new System.Random(seed);
            var stations=stage.Stations.Select(Vec).ToArray();
            var cells=stage.PatrolCells().Where(stage.Open).OrderBy(_=>rng.Next()).ToArray();
            var spawns=ChooseSpawns(stage,cells);
            var reserved=new HashSet<Vector2Int>(spawns.Select(p=>stage.Cell(Vec(p))));
            foreach(var station in stations) reserved.Add(stage.Cell(Vec(station)));
            reserved.Add(stage.Cell(stage.Exit));
            int nextCell=0;
            var items=new List<RoomItem>();
            for(int i=1;i<=3;i++) Add("key",1,i);
            if(stage.SpawnMissionItems)
                foreach(var id in MissionKinds) Add(id,Mathf.Clamp(stage.Get(id)?.count??1,0,6));
            foreach(var id in EquipKinds)
                Add(id,Mathf.Clamp(stage.Get(id)?.count??(id=="flashlight"?2:0),0,12));
            Add("coin",Mathf.Clamp(stage.Items.coinCount,0,20));
            Add("stone",Mathf.Clamp(stage.Get("stone")?.count??0,0,12));
            return new RoomOrder
            {
                op="plan", spawns=spawns, items=items.ToArray(), machines=stations,
                switchPoint=Vec(stage.Gate),exit=Vec(stage.Exit)
            };

            bool TrySupplyNearSpawn(int occurrence,out Vector3 at)
            {
                at=default;
                if(occurrence>=spawns.Length) return false;
                Vector3 spawn=Vec(spawns[occurrence]);
                var candidates=cells.Where(cell=>!reserved.Contains(cell))
                    .Select(cell=>(cell,point:stage.Point(cell)))
                    .Where(candidate=>(candidate.point-spawn).sqrMagnitude<=256&&
                        (candidate.point-spawn).sqrMagnitude>=6.25f)
                    .OrderBy(candidate=>(candidate.point-spawn).sqrMagnitude);
                foreach(var candidate in candidates)
                {
                    if(stage.ExitProtected(candidate.point)||!stage.Traverse(spawn,candidate.point,.3f)) continue;
                    reserved.Add(candidate.cell);
                    at=candidate.point;
                    return true;
                }
                return false;
            }

            bool TryGoldNearSpawn(int occurrence,out Vector3 at)
            {
                at=default;
                if(occurrence>=spawns.Length) return false;
                Vector3 start=Vec(spawns[occurrence]);
                int turn=rng.Next(12);
                for(int ring=0;ring<3;ring++)
                for(int i=0;i<12;i++)
                {
                    Vector3 direction=Quaternion.AngleAxis(30*(i+turn),stage.transform.up)*stage.transform.forward;
                    Vector3 point=stage.OnFloor(start+direction*(3.7f+ring*2));
                    if(stage.ExitProtected(point)||!stage.Traverse(start,point,.35f)||
                        !stage.Objectives.ClearOfStations(stage,point)||
                        spawns.Any(spawn=>(Vec(spawn)-point).sqrMagnitude<6.25f)||
                        items.Any(item=>(Vec(item.p)-point).sqrMagnitude<2.25f)) continue;
                    reserved.Add(stage.Cell(point));
                    at=point;
                    return true;
                }
                return false;
            }

            bool TryPreferredItem(string kind,int occurrence,out Vector3 at)
            {
                at=default;
                if(kind=="coin"&&TryGoldNearSpawn(occurrence,out at)) return true;
                return (kind=="coin"||kind=="flashlight"||kind=="stone")&&TrySupplyNearSpawn(occurrence,out at);
            }

            bool TryNativeMarker(string kind,int key,int index,out Vector3 at)
            {
                at=default;
                return stage.Layout.TryMapMarker(kind,key,index,out at)&&
                    stage.Objectives.ClearOfStations(stage,at)&&reserved.Add(stage.Cell(at));
            }

            void Add(string kind,int count,int key=0,bool chest=false)
            {
                for(int i=0;i<count;i++)
                {
                    Vector3 at;
                    if(stage.TryManualItem(kind,key,i,out at)&&stage.Objectives.ClearOfStations(stage,at))
                        reserved.Add(stage.Cell(at));
                    else if(!TryNativeMarker(kind,key,i,out at)&&!TryPreferredItem(kind,i,out at))
                    {
                        while(nextCell<cells.Length&&!reserved.Add(cells[nextCell])) nextCell++;
                        if(nextCell>=cells.Length) throw new InvalidOperationException("Không đủ ô trống để đặt vật phẩm Map002.");
                        at=stage.Point(cells[nextCell++]);
                    }
                    items.Add(new RoomItem
                    {
                        kind=kind,keyIndex=key,chest=chest,
                        amount=kind=="coin"?Mathf.Clamp(stage.Items.coinValue,1,20):1,p=Vec(at)
                    });
                }
            }
        }

        private RoomVector[] ChooseSpawns(Map002Stage stage,Vector2Int[] shuffledCells)
        {
            Vector3 lift=stage.transform.up*.02f;
            var candidates=shuffledCells.Select(stage.Point).Where(point=>!stage.ExitProtected(point)).ToArray();
            if(!randomizePlayerSpawns)
            {
                var fixedSpawns=new List<Vector3>(4);
                for(int i=0;i<4;i++)
                {
                    Vector3 marker=stage.Spawn(i);
                    bool Fits(Vector3 point)=>stage.Objectives.ClearOfStations(stage,point)&&
                        fixedSpawns.All(p=>(p-point).sqrMagnitude>4);
                    fixedSpawns.Add(Fits(marker)?marker:candidates.OrderBy(p=>(p-marker).sqrMagnitude).First(Fits));
                }
                return fixedSpawns.Select(p=>Vec(p+lift)).ToArray();
            }

            var selected=new List<Vector3>(4);
            for(int quadrant=0;quadrant<4;quadrant++)
            {
                bool found=false;
                foreach(Vector3 point in candidates)
                {
                    Vector3 local=stage.transform.InverseTransformPoint(point);
                    int area=(local.x>=0?1:0)+(local.z>=0?2:0);
                    if(area!=quadrant||Mathf.Abs(local.x)<5||Mathf.Abs(local.z)<5) continue;
                    if(selected.Any(other=>(other-point).sqrMagnitude<100)) continue;
                    selected.Add(point);
                    found=true;
                    break;
                }
                if(found) continue;
                foreach(Vector3 point in candidates)
                {
                    if(selected.Any(other=>(other-point).sqrMagnitude<4)) continue;
                    selected.Add(point);
                    found=true;
                    break;
                }
                if(!found)
                    throw new InvalidOperationException("Map002 không có đủ bốn điểm sinh trống và tách biệt.");
            }
            return selected.Select(point=>Vec(point+lift)).ToArray();
        }

        internal static RoomVector Vec(Vector3 p)=>new RoomVector(p.x,p.y,p.z);
        internal static Vector3 Vec(RoomVector p)=>p==null?Vector3.zero:new Vector3(p.x,p.y,p.z);
        internal static bool Same(string a,string b)=>!string.IsNullOrEmpty(a)&&string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        internal static bool Near(RoomVector a,RoomVector b,float distance)=>a!=null&&b!=null&&(Vec(a)-Vec(b)).sqrMagnitude<=distance*distance;
        internal static bool PickupNear(RoomVector a,RoomVector b)
        {
            if(a==null||b==null||Mathf.Abs(a.y-b.y)>2.5f) return false;
            float x=a.x-b.x,z=a.z-b.z;
            return x*x+z*z<=3.2f*3.2f;
        }
        internal static bool Active(RoomMember member)=>member!=null&&!member.dead&&!member.exited;
        internal static int CountMachines(int mask)=>(mask&1)+((mask>>1)&1)+((mask>>2)&1);
    }

    internal sealed class Map002Solo
    {
        internal readonly RoomState State;
        internal RoomMember Player => State.players[0];
        private readonly float started;
        internal float ElapsedSeconds=>Mathf.Max(0,Time.time-started);
        internal int Coins { get; private set; }

        internal Map002Solo(Map002Rules rules,Map002Stage stage)
        {
            int seed=rules.randomizePlayerSpawns?UnityEngine.Random.Range(1,int.MaxValue):rules.soloSeed;
            var plan=rules.Plan(stage,seed);
            var items=plan.items.ToList();
            var availableMissions=Map002Rules.MissionKinds.Where(id=>items.Any(item=>item.kind==id)).ToArray();
            var mission=availableMissions.Length==0?Array.Empty<string>():
                new[]{availableMissions[new System.Random(seed).Next(availableMissions.Length)]};
            for(int i=0;i<items.Count;i++) items[i].id=i.ToString();
            State=new RoomState
            {
                code="SOLO",host="solo",map=stage.MapId,mapTitle=stage.DisplayTitle,phase="playing",
                seed=seed,planReady=true,seconds=0,
                machines=plan.machines,exit=plan.exit,switchPoint=plan.switchPoint,items=items.ToArray(),
                players=new[]{new RoomMember
                {
                    id="solo",name="Người chơi",outfit=MainHubCharacterCatalog.DefaultId,p=plan.spawns[0],
                    mission=mission
                }}
            };
            started=Time.time;
        }

        internal void Update(RoomOrder sync)
        {
            if(State.phase!="playing") return;
            if(sync.p!=null)
            {
                Player.p=sync.p; Player.yaw=sync.yaw; Player.facing=sync.facing;
                Player.camera=sync.camera; Player.motion=sync.motion; Player.noise=sync.noise; Player.noisePosition=sync.noisePosition;
            }
            State.monsters=sync.monsters??Array.Empty<RoomMonster>();
            State.seconds = Mathf.Clamp(Mathf.FloorToInt(ElapsedSeconds), 0, GameRoundClock.Duration);
            if (State.seconds >= GameRoundClock.Duration) Finish(false);
            AdvanceKeys();
        }

        private readonly System.Collections.Generic.Dictionary<string,float> landingAt=new System.Collections.Generic.Dictionary<string,float>();
        private float nextStrike;

        private void RecordImpact(string kind,RoomVector at,float noise,string item=null)
        {
            int sequence=State.impacts.Length==0?1:State.impacts[State.impacts.Length-1].sequence+1;
            State.impacts=State.impacts.Skip(Mathf.Max(0,State.impacts.Length-15)).Append(new RoomImpact
            {
                sequence=sequence,kind=kind,p=at,start=Player.p,item=item,player=Player.id,noise=Mathf.Clamp(noise,0,1.5f)
            }).ToArray();
        }

        internal string Act(RoomOrder order)
        {
            var player=Player;
            if(State.phase!="playing" || !Map002Rules.Active(player)) return null;
            var item=Array.Find(State.items,i=>!i.used&&i.id==order.item);
            switch(order.op)
            {
                case "pick":
                    if(item?.p==null || item.carrier!=null || !Map002Rules.PickupNear(player.p,item.p)) return "Vật phẩm ngoài tầm nhặt.";
                    if(item.chest && !Holds("stick")) return "Hãy cầm gậy để mở rương.";
                    if(landingAt.TryGetValue(item.id,out var readyAt)&&Time.time<readyAt) return "Vật phẩm chưa chạm đất.";
                    landingAt.Remove(item.id);
                    if(item.chest) RecordImpact("strike",item.p,order.noise);
                    RecordImpact("pick_up", item.p, 0f);
                    item.chest=false;
                    item.carrier=player.id;
                    break;
                case "drop":
                    if(item?.carrier!=player.id) return "Bạn chưa có món này.";
                    Release(item);
                    RecordImpact("drop",item.p,order.noise);
                    break;
                case "throw":
                    if(item?.carrier!=player.id||item.kind!="stone"||player.heldItem!=item.id) return "Hãy cầm đá để ném.";
                    const float throwLimit=16.5f;
                    if(order.p==null||!Map002Rules.Near(player.p,order.p,throwLimit)||Mathf.Abs(order.p.y-player.p.y)>1.6f)
                        return "Điểm ném ngoài tầm.";
                    Release(item);
                    item.p=order.p;
                    landingAt[item.id]=Time.time+Map002ActionAudio.FlightDuration;
                    RecordImpact("throw",item.p,order.noise,item.id);
                    break;
                case "strike":
                    if(!Holds("stick"))
                        return "Hãy cầm gậy để đập.";
                    if(!Map002Rules.Near(player.p,order.p,3.2f)) return "Điểm va chạm ngoài tầm.";
                    if(Time.time<nextStrike) return "Hãy chờ trước khi đập tiếp.";
                    nextStrike=Time.time+.23f;
                    RecordImpact("strike",order.p,order.noise);
                    break;
                case "hold":
                    if(order.item=="none") { ClearHand(); break; }
                    if(item==null||item.carrier!=player.id) return "Món này chưa có trong túi.";
                    if(player.heldItem==item.id) break;
                    player.heldItem=item.id;
                    player.held=item.kind;
                    player.heldActive=false;
                    break;
                case "activate":
                    if(item==null||item.carrier!=player.id||player.heldItem!=item.id||
                        item.kind is not ("flashlight" or "map" or "phone" or "slippers"))
                        return "Hãy cầm đúng món trước khi dùng.";
                    player.heldActive=order.itemActive;
                    break;
                case "install_key":
                    int index=order.machineIndex-1;
                    if(State.machines?.Length!=3||index<0||index>=3) return "Chưa chọn trạm.";
                    int flag=1<<index;
                    if((State.machineMask&flag)!=0) return "Trạm đã mở.";
                    if(!Map002Rules.Near(player.p,State.machines[index],3.5f)) return "Hãy đứng cạnh trạm.";
                    var key=Array.Find(State.items,i=>!i.used&&i.kind=="key"&&i.keyIndex==index+1&&i.carrier==player.id);
                    if(key==null) return $"Bạn cần chìa {index+1:00}.";
                    key.used=true;
                    key.carrier=null;
                    if(player.heldItem==key.id) ClearHand();
                    State.machineMask|=flag;
                    State.door=State.machineMask==7;
                    break;
                case "exit":
                    if(State.door && Map002Rules.Near(player.p,State.exit,1.2f)) Finish(true);
                    break;
                case "hit":
                    if(order.item!=player.id || !State.monsters.Any(m=>Map002Rules.Near(m.p,player.p,2.35f))) break;
                    foreach(var possession in State.items.Where(i=>!i.used&&i.carrier==player.id)) Release(possession);
                    player.dead=true; player.roundCoins=0; Finish(false);
                    break;
                case "phone_chat":
                    if(!player.heldActive||!Holds("phone") || string.IsNullOrWhiteSpace(order.text)) return "Cần đang cầm điện thoại.";
                    string text=order.text.Trim();
                    if(text.Length>160||text.Any(char.IsControl)) return "Tin nhắn phải từ 1 đến 160 ký tự.";
                    int sequence=State.chat.Length==0?1:State.chat[State.chat.Length-1].sequence+1;
                    State.chat=State.chat.Skip(Mathf.Max(0,State.chat.Length-19)).Append(new RoomMessage
                        {from=player.name,text=text,sequence=sequence}).ToArray();
                    break;
            }
            AdvanceKeys();
            player.roundCoins=CarriedCoins();
            return null;
        }
        private int CarriedCoins()=>State.items.Where(i=>!i.used&&i.kind=="coin"&&i.carrier==Player.id).Sum(i=>i.amount);

        private void AdvanceKeys()
        {
            State.keys=State.items.Count(i=>i.kind=="key"&&(i.used||i.carrier!=null));

        }

        private void Release(RoomItem item)
        {
            item.carrier=null; item.p=Player.p;
            if(item.id==Player.heldItem) ClearHand();
        }
        private bool Holds(string kind)=>State.items.Any(i=>!i.used&&i.id==Player.heldItem&&
            i.carrier==Player.id&&i.kind==kind);

        private void ClearHand()
        {
            Player.held=null;
            Player.heldItem=null;
            Player.heldActive=false;
        }

        private void Finish(bool win)
        {
            State.phase="result"; State.won=win; Player.exited=win;
            ClearHand();
            Coins=Player.dead?0:CarriedCoins();
            Player.missionPassed=win&&Player.mission.Length>0&&Player.mission.All(id=>State.items.Any(i=>!i.used&&i.kind==id&&i.carrier==Player.id));
        }
    }
}
