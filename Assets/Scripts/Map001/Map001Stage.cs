using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Map001Lighting),typeof(Map001Water),typeof(Map001Fog))]
    [RequireComponent(typeof(Map001Pillars),typeof(Map001Blocks),typeof(Map001Objectives))]
    [RequireComponent(typeof(Map001Items),typeof(Map001Hunt))]
    public sealed partial class Map001Stage : MonoBehaviour
    {
        public const string Title = "Vùng nước tối";
        [Header("Phòng ngập nước")]
        [Range(100,1000)] public float worldSize=500;
        [Range(5,100)] public float wallHeight=50;
        [Min(.1f)] public float floorThickness=5, wallThickness=5, ceilingThickness=5;
        public bool ceilingInGame=true, ceilingInPreview;
        public Material floorMaterial, wallMaterial, ceilingMaterial;
        public Color floorColor=new Color(.22f,.28f,.30f), wallColor=new Color(.23f,.29f,.31f);
        public Color floorInLight=new Color(.44f,.57f,.57f), wallInLight=new Color(.44f,.54f,.52f);
        [Header("Mốc người chơi")]
        public Transform[] playerMarkers=new Transform[4];
        [Header("Xem trước vật phẩm và quái")]
        public bool showPreviewSpawns=true, showPreviewItems=true, showPreviewMonsters=true;
        public int previewSeed=3612;
        private Transform built;
        public Map001Lighting Lighting => GetComponent<Map001Lighting>();
        public Map001Water Water => GetComponent<Map001Water>();
        public Map001Fog Fog => GetComponent<Map001Fog>();
        public Map001Pillars Pillars => GetComponent<Map001Pillars>();
        public Map001Blocks Blocks => GetComponent<Map001Blocks>();
        public Map001Objectives Objectives => GetComponent<Map001Objectives>();
        public Map001Items Items => GetComponent<Map001Items>();
        public Map001Hunt Monsters => GetComponent<Map001Hunt>();

        public bool HasSystems=>Lighting!=null&&Water!=null&&Fog!=null&&Pillars!=null&&Blocks!=null&&
            Objectives!=null&&Items!=null&&Monsters!=null;

        private readonly List<Material> materials=new List<Material>();
        private int playerSolidMask;
        private readonly List<(Vector2 center,float radius)> obstacles=new List<(Vector2,float)>();
        private readonly Vector2[] defaultSpawns={new Vector2(-.37f,-.36f),new Vector2(.36f,-.38f),
            new Vector2(-.38f,.37f),new Vector2(.37f,.35f)};
        private const float NavInset=6;
        private float NavHalf=>worldSize*.5f-NavInset;
        private int NavSteps=>Mathf.Clamp(Mathf.CeilToInt(NavHalf*2/8),12,125);
        private float NavStep=>NavHalf*2/NavSteps;
        private Vector2[] reserved;
        internal Rect ExitDryArea { get; private set; }
        private Vector2Int[] patrolCells;
        public bool LightsOn=>Lighting.Powered;
        public Color FogColor=>Fog.fogColor;
        public float WaterLevel=>Water.waterEnabled?Water.waterDepth:0;
        public string ItemLabel(string id)=>Items.ItemLabel(id);
        public Map001Items.AssetEntry Get(string id)=>Items.Get(id);
        public Vector3 Spawn(int slot)=>Marker(playerMarkers,slot,defaultSpawns[slot]);
        public Vector3 Station(int index)=>Objectives.Station(this,index);
        public Vector3 Exit=>Objectives.Exit(this);
        internal Vector3 Marker(Transform[] markers,int index,Vector2 fallback)=>
            markers!=null&&index<markers.Length&&markers[index]!=null?OnFloor(markers[index].position,NavInset):ToWorld(fallback*worldSize);
        internal Vector3 ToWorld(Vector2 p)=>transform.TransformPoint(new Vector3(p.x,0,p.y));
        private Vector2 Planar(Vector3 p) { var q=transform.InverseTransformPoint(p); return new Vector2(q.x,q.z); }
        public Vector3 OnFloor(Vector3 p,float inset=1)
        {
            var q=Planar(p); float bound=Mathf.Max(1,worldSize*.5f-inset);
            return ToWorld(new Vector2(Mathf.Clamp(q.x,-bound,bound),Mathf.Clamp(q.y,-bound,bound)));
        }
        public bool Wet(Vector3 p)
        {
            var q=transform.InverseTransformPoint(p);
            return Water.waterEnabled&&Mathf.Abs(q.x)<worldSize*.5f&&Mathf.Abs(q.z)<worldSize*.5f&&q.y<WaterLevel+.12f&&!ExitDryArea.Contains(new Vector2(q.x,q.z));
        }
        public Vector3 ItemPosition(Vector3 p)=>
            OnFloor(p)+transform.up*(WaterLevel+.24f);
        public Vector3 Point(Vector2Int cell)=>ToWorld(GridPoint(cell));
        private Vector2 GridPoint(Vector2Int cell)=>new Vector2(cell.x*NavStep-NavHalf,cell.y*NavStep-NavHalf);
        public Vector2Int Cell(Vector3 p)
        {
            var q=Planar(p);
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((q.x+NavHalf)/NavStep),0,NavSteps),
                Mathf.Clamp(Mathf.RoundToInt((q.y+NavHalf)/NavStep),0,NavSteps));
        }
        public bool Open(Vector2Int node)=>node.x>=0&&node.y>=0&&node.x<=NavSteps&&node.y<=NavSteps&&ClearPoint(GridPoint(node),.72f);
        internal bool ClearPoint(Vector2 p,float gap)=>!obstacles.Any(o=>(o.center-p).sqrMagnitude<(o.radius+gap)*(o.radius+gap));
        public bool Traverse(Vector3 start,Vector3 end,float gap=.64f)
        {
            var a=Planar(start); var b=Planar(end); var delta=b-a;
            float length=delta.sqrMagnitude;
            if(length<.001f) return ClearPoint(a,gap);
            foreach(var obstacle in obstacles)
            {
                float t=Mathf.Clamp01(Vector2.Dot(obstacle.center-a,delta)/length);
                if((obstacle.center-(a+t*delta)).sqrMagnitude<(obstacle.radius+gap)*(obstacle.radius+gap)) return false;
            }
            return true;
        }
        public Vector2Int[] PatrolCells()
        {
            if(patrolCells!=null) return patrolCells;
            var nodes=new List<Vector2Int>();
            for(int z=0;z<=NavSteps;z++)
                for(int x=0;x<=NavSteps;x++)
                {
                    var n=new Vector2Int(x,z);
                    if(Open(n)) nodes.Add(n);
                }
            return patrolCells=nodes.ToArray();
        }
        public Vector3 MonsterPoint(int index,Vector3 fallback)
        {
            var marker=Monsters.monsterMarkers!=null&&index<Monsters.monsterMarkers.Length?Monsters.monsterMarkers[index]:null;
            if(marker==null) return fallback;
            var candidate=OnFloor(marker.position,NavInset);
            return ClearPoint(Planar(candidate),.8f)?candidate:fallback;
        }
        public bool TryManualItem(string id,int key,int occurrence,out Vector3 location)
        {
            location=default;
            var match=(Items.pickupMarkers??Array.Empty<Map001Items.PickupMarker>()).Where(m=>m?.marker!=null&&m.id==id&&
                (id!="key"||m.keyNumber==key)).Skip(occurrence).FirstOrDefault();
            if(match==null) return false;
            location = OnFloor(match.marker.position);
            if (ExitProtected(location)) return false;
            if (Blocks.TryPickupTop(location, transform.up, out var top))
            {
                location = top;
                return true;
            }
            return Traverse(location, location, .5f);
        }

        public Transform Build(bool preview=false)
        {
            if(built!=null) return built;
            if(!HasSystems) throw new InvalidOperationException("Scene Map001 thiếu component hệ thống. Mở scene Map001.unity trong gói cập nhật.");
            built = preview ? PreviewGroup(transform, "Generated Map001") : Group(transform, "Generated Map001");
            ExitDryArea=Objectives.DryArea(this);
            reserved=Enumerable.Range(0,4).Select(i=>Planar(Spawn(i))).Concat(Enumerable.Range(0,3)
                .Select(i=>Planar(Station(i)))).Append(Planar(Exit)).Concat((Items.pickupMarkers??Array.Empty<Map001Items.PickupMarker>())
                    .Where(m=>m?.marker!=null).Select(m=>Planar(OnFloor(m.marker.position)))).ToArray();
            var floor=floorMaterial!=null?floorMaterial:Surface(floorColor,floorInLight);
            var wall=wallMaterial!=null?wallMaterial:Surface(wallColor,wallInLight);
            var ceiling=ceilingMaterial!=null?ceilingMaterial:wall;
            var metal=Surface(Pillars.plateColor,new Color(.35f,.51f,.50f));
            var concrete=Group(built,"Tường · sàn · trần");
            RegisterPlayerSolid(Box("Sàn bê tông",concrete,Vector3.down*(floorThickness*.5f),
                new Vector3(worldSize,floorThickness,worldSize),floor).GetComponent<Collider>());
            int gateWall=Objectives.WallIndex(this);
            for(int i=0;i<4;i++)
            {
                if(i==gateWall)
                {
                    var wallTurn=Quaternion.Euler(0,90*i,0);
                    float half=worldSize*.5f+wallThickness;
                    float offset=Objectives.GateOffset(this);
                    float opening=Objectives.Width;
                    float height=Objectives.Height(this);
                    WallPanel(-half,offset-opening*.5f,0,wallHeight);
                    WallPanel(offset+opening*.5f,half,0,wallHeight);
                    WallPanel(offset-opening*.5f,offset+opening*.5f,height,wallHeight);
                    continue;

                    void WallPanel(float start,float end,float bottom,float top)
                    {
                        if(end<=start||top<=bottom) return;
                        var part=Box("Tường cạnh cổng",concrete,
                            wallTurn*new Vector3((start+end)*.5f,(bottom+top)*.5f,worldSize*.5f+wallThickness*.5f),
                            new Vector3(end-start,top-bottom,wallThickness),wall);
                        part.transform.localRotation=wallTurn;
                        RegisterPlayerSolid(part.GetComponent<Collider>());
                    }
                }
                var wallOrigin=new Vector3(0,wallHeight*.5f,worldSize*.5f+wallThickness*.5f);
                var rot=Quaternion.Euler(0,90*i,0);
                var panel=Box("Tường "+(i+1),concrete,rot*wallOrigin,new Vector3(worldSize+wallThickness*2,wallHeight,wallThickness),wall);
                panel.transform.localRotation=rot;
                RegisterPlayerSolid(panel.GetComponent<Collider>());
                var band=Box("Dải kim loại",concrete,rot*new Vector3(0,3.6f,worldSize*.5f-.05f),
                    new Vector3(worldSize,.18f,.08f),metal,false);
                band.transform.localRotation=rot;
            }
            if(preview?ceilingInPreview:ceilingInGame)
                RegisterPlayerSolid(Box("Trần bê tông",concrete,Vector3.up*(wallHeight+ceilingThickness*.5f),
                    new Vector3(worldSize,ceilingThickness,worldSize),ceiling).GetComponent<Collider>());
            Pillars.Build(this,built);
            Blocks.Build(this,built);
            Objectives.Build(this,built);
            Lighting.Build(this,built,preview);
            Water.Build(this,built,preview);
            Fog.Build(this,built,preview);
            Physics.SyncTransforms();
            if (preview) BuildMarkersPreview();
            return built;
        }

        internal int PlayerSolidMask=>playerSolidMask;
        internal void RegisterPlayerSolid(Collider collider)
        {
            if(collider==null) return;
            collider.enabled=true;
            collider.isTrigger=false;
            playerSolidMask|=1<<collider.gameObject.layer;
        }

        internal void RegisterSolidPrefab(GameObject root)
        {
            bool found=false;
            foreach(var shape in root.GetComponentsInChildren<Collider>())
            {
                if(!shape.enabled||shape.isTrigger) continue;
                RegisterPlayerSolid(shape);
                found=true;
            }
            if(found) return;

            Bounds bounds=default;
            bool hasBounds=false;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>())
            {
                Bounds local=renderer.localBounds;
                var toRoot=root.transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    Vector3 offset=Vector3.Scale(local.extents,new Vector3(
                        (i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    Vector3 point=toRoot.MultiplyPoint3x4(local.center+offset);
                    if(hasBounds) bounds.Encapsulate(point);
                    else { bounds=new Bounds(point,Vector3.zero); hasBounds=true; }
                }
            }
            if(!hasBounds) return;
            var fallback=root.AddComponent<BoxCollider>();
            fallback.center=bounds.center;
            fallback.size=Vector3.Max(bounds.size,Vector3.one*.04f);
            RegisterPlayerSolid(fallback);
        }

        internal bool ExitProtected(Vector3 point)=>ExitDryArea.Contains(Planar(point));

        internal bool MonsterExitProtected(Vector3 point) => Objectives.Safety.ContainsInterior(point);

        internal bool MonsterOpen(Vector2Int cell) => Open(cell) &&
            !Objectives.Safety.BlocksMonster(Point(cell), Point(cell), .64f);

        internal bool MonsterTraverse(Vector3 start, Vector3 end, float gap = .64f) =>
            !Objectives.Safety.BlocksMonster(start, end, gap) && Traverse(start, end, gap);

        internal void AddObstacle(Vector2 center,float radius)=>obstacles.Add((center,radius));
        internal bool NearReserved(Vector2 center,float distance)=>
            Rect.MinMaxRect(ExitDryArea.xMin-distance,ExitDryArea.yMin-distance,
                ExitDryArea.xMax+distance,ExitDryArea.yMax+distance).Contains(center)||
            reserved.Any(point=>(point-center).sqrMagnitude<distance*distance);
        public void ShowProgress(int mask,bool open)=>Objectives.ShowProgress(mask,open);
        public void TogglePower()=>Lighting.SetPower(!Lighting.Powered);
        public void ToggleFog()=>Fog.SetFog(!Fog.FogOn);
        public void Ripple(Vector3 position,float strength)=>Water.Ripple(position,strength);
        internal void SetTorch(Light torch)=>Lighting.SetTorch(torch);

        public void ClearPreview()
        {
            if (Application.isPlaying) return;
            ClearItemPreview();
            RemovePreviewGroup(transform, "Generated Player - Monsters");
            RemovePreviewGroup(transform, "Xem trước quái vật");
            ReleaseSystems();
            RemovePreviewGroup(transform, "Generated Map001");
            RemovePreviewGroup(transform, "Xem trước · Phòng ngập nước");
            built = null;
            ReleaseMaterials();
            obstacles.Clear();
            patrolCells = null;
            playerSolidMask = 0;
        }
        private void OnDestroy()
        {
            ReleaseSystems();
            ReleaseMaterials();
        }
        private void ReleaseSystems()
        {
            var lights=Lighting; if(lights!=null) lights.Clear();
            var water=Water; if(water!=null) water.Clear();
            var fog=Fog; if(fog!=null) fog.Clear();
            var blocks=Blocks; if(blocks!=null) blocks.Clear();
        }

        public static void DestroyGenerated(UnityEngine.Object obj)
        {
            if(obj==null) return;
            if(Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        private void ReleaseMaterials()
        {
            foreach(var material in materials)
                if(material!=null) { if(Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
            materials.Clear();
        }
        public Material MaterialFor(Color color)=>Surface(color,Color.Lerp(color,Color.white,.23f));
        internal IReadOnlyList<Material> Materials=>materials;
        internal Material Surface(Color dark,Color lit)
        {
            var shader=Resources.Load<Shader>("Map001FloodSurface");
            if(shader==null) shader=Shader.Find("Standard");
            var material=new Material(shader){hideFlags=HideFlags.DontSave};
            if(material.HasProperty("_MapColor"))
            {
                material.SetColor("_MapColor",dark);
                material.SetColor("_MapLitColor",lit);
            }
            else material.color=dark;
            TrackMaterial(material);
            return material;
        }
        internal void TrackMaterial(Material material)
        {
            materials.Add(material);
            Lighting.ApplyLight(material);
            Fog.ApplyFog(material);
        }
        internal static Transform Group(Transform parent,string name)
        {
            var node=new GameObject(name).transform; node.SetParent(parent,false); return node;
        }
        public static Vector2 GridAnchor(int col,int row,int cols,int rows,float half)=>
            new Vector2(cols<2?0:Mathf.Lerp(-half,half,col/(float)(cols-1)),rows<2?0:Mathf.Lerp(-half,half,row/(float)(rows-1)));
        public static GameObject Box(string name,Transform parent,Vector3 at,Vector3 size,Material material,bool solid=true)=>
            Primitive(PrimitiveType.Cube,name,parent,at,size,material,solid);
        internal static GameObject Primitive(PrimitiveType type,string name,Transform parent,Vector3 at,Vector3 size,Material material,bool solid)
        {
            var shape=GameObject.CreatePrimitive(type); shape.name=name;
            shape.transform.SetParent(parent,false); shape.transform.localPosition=at; shape.transform.localScale=size;
            shape.GetComponent<Renderer>().sharedMaterial=material;
            var collider=shape.GetComponent<Collider>(); if(collider!=null) collider.enabled=solid;
            return shape;
        }
        public static TextMesh Text(Transform parent,Vector3 at,string value,Color tint,float size)
        {
            var label=new GameObject(value,typeof(TextMesh)).GetComponent<TextMesh>();
            label.transform.SetParent(parent,false); label.transform.localPosition=at;
            label.text=value; label.characterSize=size; label.fontSize=52; label.anchor=TextAnchor.MiddleCenter; label.color=tint;
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font!=null) { label.font=font; label.GetComponent<Renderer>().sharedMaterial=font.material; }
            return label;
        }
        internal static void GroundVisual(GameObject obj,Vector3 up,Vector3 at)
        {
            var renderers=obj.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0) return;
            float bottom=renderers.Min(r=>Vector3.Dot(r.bounds.center,up)-Vector3.Dot(r.bounds.extents,
                new Vector3(Mathf.Abs(up.x),Mathf.Abs(up.y),Mathf.Abs(up.z))));
            obj.transform.position+=up*(Vector3.Dot(at,up)-bottom);
        }
    }
}
