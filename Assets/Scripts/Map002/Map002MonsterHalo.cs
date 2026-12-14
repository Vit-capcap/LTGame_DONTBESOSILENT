using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.MapTwo
{
    public sealed class Map002MonsterHalo : MonoBehaviour
    {
        [Serializable]
        public sealed class Settings
        {
            public bool enabled = true;
            public Color color = new Color(1f,.08f,.045f);
            [Min(.15f)] public float radius = 5;
            [Range(0,1)] public float floorOpacity = .7f;
            [Min(0)] public float lightIntensity = 3;
            [Min(.1f)] public float lightHeight = 1.2f;
            public bool castShadows;
        }

        private Material material;
        private Mesh geometry;

        internal static void Attach(Transform actor,Settings settings)
        {
            if(settings==null||!settings.enabled) return;
            var root=new GameObject("Ánh sáng nhận diện đỏ");
            root.transform.SetParent(actor,false);
            var halo=root.AddComponent<Map002MonsterHalo>();
            float radius=Mathf.Max(.15f,settings.radius);
            if(settings.lightIntensity>0)
            {
                var lamp=new GameObject("Đèn đỏ xung quanh",typeof(Light));
                lamp.transform.SetParent(root.transform,false);
                lamp.transform.localPosition=Vector3.up*settings.lightHeight;
                var light=lamp.GetComponent<Light>();
                light.type=LightType.Point;
                light.color=settings.color;
                light.range=radius;
                light.intensity=settings.lightIntensity;
                light.shadows=settings.castShadows?LightShadows.Hard:LightShadows.None;
            }
            halo.CreateFloorGlow(radius,settings);
        }

        private void CreateFloorGlow(float radius,Settings settings)
        {
            var shader=Resources.Load<Shader>("Map002MonsterGlow");
            if(shader==null||settings.floorOpacity<=0) return;
            geometry=new Mesh{name="Vệt sáng quái Map002",hideFlags=HideFlags.DontSave};
            const float y=.042f;
            geometry.vertices=new[]
            {
                new Vector3(-radius,y,-radius), new Vector3(-radius,y,radius),
                new Vector3(radius,y,radius), new Vector3(radius,y,-radius)
            };
            geometry.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            geometry.triangles=new[]{0,1,2,0,2,3};
            geometry.RecalculateBounds();
            material=new Material(shader){hideFlags=HideFlags.DontSave};
            material.SetColor("_GlowColor",new Color(settings.color.r,settings.color.g,settings.color.b,settings.floorOpacity));
            gameObject.AddComponent<MeshFilter>().sharedMesh=geometry;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        private void OnDestroy()
        {
            if(Application.isPlaying)
            {
                if(material!=null) Destroy(material);
                if(geometry!=null) Destroy(geometry);
            }
            else
            {
                if(material!=null) DestroyImmediate(material);
                if(geometry!=null) DestroyImmediate(geometry);
            }
        }
    }
}
