using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using static PressurePump.MapOne.Map001Stage;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    public sealed class Map001Blocks : MonoBehaviour
    {
        [Header("Khối sàn và trang trí")]
        public int decorationSeed=12345;
        [Tooltip("Khoảng cách tối thiểu giữa mép block và tường.")]
        [FormerlySerializedAs("decorationMargin")]
        [Min(0)] public float floorMargin = 15f;
        [Tooltip("Khoảng cách an toàn giữa block, cột và các block khác.")]
        [FormerlySerializedAs("decorationGap")]
        [Min(0)] public float blockSpacing = 2f;
        public Decoration[] decorations =
        {
            new Decoration("Khối nhỏ",200,new Vector3(3,1,2),new Color(.45f,.43f,.38f),0),
            new Decoration("Khối vừa",100,new Vector3(5,1,3),new Color(.35f,.38f,.42f),6),
            new Decoration("Khối lớn",50,new Vector3(8,1,5),new Color(.30f,.32f,.35f),0)
        };
        [Serializable] public sealed class Decoration
        {
            public string label;
            public GameObject prefab;
            public Material material;
            public Vector3 dimensions;
            [Range(0,500)] public int count;
            [Min(.1f)] public float footprint=1.5f;
            [FormerlySerializedAs("color")]
            public Color colorInDark;
            public Color colorInLight=new Color(.64f,.81f,.78f);
            [Tooltip("Áp hai màu lên prefab hoặc vật liệu tùy chỉnh bằng shader Map001.")]
            public bool applyLightColorsToCustomMaterials;
            public bool randomRotation = true;
            [HideInInspector] public bool solid = true;
            public float rotateDegrees;
            public Decoration(string label,int count,Vector3 dimensions,Color color,float rotateDegrees)
            {
                this.label=label; this.count=count; this.dimensions=dimensions; colorInDark=color; this.rotateDegrees=rotateDegrees;
            }
        }
        private sealed class Spin
        {
            public Transform node;
            public float angle, speed;
        }

        private readonly List<Spin> spinning = new List<Spin>();
        private readonly Dictionary<Collider, Transform> platforms = new Dictionary<Collider, Transform>();
        private readonly HashSet<Collider> blockShapes = new HashSet<Collider>();
        private readonly RaycastHit[] topHits = new RaycastHit[24];
        private float highestBlock;
        public int ActualDecorations { get; private set; }

        private void Update()
        {
            if (spinning.Count == 0) return;
            foreach (var block in spinning)
            {
                if (block.node == null) continue;
                block.angle = Mathf.Repeat(block.angle + block.speed * Time.deltaTime, 360f);
                block.node.localRotation = Quaternion.Euler(0f, block.angle, 0f);
            }
            Physics.SyncTransforms();
        }

        internal void Clear()
        {
            spinning.Clear();
            platforms.Clear();
            blockShapes.Clear();
            highestBlock = 0f;
        }

        internal bool TryPlatform(Collider shape, out Transform platform) => platforms.TryGetValue(shape, out platform);

        internal bool TryPickupTop(Vector3 point, Vector3 up, out Vector3 top)
        {
            top = default;
            if (blockShapes.Count == 0) return false;
            float castHeight = highestBlock + 1f;
            var origin = point + up * castHeight;
            int hits = Physics.RaycastNonAlloc(origin, -up, topHits, castHeight + 1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < hits; i++)
            {
                var hit = topHits[i];
                if (!blockShapes.Contains(hit.collider) || hit.distance >= nearest || Vector3.Dot(hit.normal, up) < .65f) continue;
                nearest = hit.distance;
                top = hit.point;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        internal List<Vector3> PickupCenters(Map001Stage stage, float jumpHeight)
        {
            var result = new List<Vector3>();
            foreach (var shape in blockShapes)
            {
                if (!(shape is BoxCollider box) || !box.enabled || !box.gameObject.activeInHierarchy) continue;
                var top = box.transform.TransformPoint(box.center + Vector3.up * box.size.y * .5f);
                if (jumpHeight > .05f && Vector3.Dot(top - stage.OnFloor(top), stage.transform.up) <= jumpHeight &&
                    !stage.Wet(top) && !stage.ExitProtected(top)) result.Add(top);
            }
            return result;
        }

        internal void Build(Map001Stage stage,Transform root)
        {
            Clear();
            var group = Group(root, "Các khối rải ngẫu nhiên");
            var random = stage.PlacementRandom(decorationSeed);
            ActualDecorations=0;

            foreach(var spec in decorations??Array.Empty<Decoration>())
            {
                if(spec==null||spec.count<=0) continue;
                var row=Group(group,spec.label);
                var variants=new Dictionary<Material,Material>();
                Material fallback=null;
                if(spec.prefab==null||spec.applyLightColorsToCustomMaterials)
                    fallback=stage.Surface(spec.colorInDark,spec.colorInLight);
                var baseMaterial=spec.material!=null?GetVariant(stage,spec,spec.material,variants):fallback;
                Vector3 size=Vector3.Max(spec.dimensions,Vector3.one*.1f);
                int placed=0;
                for(int i=0;i<spec.count;i++)
                {
                    var origin=Group(row,$"{spec.label} {i+1}");
                    GameObject model;
                    if(spec.prefab!=null)
                    {
                        model=Instantiate(spec.prefab,origin,false);
                        model.transform.localScale=Vector3.Scale(model.transform.localScale,size);
                    }
                    else model=Box("Khối bê tông",origin,Vector3.up*size.y*.5f,size,baseMaterial,false);

                    var bounds=MeasureModel(model,origin,size,out float floor);
                    model.transform.localPosition-=new Vector3(bounds.center.x,floor,bounds.center.z);
                    float obstacleRadius = Mathf.Max(new Vector2(bounds.extents.x, bounds.extents.z).magnitude,
                        spec.prefab != null ? spec.footprint : 0f);
                    if (!stage.TryRandomObstacle(random, obstacleRadius, floorMargin, blockSpacing, 8f, out var point))
                    {
                        origin.gameObject.SetActive(false);
                        DestroyGenerated(origin.gameObject);
                        continue;
                    }

                    float angle = spec.randomRotation ? (float)random.NextDouble() * 360f : 0f;
                    bool rotates = Mathf.Abs(spec.rotateDegrees) > .001f;
                    origin.localRotation = Quaternion.Euler(0f, angle, 0f);
                    origin.localPosition = new Vector3(point.x, 0f, point.y);
                    stage.AddObstacle(point, obstacleRadius);
                    if(spec.prefab!=null)
                    {
                        foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                        {
                            if(spec.material==null&&!spec.applyLightColorsToCustomMaterials) continue;
                            var slots=renderer.sharedMaterials;
                            for(int slot=0;slot<slots.Length;slot++)
                                slots[slot]=spec.material!=null?baseMaterial:slots[slot]==null?fallback:
                                    GetVariant(stage,spec,slots[slot],variants);
                            renderer.sharedMaterials=slots;
                        }
                    }
                    foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                    var solid = origin.gameObject.AddComponent<BoxCollider>();
                    solid.center = new Vector3(0f, bounds.center.y - floor, 0f);
                    solid.size = Vector3.Max(bounds.size, Vector3.one * .04f);
                    stage.RegisterPlayerSolid(solid);
                    blockShapes.Add(solid);
                    Vector3 top = origin.TransformPoint(solid.center + Vector3.up * solid.size.y * .5f);
                    highestBlock = Mathf.Max(highestBlock, Vector3.Dot(top - stage.transform.position, stage.transform.up));
                    if (rotates)
                    {
                        platforms.Add(solid, origin);
                        spinning.Add(new Spin { node = origin, angle = angle, speed = spec.rotateDegrees });
                    }
                    placed++;
                    ActualDecorations++;

                }

                if (placed < spec.count)
                    Debug.LogWarning($"Map001: {spec.label} đặt được {placed}/{spec.count} block trong vùng sàn trống.", this);
            }
        }

        private static Bounds MeasureModel(GameObject model, Transform origin, Vector3 fallback,out float floor)
        {
            bool found=false;
            var bounds=new Bounds(Vector3.up*fallback.y*.5f,fallback);
            foreach(var renderer in model.GetComponentsInChildren<Renderer>())
                if(renderer.enabled && !renderer.forceRenderingOff)
                    Include(renderer.localBounds,origin.worldToLocalMatrix*renderer.transform.localToWorldMatrix);
            floor=bounds.min.y;
            {
                foreach(var collider in model.GetComponentsInChildren<Collider>())
                {
                    if(!collider.enabled||collider.isTrigger) continue;
                    var toOrigin=origin.worldToLocalMatrix*collider.transform.localToWorldMatrix;
                    if(collider is BoxCollider box) Include(new Bounds(box.center,box.size),toOrigin);
                    else if(collider is SphereCollider sphere)
                        Include(new Bounds(sphere.center,Vector3.one*(sphere.radius*2f)),toOrigin);
                    else if(collider is CapsuleCollider capsule)
                    {
                        var size=Vector3.one*(capsule.radius*2f);
                        size[capsule.direction]=Mathf.Max(size[capsule.direction],capsule.height);
                        Include(new Bounds(capsule.center,size),toOrigin);
                    }
                    else if(collider is MeshCollider mesh&&mesh.sharedMesh!=null)
                        Include(mesh.sharedMesh.bounds,toOrigin);
                }
            }
            return bounds;

            void Include(Bounds source,Matrix4x4 matrix)
            {
                for(int i=0;i<8;i++)
                {
                    Vector3 signs=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    Vector3 point=matrix.MultiplyPoint3x4(source.center+Vector3.Scale(source.extents,signs));
                    if(found) bounds.Encapsulate(point);
                    else { bounds=new Bounds(point,Vector3.zero); found=true; }
                }
            }
        }
        private static Material GetVariant(Map001Stage stage,Decoration spec,Material source,
            Dictionary<Material,Material> variants)
        {
            if(!spec.applyLightColorsToCustomMaterials) return source;
            if(variants.TryGetValue(source,out var cached)) return cached;

            var variant=stage.Surface(spec.colorInDark,spec.colorInLight);
            string property=source.HasProperty("_BaseMap")?"_BaseMap":source.HasProperty("_MainTex")?"_MainTex":null;
            if(property!=null&&variant.HasProperty("_BaseMap"))
            {
                variant.SetTexture("_BaseMap",source.GetTexture(property));
                variant.SetTextureScale("_BaseMap",source.GetTextureScale(property));
                variant.SetTextureOffset("_BaseMap",source.GetTextureOffset(property));
            }
            variants.Add(source,variant);
            return variant;
        }
    }
}
