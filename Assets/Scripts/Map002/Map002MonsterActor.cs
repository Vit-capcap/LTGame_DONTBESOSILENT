using System;
using System.Collections.Generic;
using UnityEngine;
using PressurePump.Rooms;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PressurePump.MapTwo
{
    public sealed class Map002MonsterActor : MonoBehaviour
    {
        internal enum Motion { Idle, Patrol, Chase, Attack, Watched }
        private MapMonsterRoster.Species spec;
        private Animator animator;
        private PlayableGraph graph;
        private AnimationPlayableOutput output;
        private AnimationClipPlayable playable;
        private AnimationClip current,idleClip,patrolClip,chaseClip,attackClip,watchedClip;
        private Transform model,handLeft,handRight;
        private GameObject prefabInstance;
        private Map002OneEyeMotion oneEyeMotion;
        private float oneEyePhase;
        private Vector3 modelAt;
        private readonly Dictionary<string,(AnimatorControllerParameterType type,int hash)> parameters=
            new Dictionary<string,(AnimatorControllerParameterType,int)>(StringComparer.OrdinalIgnoreCase);
        private Motion applied;
        private int attackShown;
        private bool frozen;
        private float attackUntil;
        internal float AttackPoseSeconds=>oneEyeMotion!=null
            ? Map002OneEyeMotion.Duration(Map002OneEyeMotion.State.Attack)/Mathf.Max(.15f,spec.animationSpeed)
            : attackClip!=null?Mathf.Max(.4f,attackClip.length/Mathf.Max(.15f,spec.animationSpeed)):.58f;

        internal static Map002MonsterActor Build(MapMonsterRoster.Species spec,Transform parent,Vector3 at,bool preview=false,bool inferClips=false,Map002MonsterHalo.Settings halo=null)
        {
            var root=new GameObject(string.IsNullOrWhiteSpace(spec.label)?"Quái vật":spec.label);
            root.SetActive(false);
            root.transform.SetParent(parent,false);
            root.transform.position=at;
            var actor=root.AddComponent<Map002MonsterActor>();
            actor.spec=spec;
            var mesh=new GameObject("Mô hình");
            actor.model=mesh.transform;
            actor.model.SetParent(root.transform,false);
            actor.model.localPosition=spec.modelOffset;
            actor.model.localRotation=Quaternion.Euler(0,spec.yawOffset,0);
            actor.model.localScale=Vector3.one*Mathf.Max(.05f,spec.scale);
            actor.modelAt=actor.model.localPosition;
            if(spec.prefab!=null)
            {
                var visual=Instantiate(spec.prefab,actor.model,false);
                actor.prefabInstance=visual;
                visual.SetActive(true);
                foreach(var script in visual.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled=false;
                foreach(var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                foreach(var rigidbody in visual.GetComponentsInChildren<Rigidbody>(true))
                { rigidbody.isKinematic=true; rigidbody.detectCollisions=false; }
                foreach(var camera in visual.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
                foreach(var source in visual.GetComponentsInChildren<AudioSource>(true)) source.enabled=false;
                foreach(var listener in visual.GetComponentsInChildren<AudioListener>(true)) listener.enabled=false;
                foreach(var renderer in visual.GetComponentsInChildren<Renderer>(true))
                {
                    if(renderer.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                }
                RoundWorld.ApplyVisual(visual,spec.materialOverride,spec.tintPrefab,spec.color);
                if(Map002OneEyeMotion.MatchesModel(spec.prefab.name))
                {
                    actor.oneEyeMotion=Map002OneEyeMotion.Bind(visual.transform);
                    if(actor.oneEyeMotion!=null)
                    {
                        foreach(var driver in visual.GetComponentsInChildren<Animator>(true)) driver.enabled=false;
                        foreach(var legacy in visual.GetComponentsInChildren<Animation>(true)) legacy.enabled=false;
                        foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            skin.updateWhenOffscreen=true;
                    }
                    else
                        Debug.LogWarning("One Eye Map002: không tìm đủ xương DEF. Nếu đã bật Optimize Game Objects, tắt để thấy xương.",visual);
                }
                actor.animator=visual.GetComponentInChildren<Animator>();
                if(actor.animator==null&&(spec.avatar!=null||spec.animatorOverride!=null||HasClips(spec)))
                    actor.animator=visual.AddComponent<Animator>();
                if(actor.animator!=null&&spec.avatar!=null) actor.animator.avatar=spec.avatar;
            }
            else
            {
                actor.Part("Thân",new Vector3(0,1.0f,0),new Vector3(.76f,1.35f,.55f),spec.color);
                actor.Part("Đầu",new Vector3(0,1.88f,.08f),new Vector3(.48f,.46f,.44f),
                    Color.Lerp(spec.color,new Color(.75f,.57f,.39f),.46f));
                actor.handLeft=actor.Part("Tay trái",new Vector3(-.48f,.88f,.08f),new Vector3(.20f,1.02f,.23f),spec.color);
                actor.handRight=actor.Part("Tay phải",new Vector3(.48f,.88f,.08f),new Vector3(.20f,1.02f,.23f),spec.color);
            }
            if(actor.animator!=null)
            {
                actor.animator.applyRootMotion=false;
                actor.animator.enabled=!preview&&actor.oneEyeMotion==null;
                actor.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                if(spec.animatorOverride!=null) actor.animator.runtimeAnimatorController=spec.animatorOverride;
            }
            Map002MonsterHalo.Attach(root.transform,halo);
            root.SetActive(true);
            if(actor.oneEyeMotion!=null) actor.oneEyeMotion.Apply(Map002OneEyeMotion.State.Idle,0);
            else if(!preview) actor.SetupAnimation(inferClips);
            return actor;
        }

        internal void PosePreview(string motion)
        {
            if(prefabInstance==null) return;
            if(oneEyeMotion!=null)
            {
                var mode=motion switch
                {
                    "walk"=>Map002OneEyeMotion.State.Walk, "run"=>Map002OneEyeMotion.State.Run,
                    "attack"=>Map002OneEyeMotion.State.Attack, _=>Map002OneEyeMotion.State.Idle
                };
                oneEyeMotion.Apply(mode,mode==Map002OneEyeMotion.State.Attack?.43f:.22f);
                return;
            }
            var clip=motion switch
            {
                "walk"=>spec.patrol, "run"=>spec.chase, "attack"=>spec.attack, _=>spec.idle
            };
            clip??=spec.idle;
            if(clip!=null) clip.SampleAnimation(animator!=null?animator.gameObject:prefabInstance,clip.length*.42f);
        }

        private Transform Part(string label,Vector3 at,Vector3 scale,Color color)
        {
            var part=RoundWorld.Fallback(PrimitiveType.Cube,color);
            part.name=label;
            part.transform.SetParent(model,false);
            part.transform.localPosition=at; part.transform.localScale=scale;
            return part.transform;
        }

        private static bool HasClips(MapMonsterRoster.Species type)=>
            type.idle!=null||type.patrol!=null||type.chase!=null||type.attack!=null||type.watched!=null;

        private void SetupAnimation(bool inferClips)
        {
            if(animator==null) return;
            idleClip=Compatible(spec.idle);
            patrolClip=Compatible(spec.patrol);
            chaseClip=Compatible(spec.chase);
            attackClip=Compatible(spec.attack);
            watchedClip=Compatible(spec.watched);
            var controller=animator.runtimeAnimatorController;
            if(inferClips&&controller!=null)
            {
                var clips=controller.animationClips;
                idleClip??=FindClip(clips,"idle","stand");
                patrolClip??=FindClip(clips,"walk","patrol");
                chaseClip??=FindClip(clips,"run","chase","sprint");
                attackClip??=FindClip(clips,"attack","bite","claw","strike","atk");
            }
            if(idleClip!=null||patrolClip!=null||chaseClip!=null||attackClip!=null||watchedClip!=null)
            {
                graph=PlayableGraph.Create("Animation quái vật");
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                output=AnimationPlayableOutput.Create(graph,"Quái vật",animator);
                graph.Play();
                Drive(Motion.Idle,0);
            }
            else if(controller!=null)
            {
                foreach(var parameter in animator.parameters) parameters[parameter.name]=(parameter.type,parameter.nameHash);
            }
        }

        private AnimationClip Compatible(AnimationClip clip)=>
            clip!=null&&!clip.legacy&&(!clip.isHumanMotion||
                animator.avatar!=null&&animator.avatar.isHuman&&animator.avatar.isValid)?clip:null;

        private AnimationClip FindClip(AnimationClip[] clips,params string[] names)
        {
            foreach(string name in names)
                foreach(var clip in clips)
                    if(Compatible(clip)!=null&&clip.name.Equals(name,StringComparison.OrdinalIgnoreCase)) return clip;
            foreach(string name in names)
                foreach(var clip in clips)
                    if(Compatible(clip)!=null&&clip.name.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0) return clip;
            return null;
        }

        internal void Drive(Motion motion,int attackVersion)
        {
            bool attackNow=motion==Motion.Attack&&attackVersion!=attackShown;
            if(attackNow)
            {
                attackShown=attackVersion;
                attackUntil=Time.time+AttackPoseSeconds;
            }
            if(motion!=Motion.Watched&&Time.time<attackUntil) motion=Motion.Attack;
            if(oneEyeMotion!=null)
            {
                applied=motion;
                return;
            }
            if(graph.IsValid()) AnimateClips(motion,attackNow);
            else if(animator!=null&&animator.runtimeAnimatorController!=null)
            {
                animator.speed=motion==Motion.Watched?0:spec.animationSpeed;
                SetFloat("Speed",motion==Motion.Chase?spec.chaseSpeed:motion==Motion.Patrol?spec.patrolSpeed:0);
                SetBool("Moving",motion==Motion.Chase||motion==Motion.Patrol);
                SetBool("Chasing",motion==Motion.Chase);
                SetBool("Watched",motion==Motion.Watched);
                if(attackNow&&parameters.TryGetValue("Attack",out var trigger)&&trigger.type==AnimatorControllerParameterType.Trigger)
                    animator.SetTrigger(trigger.hash);
            }
            else if(motion!=Motion.Watched)
            {
                float t=Time.time*spec.animationSpeed;
                float cadence=motion==Motion.Chase?10f:motion==Motion.Patrol?5f:2f;
                float swing=motion==Motion.Chase?38:motion==Motion.Patrol?19:4;
                float angle=Mathf.Sin(t*cadence)*swing;
                float stride=motion==Motion.Chase?.08f:motion==Motion.Patrol?.04f:.015f;
                float attack=Mathf.Sin(Mathf.PI*Mathf.Clamp01(1-(attackUntil-Time.time)/AttackPoseSeconds));
                model.localPosition=modelAt+Vector3.up*(Mathf.Abs(Mathf.Sin(t*cadence))*stride);
                if(motion==Motion.Attack) model.localPosition+=Vector3.forward*(.18f*attack);
                if(handLeft!=null)
                {
                    handLeft.localRotation=Quaternion.Euler(motion==Motion.Attack?-65:angle,0,0);
                    handRight.localRotation=Quaternion.Euler(motion==Motion.Attack?-61:-angle,0,0);
                }
            }
            applied=motion;
        }

        private void LateUpdate()
        {
            if(oneEyeMotion==null||applied==Motion.Watched) return;
            var mode=applied switch
            {
                Motion.Patrol=>Map002OneEyeMotion.State.Walk, Motion.Chase=>Map002OneEyeMotion.State.Run,
                Motion.Attack=>Map002OneEyeMotion.State.Attack, _=>Map002OneEyeMotion.State.Idle
            };
            if(mode==Map002OneEyeMotion.State.Attack)
            {
                oneEyeMotion.Apply(mode,1-(attackUntil-Time.time)/AttackPoseSeconds);
            }
            else
            {
                oneEyePhase=Mathf.Repeat(oneEyePhase+Time.deltaTime*Mathf.Max(.15f,spec.animationSpeed)/
                    Map002OneEyeMotion.Duration(mode),1);
                oneEyeMotion.Apply(mode,oneEyePhase);
            }
        }

        private void AnimateClips(Motion motion,bool restart)
        {
            if(motion==Motion.Watched&&watchedClip==null)
            {
                if(playable.IsValid()) playable.SetSpeed(0);
                frozen=true;
                return;
            }
            var clip=motion==Motion.Patrol?patrolClip:motion==Motion.Chase?chaseClip:
                motion==Motion.Attack?attackClip:motion==Motion.Watched?watchedClip:idleClip;
            clip=clip??idleClip??patrolClip??chaseClip;
            if(clip==null) return;
            if(clip.isHumanMotion&&(animator.avatar==null||!animator.avatar.isHuman||!animator.avatar.isValid)) return;
            if(current!=clip||restart||!playable.IsValid())
            {
                if(playable.IsValid()) graph.DestroyPlayable(playable);
                current=clip;
                playable=AnimationClipPlayable.Create(graph,clip);
                playable.SetApplyFootIK(false);
                output.SetSourcePlayable(playable);
            }
            double time=playable.GetTime();
            if(motion==Motion.Attack)
            {
                if(time>=clip.length) { playable.SetTime(clip.length); playable.SetSpeed(0); }
                else playable.SetSpeed(spec.animationSpeed);
            }
            else
            {
                if(time>=clip.length&&clip.length>0)
                    playable.SetTime(time%clip.length);
                if(frozen||motion!=applied||playable.GetSpeed()==0) playable.SetSpeed(spec.animationSpeed);
            }
            frozen=false;
        }

        private void SetFloat(string key,float value)
        {
            if(parameters.TryGetValue(key,out var parameter)&&parameter.type==AnimatorControllerParameterType.Float)
                animator.SetFloat(parameter.hash,value);
        }
        private void SetBool(string key,bool value)
        {
            if(parameters.TryGetValue(key,out var parameter)&&parameter.type==AnimatorControllerParameterType.Bool)
                animator.SetBool(parameter.hash,value);
        }
        private void OnDestroy() { if(graph.IsValid()) graph.Destroy(); }
    }
}

namespace PressurePump.MapTwo
{
    internal sealed class Map002RemoteMonsters
    {
        private readonly List<(Map002MonsterActor actor,int type)> actors=new List<(Map002MonsterActor,int)>();

        internal void Draw(RoomMonster[] frame,MapMonsterRoster.Species[] types,Transform root,bool inferClips=false,Map002MonsterHalo.Settings halo=null)
        {
            frame??=Array.Empty<RoomMonster>();
            int count=Mathf.Min(frame.Length,MapMonsterRoster.MaxMonsters);
            for(int i=0;i<count;i++)
            {
                var data=frame[i];
                if(data?.p==null) continue;
                int index=data.species;
                if(i<actors.Count&&actors[i].actor!=null&&actors[i].type!=index)
                {
                    actors[i].actor.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(actors[i].actor.gameObject);
                    actors[i]=(null,index);
                }
                while(i>=actors.Count) actors.Add((null,-1));
                Vector3 target=RoomFlow.Vec(data.p);
                if(actors[i].actor==null)
                {
                    var spec=index>=0&&index<types.Length?types[index]:null;
                    spec=spec??Array.Find(types,x=>x!=null)??MapMonsterRoster.DefaultFor("Map002");
                    actors[i]=(Map002MonsterActor.Build(spec,root,target,inferClips:inferClips,halo:halo),index);
                }
                var actor=actors[i].actor;
                var transform=actor.transform;
                actor.gameObject.SetActive(true);
                float distance=Vector3.Distance(transform.position,target);
                transform.position=Vector3.Lerp(transform.position,target,Time.deltaTime*12);
                transform.rotation=Quaternion.Euler(0,data.yaw,0);
                var motion=(Map002MonsterActor.Motion)Mathf.Clamp(data.motion,0,4);
                if(motion==Map002MonsterActor.Motion.Idle&&distance>.28f) motion=Map002MonsterActor.Motion.Patrol;
                actor.Drive(motion,data.attack);
            }
            for(int i=count;i<actors.Count;i++) if(actors[i].actor!=null) actors[i].actor.gameObject.SetActive(false);
        }

        internal void Hide()
        {
            foreach(var entry in actors) if(entry.actor!=null) entry.actor.gameObject.SetActive(false);
        }
    }
}
