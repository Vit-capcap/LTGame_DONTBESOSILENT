using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PressurePump.MapTwo
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Map002Items),typeof(Map002Hunt),typeof(Map002ActionAudio))]
    [RequireComponent(typeof(Map002Objectives))]
    public sealed partial class Map002Stage : MonoBehaviour
    {
        public const string Title = Map002Gameplay.Title;
        [Header("Điểm vào và màu nền")]
        public Transform[] playerMarkers = new Transform[4];
        public Color backgroundColor = new Color(.038f,.065f,.073f);

        private readonly List<Material> materials = new List<Material>();
        private Vector2Int[] cells;
        internal Map002Gameplay Layout { get; private set; }
        internal string MapId => "Map002";
        internal string DisplayTitle => Title;
        internal float Extent => Layout.Extent;
        internal bool SpawnMissionItems => Layout != null ? Layout.spawnMissionItems :
            GetComponent<Map002Gameplay>()?.spawnMissionItems ?? true;
        internal bool GatePassable => Layout.GatePassable;
        internal Color FogColor => backgroundColor;
        internal float WaterLevel => Layout.WaterHeight;
        internal int PlayerSolidMask { get; private set; }
        public Map002Items Items => GetComponent<Map002Items>();
        public Map002Hunt Monsters => GetComponent<Map002Hunt>();
        public Vector3 Exit => Layout.Exit;
        public Map002Objectives Objectives=>GetComponent<Map002Objectives>();
        public Vector3 Gate=>Layout.Gate;
        public Vector3[] Stations=>Objectives.Positions(this);

        public void Build()
        {
            Layout = GetComponent<Map002Gameplay>();
            if(Layout==null || !Layout.Prepare(this))
                throw new InvalidOperationException("Map002 cần bố cục trạm lọc, bốn điểm sinh và cửa thoát.");
            if(Objectives==null) gameObject.AddComponent<Map002Objectives>();
            Objectives.Build(this,transform,preview:false);
        }

        internal void RegisterPlayerSolid(Collider collider)
        {
            if(collider!=null && collider.enabled && !collider.isTrigger)
                PlayerSolidMask |= 1 << collider.gameObject.layer;
        }

        public Vector3 Spawn(int slot)
        {
            Transform marker = playerMarkers!=null && slot<playerMarkers.Length ? playerMarkers[slot] : null;
            return marker != null ? Layout.Ground(marker.position) : Layout.Spawn(slot);
        }

        public Vector3 OnFloor(Vector3 point)=>Layout.Ground(point);
        public bool Wet(Vector3 point)=>Layout.Wet(point);
        public Vector2Int Cell(Vector3 point)=>Layout.Cell(point);
        public Vector3 Point(Vector2Int cell)=>Layout.Point(cell);
        public bool Open(Vector2Int cell)=>Layout.Open(cell)&&
            (Objectives==null||Objectives.ClearOfStations(this,Point(cell)));
        public bool Traverse(Vector3 start,Vector3 end,float gap=.64f)=>Layout.Traverse(start,end,gap);
        internal bool ExitProtected(Vector3 point)=>Layout.ProtectedExit(point);
        internal bool MonsterOpen(Vector2Int cell)=>Open(cell)&&!ExitProtected(Point(cell));
        internal bool MonsterTraverse(Vector3 start,Vector3 end,float gap=.64f)=>
            !Layout.CrossesExit(start,end,gap)&&Traverse(start,end,gap);
        public Vector2Int[] PatrolCells()=>cells??=Layout.Cells.ToArray();
        internal void RefreshStationNavigation()=>cells=Layout.Cells.Where(Open).ToArray();

        public Map002Items.AssetEntry Get(string id)=>Items.Get(id);
        public string ItemLabel(string id)=>Items.ItemLabel(id);
        public bool TryManualItem(string id,int key,int occurrence,out Vector3 location)
        {
            location=default;
            var marker=(Items.pickupMarkers??Array.Empty<Map002Items.PickupMarker>())
                .Where(m=>m?.marker!=null&&m.id==id&&(id!="key"||m.keyNumber==key))
                .Skip(occurrence).FirstOrDefault();
            if(marker==null) return false;
            location=OnFloor(marker.marker.position);
            return !ExitProtected(location)&&Traverse(location,location,.5f);
        }

        internal void ApplyRoundClock(float elapsed)=>Layout.UpdateClock(elapsed);
        internal void BindRoundCamera(Camera camera)=>Layout.SetCamera(camera);
        internal void ShowProgress(int mask,bool open)
        {
            Objectives.ShowProgress(mask);
            Layout.ShowGate(open);
        }
        internal void Ripple(Vector3 at,float strength)=>Layout.Ripple(at,strength);
        internal void SetTorch(Light light) { if(Layout!=null) Layout.SetTorch(light); }

        public Material MaterialFor(Color color)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            var material=new Material(shader){hideFlags=HideFlags.DontSave,color=color};
            TrackMaterial(material);
            return material;
        }
        internal void TrackMaterial(Material material)=>materials.Add(material);
        private void OnDestroy()=>ReleaseMaterials();

        private void ReleaseMaterials()
        {
            foreach(var material in materials)
            {
                if(material==null) continue;
                if(Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
            materials.Clear();
        }

        internal static Transform Group(Transform parent,string name)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            return node;
        }
        public static GameObject Box(string name,Transform parent,Vector3 at,Vector3 size,Material material,bool solid=true)=>
            Primitive(PrimitiveType.Cube,name,parent,at,size,material,solid);
        internal static GameObject Primitive(PrimitiveType type,string name,Transform parent,Vector3 at,Vector3 size,Material material,bool solid)
        {
            var shape=GameObject.CreatePrimitive(type);
            shape.name=name;
            shape.transform.SetParent(parent,false);
            shape.transform.localPosition=at;
            shape.transform.localScale=size;
            shape.GetComponent<Renderer>().sharedMaterial=material;
            var collider=shape.GetComponent<Collider>();
            if(collider!=null) collider.enabled=solid;
            return shape;
        }
        public static TextMesh Text(Transform parent,Vector3 at,string text,Color color,float size)
        {
            var label=new GameObject(text,typeof(TextMesh)).GetComponent<TextMesh>();
            label.transform.SetParent(parent,false);
            label.transform.localPosition=at;
            label.text=text;
            label.color=color;
            label.characterSize=size;
            label.fontSize=52;
            label.anchor=TextAnchor.MiddleCenter;
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font!=null)
            {
                label.font=font;
                label.GetComponent<Renderer>().sharedMaterial=font.material;
            }
            return label;
        }
    }
}
