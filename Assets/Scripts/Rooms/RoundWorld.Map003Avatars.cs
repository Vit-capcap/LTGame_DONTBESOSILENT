using System.Linq;
using PressurePump.Player;
using UnityEngine;

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld
    {
        private GameObject BuildMap003Avatar(RoomMember member)
        {
            var characters = map3.CharacterSettings;
            var character = characters != null ? characters.Find(member.outfit) : null;
            if (character == null || character.prefab == null) return null;
            var root=new GameObject(member.name??"Người chơi Map003");
            root.SetActive(false);
            root.transform.SetParent(transform,false);
            root.transform.position=RoomFlow.Vec(member.p);
            var model=Instantiate(character.prefab,root.transform,false);
            model.transform.localScale*=Mathf.Max(.01f,character.scale);
            model.transform.localPosition+=character.offset;
            model.transform.localRotation*=Quaternion.Euler(0,character.yawOffset,0);
            foreach(var component in model.GetComponentsInChildren<MonoBehaviour>(true)) component.enabled=false;
            foreach(var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
            foreach(var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled=false;
            foreach(var light in model.GetComponentsInChildren<Light>(true)) light.enabled=false;
            foreach(var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
            foreach(var rigidbody in model.GetComponentsInChildren<Rigidbody>(true))
            {
                rigidbody.isKinematic=true;
                rigidbody.detectCollisions=false;
            }
            foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                if(renderer.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;

            var animator = model.GetComponentInChildren<Animator>(true);
            var modelAnimation = model.GetComponentInChildren<WorkerAnimations>(true);
            var fallbackPrefab = content != null ? content.avatarPrefab : null;
            var fallbackAnimation = fallbackPrefab != null
                ? fallbackPrefab.GetComponentInChildren<WorkerAnimations>(true)
                : null;
            var modelClips = modelAnimation != null ? modelAnimation.Clips : System.Array.Empty<WorkerAnimations.Motion>();
            var fallbackClips = fallbackAnimation != null ? fallbackAnimation.Clips : System.Array.Empty<WorkerAnimations.Motion>();
            var clips = characters.Clips(character.id, modelClips.Concat(fallbackClips).ToArray());

            var animation = root.AddComponent<WorkerAnimations>();
            animation.Configure(animator, model.transform, clips);
            animation.SetCharacter(character.id);
            root.SetActive(true);
            return root;
        }
    }
}
