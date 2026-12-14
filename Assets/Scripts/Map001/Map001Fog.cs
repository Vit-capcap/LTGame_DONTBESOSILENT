using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static PressurePump.MapOne.Map001Stage;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001Fog : MonoBehaviour
    {
        [Header("Sương nền theo khoảng cách")]
        [Tooltip("Bật khi xem trước. Khi vào trận, sương luôn bật.")]
        public bool fogEnabled=true;
        public Color fogColor=new Color(.075f,.105f,.13f);
        [Range(0,.08f)] public float fogDensity=.021f;
        [Header("Ba lớp sương trôi")]
        public bool whiteClouds=true;
        public bool animateInEditMode=true;
        public int cloudSeed=7641;

        [Serializable]
        public sealed class Layer
        {
            public bool enabled=true;
            [Range(0,160)] public int count;
            public Color colorInDark;
            public Color colorInLight;
            [Range(0,1)] public float opacity;
            [Min(.5f)] public float minSize,maxSize;
            [Min(0)] public float minHeight,maxHeight;
            [Min(0)] public float fadeInStart;
            [Min(0)] public float fadeOutEnd;
            [Range(0,10)] public float driftSpeed;
            [Range(0,1)] public float softness=.68f;

            public Layer(int count,Color dark,Color lit,float opacity,Vector2 size,Vector2 height,
                Vector2 visibility,float speed)
            {
                this.count=count; colorInDark=dark; colorInLight=lit; this.opacity=opacity;
                minSize=size.x; maxSize=size.y; minHeight=height.x; maxHeight=height.y;
                fadeInStart=visibility.x; fadeOutEnd=visibility.y; driftSpeed=speed;
            }
        }

        [Tooltip("Vệt trắng thấp trôi trên mặt nước.")]
        public Layer nearLayer=new Layer(48,new Color(.53f,.65f,.69f),new Color(.91f,.99f,1f),.38f,
            new Vector2(12,30),new Vector2(.65f,2.3f),new Vector2(0,78),1.35f);
        [Tooltip("Mảng sương trung tầng chạy quanh cột và các khối.")]
        public Layer middleLayer=new Layer(42,new Color(.25f,.40f,.44f),new Color(.68f,.88f,.86f),.32f,
            new Vector2(24,52),new Vector2(2.5f,6.4f),new Vector2(14,146),.82f);
        [Tooltip("Lớp sương rộng, mềm ở nền xa.")]
        public Layer farLayer=new Layer(26,new Color(.17f,.23f,.33f),new Color(.46f,.63f,.72f),.22f,
            new Vector2(46,84),new Vector2(6.5f,16),new Vector2(54,228),.47f);

        public bool FogOn { get; private set; }
        private bool preview,captured,previousFog;
        private FogMode previousMode;
        private Color previousColor;
        private float previousDensity;
        private Map001Stage stage;
        private Transform cloudRoot;
        private Mesh mesh;
        private readonly List<Cloud> clouds=new List<Cloud>();

        private sealed class Cloud
        {
            public Transform transform;
            public Layer layer;
            public System.Random random;
            public Vector3 origin,target;
            public float elapsed,duration,speedFactor;
        }

        internal void Build(Map001Stage owner,Transform parent,bool editing)
        {
            stage=owner; preview=editing;
            if(!preview)
            {
                captured=true;
                previousFog=RenderSettings.fog; previousColor=RenderSettings.fogColor;
                previousMode=RenderSettings.fogMode; previousDensity=RenderSettings.fogDensity;
            }
            if(whiteClouds) BuildClouds(parent);
            SetFog(!preview||fogEnabled);
        }

        private void BuildClouds(Transform parent)
        {
            var shader=Resources.Load<Shader>("Map001Mist");
            if(shader==null) return;
            cloudRoot=Group(parent,"Sương mù · ba lớp");
            mesh=new Mesh{name="Mảng sương hướng camera",hideFlags=HideFlags.DontSave};
            mesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0),new Vector3(.5f,-.5f,0)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            mesh.triangles=new[]{0,1,2,0,2,3};
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*2);
            BuildLayer(shader,nearLayer,"01 · Sương thấp",0);
            BuildLayer(shader,middleLayer,"02 · Sương giữa",1);
            BuildLayer(shader,farLayer,"03 · Sương xa",2);
        }

        private void BuildLayer(Shader shader,Layer layer,string label,int index)
        {
            if(layer==null||!layer.enabled||layer.count<=0) return;
            var group=Group(cloudRoot,label);
            var random=new System.Random(unchecked(cloudSeed+index*1709));
            var material=new Material(shader){name=label,hideFlags=HideFlags.DontSave};
            material.SetColor("_MapColor",layer.colorInDark);
            material.SetColor("_CloudLitColor",layer.colorInLight);
            float start=Mathf.Max(0,layer.fadeInStart);
            float end=Mathf.Max(start+4,layer.fadeOutEnd);
            float fadeIn=Mathf.Min((end-start)*.4f,5+index*11);
            float fadeOut=Mathf.Min((end-start)*.38f,30+index*12);
            material.SetVector("_CloudRange",new Vector4(start,start+fadeIn,end-fadeOut,end));
            material.SetVector("_CloudShape",new Vector4(layer.opacity,layer.softness,index+1,
                .35f+layer.driftSpeed*.19f));
            material.SetFloat("_Preview",preview?1:0);
            stage.TrackMaterial(material);
            float border=stage.worldSize*.46f;
            var properties=new MaterialPropertyBlock();

            for(int i=0;i<layer.count;i++)
            {
                int id=random.Next();
                var cloud=new Cloud{layer=layer,random=new System.Random(id)};
                cloud.speedFactor=Next(cloud.random,.72f,1.34f);
                cloud.transform=Group(group,$"Cụm {i+1:000}");
                float size=Next(cloud.random,layer.minSize,Mathf.Max(layer.minSize,layer.maxSize));
                cloud.transform.localScale=new Vector3(size,size*Next(cloud.random,.40f,.64f),size);
                cloud.transform.localPosition=new Vector3(Next(cloud.random,-border,border),
                    Height(cloud),Next(cloud.random,-border,border));
                cloud.transform.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=cloud.transform.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                properties.SetFloat("_CloudSeed",Next(cloud.random,0,160));
                renderer.SetPropertyBlock(properties);
                PickDestination(cloud);
                clouds.Add(cloud);
            }
        }

        private float Height(Cloud cloud)
        {
            float floor=stage.WaterLevel+.15f;
            float limit=Mathf.Max(floor,stage.wallHeight-.8f);
            return Mathf.Clamp(Next(cloud.random,cloud.layer.minHeight,
                Mathf.Max(cloud.layer.minHeight,cloud.layer.maxHeight)),floor,limit);
        }

        private void PickDestination(Cloud cloud)
        {
            Vector3 current=cloud.transform.localPosition;
            float angle=Next(cloud.random,0,Mathf.PI*2);
            float distance=Next(cloud.random,10,44);
            float border=stage.worldSize*.46f;
            cloud.origin=current;
            cloud.target=new Vector3(Mathf.Clamp(current.x+Mathf.Cos(angle)*distance,-border,border),
                Height(cloud),Mathf.Clamp(current.z+Mathf.Sin(angle)*distance,-border,border));
            cloud.elapsed=0;
            cloud.duration=Mathf.Max(1,Vector3.Distance(current,cloud.target)/
                Mathf.Max(.02f,cloud.layer.driftSpeed*cloud.speedFactor));
        }

        private static float Next(System.Random random,float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        private void Update()=>MoveClouds(Time.deltaTime);
        public bool PreviewTick(float delta)=>preview&&animateInEditMode&&MoveClouds(delta);

        private bool MoveClouds(float delta)
        {
            if(!FogOn) return false;
            bool moved=false;
            foreach(var cloud in clouds)
            {
                if(cloud.transform==null||cloud.layer.driftSpeed<=0) continue;
                cloud.elapsed+=delta;
                float t=Mathf.Clamp01(cloud.elapsed/cloud.duration);
                cloud.transform.localPosition=Vector3.LerpUnclamped(cloud.origin,cloud.target,t*t*(3-2*t));
                if(t>=1) PickDestination(cloud);
                moved=true;
            }
            return moved;
        }

        public void SetFog(bool on)
        {
            FogOn=on;
            if(cloudRoot!=null) cloudRoot.gameObject.SetActive(on);
            if(captured)
            {
                RenderSettings.fog=on; RenderSettings.fogMode=FogMode.ExponentialSquared;
                RenderSettings.fogColor=fogColor; RenderSettings.fogDensity=fogDensity;
            }
            if(stage!=null)
                foreach(var material in stage.Materials) ApplyFog(material);
        }

        internal void ApplyFog(Material material)
        {
            if(!material.HasProperty("_MapFogDensity")) return;
            material.SetColor("_MapFogColor",fogColor);
            material.SetFloat("_MapFogDensity",captured&&FogOn?fogDensity:0);
        }

        internal void Clear()
        {
            if(captured&&stage!=null&&SceneManager.GetActiveScene()==stage.gameObject.scene)
            {
                RenderSettings.fog=previousFog; RenderSettings.fogMode=previousMode;
                RenderSettings.fogColor=previousColor; RenderSettings.fogDensity=previousDensity;
            }
            captured=false; stage=null; cloudRoot=null; clouds.Clear();
            DestroyGenerated(mesh); mesh=null;
        }
    }
}
