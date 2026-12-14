using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class Map003
{
    [SerializeField, HideInInspector] private bool showLightBeams = true;
    [SerializeField, HideInInspector] private float beamOpacity = .13f;
    [SerializeField, HideInInspector] private float beamViewDistance = 44f;
    [SerializeField, HideInInspector] private int maxVisibleBeams = 9;
    private readonly Dictionary<Light,MeshRenderer> beams = new Dictionary<Light,MeshRenderer>();
    private Material beamMaterial;
    private Mesh beamMesh;
    private float nextBeamRefresh;

    private void UpdateLampBeams(Camera camera)
    {
        if(generatedRoot==null || circuitLights==null) return;
        if(Application.isPlaying && Time.unscaledTime<nextBeamRefresh) return;
        nextBeamRefresh=Time.unscaledTime+.24f;
        foreach(var beam in beams.Values)
            if(beam!=null) beam.enabled=false;

        if(!LightingSettings.showLightBeams || LightingSettings.beamOpacity<=0 || LightingSettings.maxVisibleBeams<=0) return;
        if(beamMaterial==null)
        {
            var shader=Resources.Load<Shader>("Map003/Map003LampBeam");
            if(shader==null) return;
            beamMaterial=new Material(shader){hideFlags=HideFlags.DontSave};
            beamMesh=CreateBeamMesh();
        }

        var lamps=circuitLights.Concat(emergencyLights??System.Array.Empty<Light>())
            .Where(lamp=>lamp!=null && lamp.isActiveAndEnabled && lamp.intensity>0);
        if(camera!=null)
        {
            var eye=camera.transform.position;
            lamps=lamps.Where(lamp=>(lamp.transform.position-eye).sqrMagnitude<=LightingSettings.beamViewDistance*LightingSettings.beamViewDistance)
                .OrderBy(lamp=>(lamp.transform.position-eye).sqrMagnitude).Take(LightingSettings.maxVisibleBeams);
        }
        var block=new MaterialPropertyBlock();
        foreach(var lamp in lamps)
        {
            if(!beams.TryGetValue(lamp,out var beam) || beam==null)
            {
                var existing=lamp.transform.Find("Chùm sáng");
                var shaft=existing!=null?existing.gameObject:
                    new GameObject("Chùm sáng",typeof(MeshFilter),typeof(MeshRenderer));
                shaft.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
                shaft.transform.SetParent(lamp.transform,false);
                shaft.GetComponent<MeshFilter>().sharedMesh=beamMesh;
                beam=shaft.GetComponent<MeshRenderer>();
                beam.sharedMaterial=beamMaterial;
                beam.shadowCastingMode=ShadowCastingMode.Off;
                beam.receiveShadows=false;
                beams[lamp]=beam;
            }
            float length = Mathf.Min(lamp.range, LightingSettings.lampHeight - .18f);
            if (Physics.Raycast(lamp.transform.position, lamp.transform.forward, out var floor, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                length = Mathf.Max(.25f, floor.distance - .03f);
            float width = Mathf.Tan(lamp.spotAngle * .5f * Mathf.Deg2Rad) * length;
            beam.transform.localScale=new Vector3(width,width,length);
            Color tint=lamp.color;
            float cameraFade = camera == null ? 1f : 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(LightingSettings.beamViewDistance * .72f, LightingSettings.beamViewDistance,
                    Vector3.Distance(camera.transform.position, lamp.transform.position)));
            tint.a = LightingSettings.beamOpacity * Mathf.Clamp01(lamp.intensity / 5f) * cameraFade;
            block.SetColor("_BeamColor",tint);
            beam.SetPropertyBlock(block);
            beam.enabled=true;
        }
    }

    private static Mesh CreateBeamMesh()
    {
        const int sides = 20;
        var points=new Vector3[(sides+1)*2];
        var uv=new Vector2[points.Length];
        var faces=new int[sides*6];
        for(int i=0;i<=sides;i++)
        {
            float fraction=i/(float)sides;
            float angle=fraction*2f*Mathf.PI;
            float x=Mathf.Cos(angle), y=Mathf.Sin(angle);
            int j=i*2;
            points[j]=new Vector3(x*.04f,y*.04f,.02f);
            points[j+1]=new Vector3(x,y,1f);
            uv[j]=new Vector2(fraction,0f);
            uv[j+1]=new Vector2(fraction,1f);
            if(i==sides) continue;
            int t=i*6;
            faces[t]=j; faces[t+1]=j+1; faces[t+2]=j+2;
            faces[t+3]=j+1; faces[t+4]=j+3; faces[t+5]=j+2;
        }

        var mesh=new Mesh{name="Map003 Lamp Cone",hideFlags=HideFlags.DontSave,
            vertices=points,uv=uv,triangles=faces};
        mesh.RecalculateNormals();
        return mesh;
    }

    private void ReleaseLampBeams()
    {
        foreach(var beam in beams.Values) DestroyBeamObject(beam!=null?beam.gameObject:null);
        beams.Clear();
        DestroyBeamObject(beamMesh);
        DestroyBeamObject(beamMaterial);
    }

    private static void DestroyBeamObject(Object value)
    {
        if(value==null) return;
        if(value is GameObject go) go.SetActive(false);
        if(Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
