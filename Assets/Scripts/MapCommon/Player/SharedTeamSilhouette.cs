using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Player
{
    [DisallowMultipleComponent]
    public class SharedTeamSilhouette : MonoBehaviour
    {
        private readonly List<(Renderer source,Renderer overlay)> meshes=new List<(Renderer,Renderer)>();

        internal void Build(Material white)
        {
            foreach(var source in GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh=source is SkinnedMeshRenderer skin?skin.sharedMesh:
                    source is MeshRenderer?source.GetComponent<MeshFilter>()?.sharedMesh:null;
                if(mesh==null||mesh.subMeshCount<1) continue;
                var mirror=new GameObject("Bóng trắng bản đồ");
                mirror.layer=source.gameObject.layer;
                mirror.transform.SetParent(source.transform,false);
                Renderer overlay;
                if(source is SkinnedMeshRenderer skinned)
                {
                    var animated=mirror.AddComponent<SkinnedMeshRenderer>();
                    animated.sharedMesh=mesh;
                    animated.bones=skinned.bones;
                    animated.rootBone=skinned.rootBone;
                    animated.localBounds=skinned.localBounds;
                    animated.updateWhenOffscreen=true;
                    overlay=animated;
                }
                else
                {
                    mirror.AddComponent<MeshFilter>().sharedMesh=mesh;
                    overlay=mirror.AddComponent<MeshRenderer>();
                }
                var materials=new Material[mesh.subMeshCount];
                for(int i=0;i<materials.Length;i++) materials[i]=white;
                overlay.sharedMaterials=materials;
                overlay.shadowCastingMode=ShadowCastingMode.Off;
                overlay.receiveShadows=false;
                overlay.enabled=false;
                meshes.Add((source,overlay));
            }
        }

        private MaterialPropertyBlock tint;

        internal void SetVisible(bool visible, Color color)
        {
            tint ??= new MaterialPropertyBlock();
            tint.SetColor("_Color",color);
            foreach(var mesh in meshes)
            {
                if(visible) mesh.overlay.SetPropertyBlock(tint);
                mesh.overlay.enabled=visible&&mesh.source.enabled&&!mesh.source.forceRenderingOff&&mesh.source.gameObject.activeInHierarchy;
                if(mesh.overlay.enabled&&mesh.source is SkinnedMeshRenderer source&&mesh.overlay is SkinnedMeshRenderer overlay)
                    for(int i=0;i<source.sharedMesh.blendShapeCount;i++)
                        overlay.SetBlendShapeWeight(i,source.GetBlendShapeWeight(i));
            }
        }
    }
}
