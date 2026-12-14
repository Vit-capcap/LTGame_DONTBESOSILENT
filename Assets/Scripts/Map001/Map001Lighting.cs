using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static PressurePump.MapOne.Map001Stage;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001Lighting : MonoBehaviour
    {
        [Tooltip("Trạng thái đèn khi xem trước trong Editor. Trận luôn bắt đầu với đèn bật.")]
        public bool lightsAtStart=true;
        public const int LitSeconds=300;
        public const int DarkSeconds=60;
        [Range(1,12)] public int lampRows=6, lampColumns=4;
        [Min(1)] public float lampMargin=28, lampHeight=46, lampRange=108;
        [Range(10,175)] public float lampAngle=112;
        [Range(0,50)] public float lampPower=7;
        public Color lampColor=new Color(.67f,1f,.92f);
        public Color ambient=new Color(.19f,.28f,.31f);
        public Transform[] lampMarkers;
        public bool aimAtFloor=true;
        public bool showBeams=true;
        [Range(0,.4f)] public float beamOpacity=.15f;
        public bool Powered { get; private set; }
        private Map001Stage stage;
        private bool preview, captured;
        private Color previousAmbient;
        private AmbientMode previousMode;
        private Mesh beamMesh;
        private readonly List<Light> lamps=new List<Light>();
        private readonly List<Renderer> bulbs=new List<Renderer>();
        private readonly List<MeshRenderer> beams=new List<MeshRenderer>();
        private readonly MapSpotlights spotlights=new MapSpotlights();

        internal void Build(Map001Stage owner,Transform parent,bool editing)
        {
            stage=owner; preview=editing;
            if(!preview)
            {
                captured=true; previousAmbient=RenderSettings.ambientLight;
                previousMode=RenderSettings.ambientMode;
            }
            var group=Group(parent,"Đèn trần · chiếu xuống sàn");
            var frame=stage.MaterialFor(new Color(.23f,.28f,.29f));
            var bulb=stage.MaterialFor(lampColor);
            Material beamMaterial=null;
            var shader=showBeams?Resources.Load<Shader>("Map001SpotBeam"):null;
            if(shader!=null)
            {
                beamMesh=MakeBeam();
                beamMaterial=new Material(shader){hideFlags=HideFlags.DontSave};
                beamMaterial.SetColor("_BeamColor",new Color(lampColor.r,lampColor.g,lampColor.b,beamOpacity*Mathf.Clamp01(lampPower/7)));
                stage.TrackMaterial(beamMaterial);
            }
            int rows=Mathf.Clamp(lampRows,1,LightSystem.MaxSpotlights);
            int cols=Mathf.Clamp(lampColumns,1,LightSystem.MaxSpotlights/rows);
            float half=Mathf.Max(0,stage.worldSize*.5f-lampMargin);
            for(int i=0;i<rows*cols;i++)
            {
                var cell=GridAnchor(i%cols,i/cols,cols,rows,half);
                var fixture=Group(group,$"Đèn {i+1:00}");
                float height=Mathf.Clamp(lampHeight,1,stage.wallHeight-.35f);
                fixture.localPosition=new Vector3(cell.x,height,cell.y);
                fixture.localRotation=Quaternion.Euler(90,0,0);
                if(lampMarkers!=null&&i<lampMarkers.Length&&lampMarkers[i]!=null)
                    fixture.SetPositionAndRotation(lampMarkers[i].position,lampMarkers[i].rotation);
                if(aimAtFloor) fixture.rotation=Quaternion.LookRotation(-stage.transform.up,stage.transform.forward);
                Box("Máng đèn",fixture,new Vector3(0,0,-.21f),new Vector3(3.25f,1.2f,.40f),frame,false);
                bulbs.Add(Box("Bóng đèn",fixture,Vector3.zero,new Vector3(2.75f,.76f,.18f),bulb,false).GetComponent<Renderer>());
                var spot=Group(fixture,"Spot Light").gameObject.AddComponent<Light>();
                spot.transform.localPosition=Vector3.forward*.18f;
                spot.type=LightType.Spot; spot.range=lampRange; spot.spotAngle=lampAngle;
                spot.intensity=lampPower; spot.color=lampColor;
                lamps.Add(spot);
                if(beamMaterial!=null) MakeBeamVisual(spot,beamMaterial);
            }
            SetPower(!preview||lightsAtStart);
        }

        internal void ApplyRoundClock(float elapsedSeconds)
        {
            bool lit=Mathf.Max(0,elapsedSeconds)%(LitSeconds+DarkSeconds)<LitSeconds;
            if(Powered!=lit) SetPower(lit);
        }

        private void MakeBeamVisual(Light light,Material material)
        {
            var direction=light.transform.forward;
            float along=Vector3.Dot(direction,-stage.transform.up);
            float height=stage.transform.InverseTransformPoint(light.transform.position).y;
            float length=along>.01f?height/along:light.range;
            length=Mathf.Clamp(length,.1f,light.range);
            // A translucent core follows the spot. The full spread is evaluated by the surface and water shaders.
            float radius=Mathf.Tan(light.spotAngle*.5f*Mathf.Deg2Rad)*length*.44f;
            var mesh=Group(light.transform,"Vệt sáng trong sương");
            mesh.localScale=new Vector3(radius,radius,length);
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=beamMesh;
            var renderer=mesh.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material; renderer.shadowCastingMode=ShadowCastingMode.Off;
            beams.Add(renderer);
        }

        private static Mesh MakeBeam()
        {
            const int segments=24;
            var vertices=new Vector3[(segments+1)*2];
            var uv=new Vector2[vertices.Length];
            var triangles=new int[segments*6];
            for(int i=0;i<=segments;i++)
            {
                float angle=i*Mathf.PI*2/segments;
                var radial=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                vertices[i*2]=radial*.018f;
                vertices[i*2+1]=radial+Vector3.forward;
                uv[i*2]=new Vector2(i/(float)segments,0);
                uv[i*2+1]=new Vector2(i/(float)segments,1);
                if(i==segments) continue;
                int k=i*6, n=i*2;
                triangles[k]=n; triangles[k+1]=n+2; triangles[k+2]=n+1;
                triangles[k+3]=n+1; triangles[k+4]=n+2; triangles[k+5]=n+3;
            }
            var mesh=new Mesh{name="Lõi nón đèn",hideFlags=HideFlags.DontSave};
            mesh.vertices=vertices; mesh.uv=uv; mesh.triangles=triangles; mesh.RecalculateNormals();
            return mesh;
        }

        public void SetPower(bool on)
        {
            Powered=on;
            var block=new MaterialPropertyBlock();
            block.SetColor("_MapColor",on?lampColor:new Color(.09f,.13f,.16f));
            block.SetColor("_MapLitColor",on?lampColor:new Color(.09f,.13f,.16f));
            foreach(var lamp in lamps) if(lamp!=null) lamp.enabled=on;
            foreach(var bulb in bulbs) if(bulb!=null) bulb.SetPropertyBlock(block);
            foreach(var beam in beams) if(beam!=null) beam.enabled=on;
            spotlights.Update(lamps);
            if(captured)
            {
                RenderSettings.ambientMode=AmbientMode.Flat;
                RenderSettings.ambientLight=on?ambient:ambient*.28f;
            }
            if(stage!=null)
                foreach(var material in stage.Materials) ApplyLight(material);
        }

        internal void ApplyLight(Material material)
        {
            if(material.HasProperty("_MapSpotCount")) spotlights.WriteTo(material);
            if(material.HasProperty("_MapLampMix")) material.SetFloat("_MapLampMix",Mathf.Clamp(lampPower/7,0,2));
            if(material.HasProperty("_MapDarkMix")) material.SetFloat("_MapDarkMix",stage==null||preview?1:Powered?.72f:.43f);
        }

        internal void SetTorch(Light torch)
        {
            bool on=torch!=null&&torch.isActiveAndEnabled;
            var at=on?torch.transform.position:Vector3.zero;
            var dir=on?torch.transform.forward:Vector3.forward;
            Shader.SetGlobalVector("_MapTorchPos",new Vector4(at.x,at.y,at.z,on?torch.range:0));
            Shader.SetGlobalVector("_MapTorchDir",new Vector4(dir.x,dir.y,dir.z,
                on?Mathf.Cos(torch.spotAngle*.5f*Mathf.Deg2Rad):1));
        }

        internal void Clear()
        {
            if(captured)
            {
                SetTorch(null);
                if(stage!=null&&SceneManager.GetActiveScene()==stage.gameObject.scene)
                {
                    RenderSettings.ambientMode=previousMode;
                    RenderSettings.ambientLight=previousAmbient;
                }
            }
            captured=false; stage=null;
            lamps.Clear(); bulbs.Clear(); beams.Clear(); spotlights.Update(lamps);
            DestroyGenerated(beamMesh); beamMesh=null;
        }

        private void OnDrawGizmosSelected()
        {
            if(stage==null) return;
            Gizmos.color=new Color(.68f,1f,.91f,.78f);
            var floor=new Plane(stage.transform.up,stage.transform.position);
            foreach(var light in lamps)
            {
                if(light==null) continue;
                var ray=new Ray(light.transform.position,light.transform.forward);
                if(!floor.Raycast(ray,out var distance)||distance>light.range) continue;
                var point=ray.GetPoint(distance);
                Gizmos.DrawLine(ray.origin,point);
                Gizmos.DrawWireSphere(point,1.8f);
            }
        }
    }
}
