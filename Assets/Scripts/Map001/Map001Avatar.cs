using System;
using System.Linq;
using PressurePump.Hub;
using UnityEngine;
using PressurePump.Player;
using UnityEngine.Rendering;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001Avatar : MonoBehaviour
    {
        [Serializable] public sealed class MotionClip { public string action; public AnimationClip clip; }
        [Serializable] public sealed class OutfitClips { public string outfitId; public MotionClip[] clips; }
        private AnimationPlayer animationPlayer;

        internal void Build(Map001Stage stage, MainHubCharacterCatalog catalog, string id, GameObject substitute,
            OutfitClips[] outfits, MotionClip[] defaults, bool local, bool preview=false)
        {
            var entry=catalog?.Find(id);
            if(entry?.prefab==null) entry=catalog?.Find(MainHubCharacterCatalog.DefaultId);
            var source=entry?.prefab??substitute;
            if(source!=null)
            {
                var model=Instantiate(source,transform,false);
                foreach(var component in model.GetComponentsInChildren<MonoBehaviour>(true)) component.enabled=false;
                foreach(var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
                foreach(var ear in model.GetComponentsInChildren<AudioListener>(true)) ear.enabled=false;
                foreach(var light in model.GetComponentsInChildren<Light>(true)) light.enabled=false;
                foreach(var body in model.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic=true; body.detectCollisions=false; }
                foreach(var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                if(entry?.prefab!=null)
                {
                    model.transform.localScale*=Mathf.Max(.01f,entry.scale);
                    model.transform.localPosition+=entry.offset;
                    model.transform.localRotation*=Quaternion.Euler(0,entry.yawOffset,0);
                }
                var rig = model.GetComponentInChildren<Animator>(true);
                if (preview)
                {
                    if (rig != null) rig.enabled = false;
                }
                else
                {
                    var configured = Array.Find(outfits ?? Array.Empty<OutfitClips>(), row => row != null && row.outfitId == entry?.id)?.clips;
                    var imported = model.GetComponentInChildren<WorkerAnimations>(true)?.Clips ?? Array.Empty<WorkerAnimations.Motion>();
                    var bindings = (configured ?? Array.Empty<MotionClip>()).Concat(defaults ?? Array.Empty<MotionClip>())
                        .Where(row => row?.clip != null)
                        .Select(row => new AnimationPlayer.ClipBinding { action = row.action, clip = row.clip })
                        .Concat(imported.Where(row => row?.clip != null)
                            .Select(row => new AnimationPlayer.ClipBinding { action = row.id, clip = row.clip }))
                        .ToArray();
                    animationPlayer = AnimationPlayer.Attach(gameObject, rig, model.transform, bindings,
                        characterId: entry?.id ?? MainHubCharacterCatalog.DefaultId);
                }
            }
            else
            {
                var fallback = Map001Stage.Box("Mô hình dự phòng", transform, new Vector3(0, .85f, 0), new Vector3(.5f, 1.4f, .36f),
                    stage.MaterialFor(new Color(.34f, .55f, .51f)), false).transform;
                Map001Stage.Box("Đầu", fallback, new Vector3(0, .57f, 0), new Vector3(.62f, .23f, .74f),
                    stage.MaterialFor(new Color(.67f, .55f, .41f)), false);
                if (!preview) animationPlayer = AnimationPlayer.Attach(gameObject, null, fallback, characterId: MainHubCharacterCatalog.DefaultId);
            }
            if (local) animationPlayer?.MarkLocal();

            if(local)
                foreach(var renderer in GetComponentsInChildren<Renderer>(true)) renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            Drive("idle");
        }

        internal void Pose(string next) => animationPlayer?.PlayAction(next);

        internal void Drive(string next, bool gesture = false)
        {
            if (gesture) Pose(next);
            else animationPlayer?.Drive(next);
        }

        public static string ActionId(string name) => AnimationPlayer.Normalize(name);
    }
}
