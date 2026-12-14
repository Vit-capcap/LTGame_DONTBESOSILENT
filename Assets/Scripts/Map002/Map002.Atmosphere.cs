using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public partial class Map002
{
    [Header("Chùm sáng trần Map002")]
    [SerializeField] private bool showLightBeams = true;
    [SerializeField, Range(0,1)] private float beamOpacity = .15f;
    [SerializeField, Min(6f)] private float beamViewDistance = 44;
    [SerializeField, Range(0,16)] private int maxVisibleBeams = 9;

    private readonly Dictionary<Light,MeshRenderer> beamRenderers = new Dictionary<Light,MeshRenderer>();
    private readonly HashSet<Light> selectedBeams = new HashSet<Light>();
    private Material beamMaterial;
    private Mesh beamMesh;
    private float nextBeamSelection;

    private void UpdateLightBeams()
    {
        if(Time.unscaledTime<nextBeamSelection||lamps==null||playerSpawn==null) return;
        nextBeamSelection=Time.unscaledTime+.24f;
        selectedBeams.Clear();
        if(showLightBeams&&beamOpacity>0&&maxVisibleBeams>0)
        {
            if(beamMaterial==null)
            {
                var shader=Resources.Load<Shader>("Map002LampBeam");
                if(shader==null) return;
                beamMaterial=new Material(shader){hideFlags=HideFlags.DontSave};
                beamMesh=MakeBeamMesh();
            }

            Color tint=WarmLight;
            tint.a=beamOpacity;
            beamMaterial.SetColor("_BeamColor",tint);
            Vector3 eye=LightingCenter();
            float limit=beamViewDistance*beamViewDistance;
            foreach(var lamp in lamps.Where(light=>light!=null&&light.isActiveAndEnabled&&
                (light.transform.position-eye).sqrMagnitude<=limit)
                .OrderBy(light=>(light.transform.position-eye).sqrMagnitude).Take(maxVisibleBeams))
            {
                selectedBeams.Add(lamp);
                if(!beamRenderers.ContainsKey(lamp)) beamRenderers.Add(lamp,BuildBeam(lamp));
            }
        }

        foreach(var entry in beamRenderers)
            entry.Value.enabled=selectedBeams.Contains(entry.Key)&&entry.Key.isActiveAndEnabled;
    }

    private MeshRenderer BuildBeam(Light lamp)
    {
        var shaft=new GameObject("Chùm sáng mềm");
        shaft.transform.SetParent(lamp.transform,false);
        float length=Mathf.Max(.1f,Mathf.Min(lamp.range,ceilingHeight-.35f));
        float spread=Mathf.Tan(lamp.spotAngle*.5f*Mathf.Deg2Rad)*length*.48f;
        shaft.transform.localScale=new Vector3(spread,spread,length);
        shaft.AddComponent<MeshFilter>().sharedMesh=beamMesh;
        var renderer=shaft.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=beamMaterial;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        return renderer;
    }

    private static Mesh MakeBeamMesh()
    {
        const int segments=24;
        var points=new Vector3[(segments+1)*2];
        var uv=new Vector2[points.Length];
        var triangles=new int[segments*6];
        for(int i=0;i<=segments;i++)
        {
            float fraction=i/(float)segments;
            Vector2 p=new Vector2(Mathf.Cos(fraction*2*Mathf.PI),Mathf.Sin(fraction*2*Mathf.PI));
            int j=i*2;
            points[j]=new Vector3(p.x*.045f,p.y*.045f,.015f);
            points[j+1]=new Vector3(p.x,p.y,1);
            uv[j]=new Vector2(fraction,0);
            uv[j+1]=new Vector2(fraction,1);
            if(i==segments) continue;
            int t=i*6;
            triangles[t]=j; triangles[t+1]=j+1; triangles[t+2]=j+2;
            triangles[t+3]=j+1; triangles[t+4]=j+3; triangles[t+5]=j+2;
        }
        var mesh=new Mesh{name="Cone đèn Map002",hideFlags=HideFlags.DontSave,vertices=points,uv=uv,triangles=triangles};
        mesh.RecalculateNormals();
        return mesh;
    }

    private void ReleaseLightBeams()
    {
        if(beamMesh!=null) Destroy(beamMesh);
        if(beamMaterial!=null) Destroy(beamMaterial);
    }
}
