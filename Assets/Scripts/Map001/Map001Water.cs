using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static PressurePump.MapOne.Map001Stage;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001Water : MonoBehaviour
    {
        [Header("Nước ngập toàn sàn")]
        public bool waterEnabled=true;
        [Min(.04f)] public float waterDepth=.7f;
        public Color waterColor=new Color(.035f,.12f,.18f,.70f);
        public Color waterLitColor=new Color(.19f,.57f,.60f,.63f);
        [Range(0,.35f)] public float waveHeight=.085f;
        [Range(0,5)] public float waveSpeed=.83f;
        [Range(.04f,2)] public float waveScale=.45f;
        [Range(0,1)] public float caustics=.38f;
        [Range(.4f,5)] public float rippleSpeed=2.8f;
        [Range(.3f,5)] public float rippleLifetime=2.7f;
        public Material waterMaterial;
        public AudioClip splashClip;
        [Range(0,1)] public float splashVolume=.22f;

        private Map001Stage stage;
        private Transform root;
        private Material water;
        private Mesh waterMesh;
        private AudioSource splashAudio;
        private AudioClip generatedSplash;
        private readonly Vector4[] rippleBuffer=new Vector4[16];
        private readonly float[] rippleTimes=new float[16];
        private float nextRipple;
        private int rippleIndex;

        internal void Build(Map001Stage owner,Transform parent,bool preview)
        {
            if(!waterEnabled) return;
            stage=owner; root=parent;
            BuildWater();
            if(!preview&&splashVolume>0) BuildSplashAudio();
        }
        internal void Clear()
        {
            DestroyGenerated(waterMesh); waterMesh=null;
            DestroyGenerated(generatedSplash); generatedSplash=null;
            splashAudio=null; water=null; nextRipple=0; rippleIndex=0;
        }

        private void BuildWater()
        {
            var shader=Resources.Load<Shader>("Map001Water");
            if(waterMaterial==null&&shader==null) return;
            water=waterMaterial!=null?new Material(waterMaterial):new Material(shader);
            water.name="Map001 · Nước ngập toàn sàn"; water.hideFlags=HideFlags.DontSave;
            var surface=Group(root,"Mặt nước liên tục");
            surface.localPosition=Vector3.up*waterDepth;
            int size=Mathf.Clamp(Mathf.CeilToInt(stage.worldSize/2.5f),40,256);
            waterMesh=MakePlane(size,stage.worldSize,stage.ExitDryArea);
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh=waterMesh;
            surface.gameObject.AddComponent<MeshRenderer>().sharedMaterial=water;
            stage.TrackMaterial(water);
            if(water.HasProperty("_MapColor"))
            {
                water.SetColor("_MapColor",waterColor);
                water.SetColor("_MapLitColor",waterLitColor);
                water.SetVector("_WaterMotion",new Vector4(waveHeight,waveSpeed,waveScale,caustics));
                water.SetVector("_RippleMotion",new Vector4(rippleSpeed,rippleLifetime,0,0));
                for(int i=0;i<rippleBuffer.Length;i++) { rippleTimes[i]=-1000; rippleBuffer[i].w=-1000; }
                water.SetVectorArray("_Ripples",rippleBuffer);
            }
        }

        private void BuildSplashAudio()
        {
            splashAudio=Map001Stage.Group(root,"Âm thanh bước nước").gameObject.AddComponent<AudioSource>();
            splashAudio.playOnAwake=false; splashAudio.spatialBlend=.84f;
            splashAudio.minDistance=1.5f; splashAudio.maxDistance=22;
            if(splashClip!=null) return;
            const int rate=22050, samples=4100;
            var data=new float[samples];
            var random=new System.Random(48293);
            float smooth=0;
            for(int i=0;i<samples;i++)
            {
                float t=i/(float)rate;
                float sample=(float)random.NextDouble()*2-1;
                smooth=Mathf.Lerp(smooth,sample,.13f);
                float attack=Mathf.Min(1,i/95f);
                float tail=Mathf.Exp(-t*32)*(1f-i/(float)samples);
                data[i]=(smooth*.72f+(sample-smooth)*.16f+Mathf.Sin(t*630)*.08f)*attack*tail;
            }
            generatedSplash=AudioClip.Create("Bước nước Map001",samples,1,rate,false);
            generatedSplash.hideFlags=HideFlags.DontSave;
            generatedSplash.SetData(data,0);
        }

        private static Mesh MakePlane(int count,float width,Rect dry)
        {
            var x=Coordinates(dry.xMin,dry.xMax);
            var z=Coordinates(dry.yMin,dry.yMax);
            int stride=x.Length;
            var vertices=new Vector3[stride*z.Length];
            var indices=new List<int>((stride-1)*(z.Length-1)*6);
            for(int r=0;r<z.Length;r++) for(int c=0;c<stride;c++)
                vertices[r*stride+c]=new Vector3(x[c],0,z[r]);
            for(int r=0;r<z.Length-1;r++) for(int c=0;c<stride-1;c++)
            {
                if(dry.Contains(new Vector2((x[c]+x[c+1])*.5f,(z[r]+z[r+1])*.5f))) continue;
                int n=r*stride+c;
                indices.Add(n); indices.Add(n+stride); indices.Add(n+1);
                indices.Add(n+1); indices.Add(n+stride); indices.Add(n+stride+1);
            }
            var mesh=new Mesh{name="Lưới nước có vùng khô",indexFormat=IndexFormat.UInt32,hideFlags=HideFlags.DontSave};
            mesh.vertices=vertices; mesh.SetTriangles(indices,0); mesh.RecalculateNormals();
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(width,3,width));
            return mesh;

            float[] Coordinates(float edgeA,float edgeB)
            {
                float half=width*.5f;
                var result=new SortedSet<float>{Mathf.Clamp(edgeA,-half,half),Mathf.Clamp(edgeB,-half,half)};
                for(int i=0;i<=count;i++) result.Add((i/(float)count-.5f)*width);
                return result.ToArray();
            }
        }

        internal void Ripple(Vector3 p,float strength,bool playSound=true)
        {
            if(Time.time<nextRipple) return;
            nextRipple=Time.time+.095f;
            if(playSound&&splashAudio!=null)
            {
                splashAudio.transform.position=p;
                splashAudio.pitch=Mathf.Lerp(1.12f,.79f,strength);
                splashAudio.PlayOneShot(splashClip!=null?splashClip:generatedSplash,splashVolume*strength);
            }
            if(water==null||!water.HasProperty("_WaveAlive")) return;
            rippleBuffer[rippleIndex]=new Vector4(p.x,p.z,Mathf.Clamp01(strength),Time.time);
            rippleTimes[rippleIndex]=Time.time;
            rippleIndex=(rippleIndex+1)%rippleBuffer.Length;
            water.SetVectorArray("_Ripples",rippleBuffer);
        }
        private void Update()
        {
            if(water==null||!water.HasProperty("_WaveAlive")) return;
            float now=Time.time;
            water.SetFloat("_MapFxTime",now);
            water.SetFloat("_WaveAlive",rippleTimes.Any(t=>now-t<rippleLifetime)?1:0);
        }
    }
}
