using System;
using System.Linq;
using UnityEngine;
using PressurePump.Player;
using static PressurePump.MapOne.Map001Stage;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001Objectives : MonoBehaviour
    {
        [Header("Cổng và máy khóa")]
        public Vector3 gateSize=new Vector3(7,6,.65f), machineSize=new Vector3(1.2f,1.65f,.95f);
        public Color gateColor=new Color(.23f,.34f,.36f), machineColor=new Color(.22f,.46f,.42f);
        public GameObject gatePrefab,machinePrefab;
        public Transform[] machineMarkers=new Transform[3];
        public Transform exitMarker;
        [Min(4)] public float minimumGateWidth=12;
        [Min(4)] public float minimumGateHeight=8;
        [Min(4)] public float dryAreaDepth=9;
        [Min(.2f)] public float gateOpenSeconds=2;
        [Header("Đèn báo trạm")]
        public Color stationLocked=new Color(1,.53f,.26f);
        public Color stationUnlocked=new Color(.36f,1,.62f);
        [Min(0)] public float stationLightIntensity=3;
        [Min(.1f)] public float stationLightRange=4;
        private Transform gate;
        private ExitGateFrame exitFrame;
        internal ExitGateSafety Safety { get; private set; }
        private int lastMask=-1;
        private float gateLift, openingHeight;
        public bool GatePassable=>gate!=null&&gateLift>=2.25f;
        internal float Width=>Mathf.Max(gateSize.x,minimumGateWidth);
        internal float Height(Map001Stage stage)=>Mathf.Min(Mathf.Max(gateSize.y,minimumGateHeight),stage.wallHeight-.45f);

        internal int WallIndex(Map001Stage stage)
        {
            if(exitMarker==null) return 0;
            Vector3 p=stage.transform.InverseTransformPoint(exitMarker.position);
            if(Mathf.Abs(p.x)>Mathf.Abs(p.z)) return p.x>=0?1:3;
            return p.z>=0?0:2;
        }
        internal float GateOffset(Map001Stage stage)
        {
            if(exitMarker==null) return stage.worldSize*.08f;
            Vector3 p=Quaternion.Euler(0,-90*WallIndex(stage),0)*
                stage.transform.InverseTransformPoint(exitMarker.position);
            float limit=Mathf.Max(0,stage.worldSize*.5f-Width*.5f-2);
            return Mathf.Clamp(p.x,-limit,limit);
        }
        internal Rect DryArea(Map001Stage stage)
        {
            float x=GateOffset(stage), half=stage.worldSize*.5f, w=Width*.5f+1.25f;
            Quaternion turn=Quaternion.Euler(0,90*WallIndex(stage),0);
            Vector3 a=turn*new Vector3(x-w,0,half-dryAreaDepth);
            Vector3 b=turn*new Vector3(x+w,0,half+stage.wallThickness+3.2f);
            return Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.z,b.z),Mathf.Max(a.x,b.x),Mathf.Max(a.z,b.z));
        }
        private readonly TextMesh[] machineStatus=new TextMesh[3];
        private readonly Light[] signals=new Light[3];

        private readonly Vector2[] defaultStations={new Vector2(-.29f,.15f),new Vector2(.29f,.15f),new Vector2(.10f,-.31f)};
        internal Vector3 Station(Map001Stage stage,int index)=>stage.Marker(machineMarkers,index,defaultStations[index]);
        internal Vector3 Exit(Map001Stage stage)=>stage.transform.TransformPoint(
            Quaternion.Euler(0,90*WallIndex(stage),0)*
            new Vector3(GateOffset(stage),0,stage.worldSize*.5f+stage.wallThickness+1.35f));

        internal void Build(Map001Stage stage,Transform root)
        {
            var metal=stage.Surface(stage.Pillars.plateColor,new Color(.35f,.51f,.50f));
            var operations=Group(root,"Ba máy khóa · cổng thoát");
            var machine=stage.Surface(machineColor,Color.Lerp(machineColor,Color.white,.35f));
            var gateMaterial=stage.Surface(gateColor,Color.Lerp(gateColor,Color.white,.25f));
            for(int i=0;i<3;i++)
            {
                var group=Group(operations,$"Máy khóa {i+1:00}");
                group.position=Station(stage,i);
                group.rotation=machineMarkers!=null&&i<machineMarkers.Length&&machineMarkers[i]!=null?
                    machineMarkers[i].rotation:transform.rotation;
                if(machinePrefab!=null) stage.RegisterSolidPrefab(Instantiate(machinePrefab,group,false));
                else
                {
                    Box("Tủ máy",group,Vector3.up*(machineSize.y*.5f),machineSize,machine);
                    Box("Bảng điều khiển",group,new Vector3(0,machineSize.y*.75f,-machineSize.z*.525f),
                        new Vector3(machineSize.x*.74f,.26f,.08f),metal,false);
                }
                var labelAt=new Vector3(0,machineSize.y+.55f,-machineSize.z*.55f);
                machineStatus[i]=Text(group,labelAt,$"MÁY {i+1:00}",stage.Pillars.signColor,.095f);
                signals[i]=Group(group,"Đèn báo").gameObject.AddComponent<Light>();
                signals[i].transform.localPosition=labelAt+Vector3.down*.2f;
                signals[i].type=LightType.Point;
                signals[i].range=Mathf.Max(.1f,stationLightRange);
                signals[i].intensity=Mathf.Max(0,stationLightIntensity);
                signals[i].shadows=LightShadows.None;
                signals[i].enabled=false;
            }
            var frame=Group(operations,"Lối thoát");
            float width=Width;
            openingHeight=Height(stage);
            gateLift=0;
            var turn=Quaternion.Euler(0,90*WallIndex(stage),0);
            frame.localRotation=turn;
            frame.localPosition=turn*new Vector3(GateOffset(stage),0,stage.worldSize*.5f-.06f);
            var approach=Box("Sàn khô dưới cổng",frame,new Vector3(0,-.13f,(stage.wallThickness+3)/2),
                new Vector3(width,.26f,stage.wallThickness+3.1f),metal);
            stage.RegisterPlayerSolid(approach.GetComponent<Collider>());
            exitFrame = ExitGateFrame.Build(frame, frame.position, frame.forward, frame.up, width, openingHeight);
            Safety = new ExitGateSafety(frame.position, frame.forward, frame.up, width,
                stage.wallThickness + 3.2f, stage.wallHeight);
            gate=Group(frame,"Cánh cổng");
            if(gatePrefab!=null)
            {
                var model=Instantiate(gatePrefab,gate,false);
                stage.RegisterSolidPrefab(model);
            }
            else
            {
                Box("Khung dưới",gate,Vector3.up*.28f,new Vector3(width,.38f,gateSize.z),gateMaterial);
                Box("Khung trên",gate,Vector3.up*(openingHeight-.25f),new Vector3(width,.38f,gateSize.z),gateMaterial);
                for(int bar=0;bar<11;bar++)
                    Box("Song sắt",gate,new Vector3(Mathf.Lerp(-width*.48f,width*.48f,bar/10f),openingHeight*.5f,0),
                        new Vector3(.24f,openingHeight,gateSize.z),gateMaterial);
            }
            var blocker=gate.gameObject.AddComponent<BoxCollider>();
            blocker.center=Vector3.up*(openingHeight*.5f);
            blocker.size=new Vector3(width,openingHeight,Mathf.Max(.3f,gateSize.z));
            stage.RegisterPlayerSolid(blocker);
            lastMask=-1;
            ShowProgress(0,false);
        }
        public void ShowProgress(int mask,bool open)
        {
            if(gate!=null)
            {
                float target=open?openingHeight+.35f:0;
                gateLift=Mathf.MoveTowards(gateLift,target,(openingHeight+.35f)*Time.deltaTime/Mathf.Max(.2f,gateOpenSeconds));
                gate.localPosition=Vector3.up*gateLift;
            }
            if (exitFrame != null) exitFrame.SetOpen(open && GatePassable);
            if(mask==lastMask) return;
            lastMask=mask;
            for(int i=0;i<3;i++)
            {
                if(machineStatus[i]==null||signals[i]==null) continue;
                bool unlocked=(mask&(1<<i))!=0;
                machineStatus[i].text=unlocked?$"TRẠM {i+1:00} · ĐÃ MỞ":$"TRẠM {i+1:00} · CHÌA {i+1:00}";
                machineStatus[i].color=unlocked?stationUnlocked:stationLocked;
                signals[i].color=stationUnlocked;
                signals[i].enabled=unlocked;
            }
        }
    }
}
