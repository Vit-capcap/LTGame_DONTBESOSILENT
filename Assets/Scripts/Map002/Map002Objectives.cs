using System;
using System.Linq;
using UnityEngine;

namespace PressurePump.MapTwo
{
    [DisallowMultipleComponent]
    public sealed class Map002Objectives : MonoBehaviour
    {
        [Header("Trạm nhận chìa 01–03")]
        [Tooltip("Trạm 01 và 02 cần mốc trong vùng ngập, trạm 03 cần mốc trên cạn. Ô trống dùng vị trí mặc định.")]
        public Transform[] stationMarkers = new Transform[3];
        public Vector3 stationSize = new Vector3(1.48f,1.72f,1.26f);
        public Color stationLocked = new Color(.79f,.29f,.12f);
        public Color stationUnlocked = new Color(.16f,.85f,.58f);
        [Tooltip("Cường độ đèn tại trạm đã nhận đúng chìa.")]
        [Min(0)] public float stationLightIntensity = 2.4f;
        [Tooltip("Tầm chiếu của đèn trạm đã mở.")]
        [Min(.1f)] public float stationLightRange = 5f;

        [Header("Biển chỉ khu")]
        public bool showSectorSigns = true;
        [Range(2,7)] public int sectorColumns = 5;
        [Range(2,7)] public int sectorRows = 5;
        [Tooltip("Độ cao tâm biển tính từ sàn lối đi cạnh tường.")]
        [Min(.5f)] public float signHeight = 3.35f;
        public Vector2 signSize = new Vector2(2.1f,.77f);
        public Color signColor = new Color(.62f,.89f,.98f);

        private readonly Material[] indicatorMaterials = new Material[3];
        private readonly Light[] stationLights = new Light[3];
        private readonly TextMesh[] stationLabels = new TextMesh[3];
        private Vector3[] stations;
        private int lastMask = -1;

        internal Vector3[] Positions(Map002Stage stage)
        {
            if(stations!=null) return stations;
            var cells=stage.PatrolCells();
            var chosen=new Vector3[3];
            for(int i=0;i<chosen.Length;i++)
            {
                var marker=stationMarkers!=null&&i<stationMarkers.Length?stationMarkers[i]:null;
                Vector3 wanted=stage.OnFloor(marker!=null?marker.position:stage.Layout.DefaultStation(i));
                bool needsWater=i<2;

                bool Fits(Vector3 floor)=>stage.Open(stage.Cell(floor))&&
                    stage.Wet(floor)==needsWater&&!stage.ExitProtected(floor)&&
                    CabinetFits(stage,floor,needsWater)&&
                    chosen.Take(i).All(other=>(other-floor).sqrMagnitude>64);

                if(Fits(wanted))
                {
                    chosen[i]=wanted;
                    continue;
                }
                var fallback=cells.Select(stage.Point).OrderBy(p=>(p-wanted).sqrMagnitude)
                    .Where(Fits).Select(p=>(Vector3?)p).FirstOrDefault();
                if(!fallback.HasValue)
                    throw new InvalidOperationException($"Map002 thiếu chỗ trống {(needsWater?"dưới nước":"trên cạn")} cho trạm {i+1:00}.");
                if(marker!=null)
                    Debug.LogWarning($"Map002: mốc trạm {i+1:00} bị vướng hoặc sai loại nền. Dùng điểm trống gần nhất đúng loại nền.",this);
                chosen[i]=fallback.Value;
            }
            return stations=chosen;
        }

        internal const string GroupName = "Trạm khóa và biển hiệu sáng";

        internal void Build(Map002Stage stage,Transform parent,bool preview)
        {
            var root=Map002Stage.Group(preview?parent:stage.Layout.Root,GroupName);
            if(preview) root.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            var dark=stage.MaterialFor(new Color(.055f,.10f,.12f));
            var shell=stage.MaterialFor(new Color(.18f,.23f,.24f));
            var points=Positions(stage);
            Vector3 size=CabinetSize;
            for(int i=0;i<points.Length;i++)
            {
                var panel=Map002Stage.Group(root,$"Trạm {i+1:00}");
                panel.position=points[i];
                panel.rotation=stage.Layout.Root.rotation;
                var body=Map002Stage.Box("Thân trạm",panel,Vector3.up*(size.y*.5f),size,shell,!preview);
                if(!preview) stage.RegisterPlayerSolid(body.GetComponent<Collider>());

                float face=-size.z*.5f;
                Map002Stage.Box("Mặt điều khiển",panel,new Vector3(0,size.y*.68f,face),new Vector3(size.x*.86f,size.y*.55f,.07f),dark,false);
                var lamp=stage.MaterialFor(stationLocked);
                Map002Stage.Box("Đèn chỉ thị",panel,new Vector3(0,size.y*.57f,face-.047f),new Vector3(size.x*.48f,size.y*.075f,.08f),lamp,false);
                Map002Stage.Text(panel,new Vector3(0,size.y*.82f,face-.045f),$"TRẠM {i+1:00}",Color.white,size.x*.044f);
                var label=Map002Stage.Text(panel,new Vector3(0,size.y*.70f,face-.045f),$"CHÌA {i+1:00}",signColor,size.x*.037f);
                if(!preview)
                {
                    indicatorMaterials[i]=lamp;
                    stationLabels[i]=label;
                    var beacon=Map002Stage.Group(panel,"Ánh sáng khi mở trạm");
                    beacon.localPosition=new Vector3(0,size.y+.16f,face-.17f);
                    var light=beacon.gameObject.AddComponent<Light>();
                    light.type=LightType.Point;
                    light.color=stationUnlocked;
                    light.range=Mathf.Max(.1f,stationLightRange);
                    light.intensity=Mathf.Max(0,stationLightIntensity);
                    light.shadows=LightShadows.None;
                    light.enabled=false;
                    stationLights[i]=light;
                }
            }
            if(!preview)
            {
                lastMask=-1;
                ShowProgress(0);
                Physics.SyncTransforms();
            }
            stage.RefreshStationNavigation();
            var safe=Map002Stage.Group(root,"Biển khu vực an toàn");
            safe.position=stage.Layout.Gate;
            safe.rotation=stage.Layout.Root.rotation;
            Map002Stage.Box("Bảng cửa thoát",safe,Vector3.up*4.1f,new Vector3(5.6f,.85f,.21f),dark,false);
            WriteBothSides(safe,4.1f,"LỐI THOÁT · KHU AN TOÀN",stationUnlocked,.082f);
            if(showSectorSigns) BuildSectors(stage,root,dark);
        }

        private Vector3 CabinetSize=>new Vector3(Mathf.Clamp(stationSize.x,.55f,3f),
            Mathf.Clamp(stationSize.y,.95f,2.8f),Mathf.Clamp(stationSize.z,.5f,3f));

        private bool CabinetFits(Map002Stage stage,Vector3 floor,bool needsWater)
        {
            const float probeRadius=.55f;
            if(!stage.Traverse(floor,floor,probeRadius)) return false;
            var size=CabinetSize;
            var root=stage.Layout.Root;
            Vector3 dx=root.right*(size.x*.5f);
            Vector3 dz=root.forward*(size.z*.5f);
            for(int x=-1;x<=1;x+=2)
            for(int z=-1;z<=1;z+=2)
            {
                Vector3 corner=stage.OnFloor(floor+dx*x+dz*z);
                if(stage.Wet(corner)!=needsWater||!stage.Traverse(corner,corner,probeRadius)) return false;
            }
            return true;
        }

        private float StationClearance
        {
            get
            {
                var size=CabinetSize;
                return .5f*new Vector2(size.x,size.z).magnitude+.42f;
            }
        }

        internal bool ClearOfStations(Map002Stage stage,Vector3 point) =>
            stations==null||OutsideCabinets(point,stage.Layout.Root.up);

        private bool OutsideCabinets(Vector3 point,Vector3 up)
        {
            float squared=StationClearance*StationClearance;
            foreach(var station in stations)
                if(Vector3.ProjectOnPlane(point-station,up).sqrMagnitude<=squared) return false;
            return true;
        }

        private void BuildSectors(Map002Stage stage,Transform root,Material dark)
        {
            var grid=stage.Layout;
            var up=grid.Root.up;
            Vector3[] directions={grid.Root.right,-grid.Root.right,grid.Root.forward,-grid.Root.forward};
            var size=new Vector2(Mathf.Max(.25f,signSize.x),Mathf.Max(.20f,signSize.y));
            float reach=(stage.Point(Vector2Int.right)-stage.Point(Vector2Int.zero)).magnitude*3;
            for(int row=0;row<sectorRows;row++)
            for(int col=0;col<sectorColumns;col++)
            {
                Vector2Int center=new Vector2Int((2*col+1)*grid.NavigationColumns/(2*sectorColumns),
                    (2*row+1)*grid.NavigationRows/(2*sectorRows));
                var cells=stage.PatrolCells().Where(c=>c.x*sectorColumns/grid.NavigationColumns==col&&
                    c.y*sectorRows/grid.NavigationRows==row).OrderBy(c=>(c-center).sqrMagnitude);
                string name=$"{(char)('A'+row)}{col+1}";
                foreach(var cell in cells)
                {
                    if(!TryWallMount(grid.Root,stage.Point(cell),up,directions,reach,size,
                        out var position,out var normal)) continue;
                    var sign=Map002Stage.Group(root,"Khu "+name);
                    sign.SetPositionAndRotation(position,Quaternion.LookRotation(-normal,up));
                    // The rear half of the thin plaque sits inside the wall. The only label faces the corridor.
                    Map002Stage.Box("Biển khu",sign,Vector3.zero,new Vector3(size.x,size.y,.056f),dark,false);
                    Map002Stage.Text(sign,new Vector3(0,0,-.036f),name,signColor,
                        Mathf.Min(size.y*.14f,size.x/(name.Length*6f)));
                    break;
                }
            }
        }

        private bool TryWallMount(Transform layoutRoot,Vector3 floor,Vector3 up,Vector3[] directions,float reach,
            Vector2 size,out Vector3 position,out Vector3 normal)
        {
            position=normal=default;
            float best=reach;
            foreach(var direction in directions)
            {
                if(!Physics.Raycast(floor+up*.85f,direction,out RaycastHit hit,best,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                if(!(hit.collider is BoxCollider wall)||wall.name!="Concrete partition"||
                    !wall.transform.IsChildOf(layoutRoot)||Mathf.Abs(Vector3.Dot(up,hit.normal))>.05f) continue;

                var wallTransform=wall.transform;
                Vector3 across=Vector3.Cross(up,hit.normal).normalized;
                float width=Mathf.Abs(Vector3.Dot(across,wallTransform.TransformVector(Vector3.right*wall.size.x)))+
                    Mathf.Abs(Vector3.Dot(across,wallTransform.TransformVector(Vector3.forward*wall.size.z)));
                float height=wallTransform.TransformVector(Vector3.up*wall.size.y).magnitude;
                float slackX=(width-size.x)*.5f-.04f,slackY=(height-size.y)*.5f-.04f;
                if(slackX<0||slackY<0) continue;
                Vector3 center=wallTransform.TransformPoint(wall.center);
                Vector3 face=center+hit.normal*Vector3.Dot(hit.point-center,hit.normal);
                float horizontal=Mathf.Clamp(Vector3.Dot(hit.point-face,across),-slackX,slackX);
                float vertical=Mathf.Clamp(Vector3.Dot(floor+up*signHeight-face,up),-slackY,slackY);
                best=hit.distance;
                normal=hit.normal;
                position=face+across*horizontal+up*vertical+normal*.004f;
            }
            return normal.sqrMagnitude>.01f;
        }

        private static void WriteBothSides(Transform parent,float height,string text,Color color,float size)
        {
            Map002Stage.Text(parent,new Vector3(0,height,-.13f),text,color,size);
            var back=Map002Stage.Text(parent,new Vector3(0,height,.13f),text,color,size);
            back.transform.localRotation=Quaternion.Euler(0,180,0);
        }

        internal string SectorAt(Map002Stage stage,Vector3 position)
        {
            var grid=stage.Layout;
            var cell=stage.Cell(position);
            if(cell.x<0||cell.y<0||cell.x>=grid.NavigationColumns||cell.y>=grid.NavigationRows) return "";
            return $"{(char)('A'+cell.y*sectorRows/grid.NavigationRows)}{cell.x*sectorColumns/grid.NavigationColumns+1}";
        }

        internal void ShowProgress(int mask)
        {
            if(lastMask==mask) return;
            lastMask=mask;
            for(int i=0;i<indicatorMaterials.Length;i++)
            {
                var material=indicatorMaterials[i];
                if(material==null) continue;
                bool unlocked=(mask&(1<<i))!=0;
                var color=unlocked?stationUnlocked:stationLocked;
                material.color=color;
                if(material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor",color*(unlocked?2.5f:.22f));
                }
                if(stationLights[i]!=null) stationLights[i].enabled=unlocked;
                if(stationLabels[i]!=null)
                {
                    stationLabels[i].text=unlocked?"ĐÃ MỞ":$"CHÌA {i+1:00}";
                    stationLabels[i].color=unlocked?stationUnlocked:signColor;
                }
            }
        }

        internal void ResetPreview()
        {
            stations=null;
        }
    }
}
