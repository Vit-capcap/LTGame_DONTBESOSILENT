using System;
using System.Collections.Generic;
using UnityEngine;

namespace PressurePump.MapTwo
{
    public sealed class Map002OneEyeMotion
    {
        public enum State { Idle, Walk, Run, Attack }

        public static float Duration(State state) => state switch
        {
            State.Idle=>2, State.Walk=>1.13f, State.Run=>.73f, _=>1
        };

        public const string HipName = "DEF-spine";
        private const string ChestName = "DEF-spine.002";
        private const string HeadName = "DEF-spine.004";
        private static readonly string[] RequiredBones =
        {
            HipName, ChestName, HeadName,
            "DEF-upper_arm.L","DEF-forearm.L","DEF-hand.L","DEF-thigh.L","DEF-shin.L","DEF-foot.L","DEF-toe.L",
            "DEF-upper_arm.R","DEF-forearm.R","DEF-hand.R","DEF-thigh.R","DEF-shin.R","DEF-foot.R","DEF-toe.R"
        };

        private sealed class Bone
        {
            public readonly Transform Transform;
            public readonly Quaternion Rest;
            public readonly Vector3 Forward, Right, Up;

            public Bone(Transform target,Transform model)
            {
                Transform=target;
                Rest=target.localRotation;
                Forward=target.InverseTransformDirection(model.forward);
                Right=target.InverseTransformDirection(model.right);
                Up=target.InverseTransformDirection(model.up);
            }

            public void Rotate(float pitch,float roll=0,float yaw=0) =>
                Transform.localRotation=Rest*Quaternion.AngleAxis(yaw,Up)*
                    Quaternion.AngleAxis(roll,Forward)*Quaternion.AngleAxis(pitch,Right);
        }

        private sealed class Limb
        {
            public readonly float Sign;
            public readonly Bone UpperArm, Forearm, Hand, Thigh, Shin, Foot, Toe;

            public Limb(Dictionary<string,Bone> bones,string side,float sign)
            {
                Sign=sign;
                UpperArm=bones["DEF-upper_arm"+side];
                Forearm=bones["DEF-forearm"+side];
                Hand=bones["DEF-hand"+side];
                Thigh=bones["DEF-thigh"+side];
                Shin=bones["DEF-shin"+side];
                Foot=bones["DEF-foot"+side];
                Toe=bones["DEF-toe"+side];
            }
        }

        private readonly Dictionary<string,Bone> rig;
        private readonly Transform[] transforms;
        private readonly Limb[] limbs;
        private readonly Vector3 hipRest,forward,up,right;
        public IReadOnlyList<Transform> Bones=>transforms;
        public Transform Hip=>rig[HipName].Transform;

        private Map002OneEyeMotion(Transform model,Dictionary<string,Bone> bones)
        {
            rig=bones;
            limbs=new[]{new Limb(bones,".L",1),new Limb(bones,".R",-1)};
            transforms=new Transform[RequiredBones.Length];
            for(int i=0;i<transforms.Length;i++) transforms[i]=rig[RequiredBones[i]].Transform;
            hipRest=Hip.localPosition;
            var parent=Hip.parent;
            forward=parent.InverseTransformVector(model.TransformVector(Vector3.forward));
            up=parent.InverseTransformVector(model.TransformVector(Vector3.up));
            right=parent.InverseTransformVector(model.TransformVector(Vector3.right));
        }

        public static bool MatchesModel(string name)
        {
            if(string.IsNullOrEmpty(name)) return false;
            string key=name.Replace("_","").Replace("-","").Replace(" ","");
            return key.StartsWith("OneEye",StringComparison.OrdinalIgnoreCase);
        }

        public static Map002OneEyeMotion Bind(Transform model)
        {
            var candidates=new Dictionary<string,Transform>(StringComparer.Ordinal);
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            // Target the transforms that actually deform the skin, even if a model has duplicate skeleton names.
            foreach(var skin in skins)
            foreach(var bone in skin.bones)
            {
                if(bone==null || !bone.IsChildOf(model)) continue;
                int colon=bone.name.LastIndexOf(':');
                candidates.TryAdd(bone.name.Substring(colon+1),bone);
            }
            var rig=new Dictionary<string,Bone>(StringComparer.Ordinal);
            foreach(string name in RequiredBones)
            {
                if(!candidates.TryGetValue(name,out var transform)) return null;
                rig.Add(name,new Bone(transform,model));
            }
            if(rig[HipName].Transform.parent==null) return null;
            return new Map002OneEyeMotion(model,rig);
        }

        public void Apply(State motion,float phase)
        {
            phase=motion==State.Attack?Mathf.Clamp01(phase):Mathf.Repeat(phase,1);
            foreach(var bone in rig.Values) bone.Transform.localRotation=bone.Rest;
            Hip.localPosition=hipRest;

            switch(motion)
            {
                case State.Idle:
                    Idle(phase);
                    break;
                case State.Walk:
                case State.Run:
                    Gait(phase,motion==State.Run);
                    break;
                case State.Attack:
                    Attack(phase);
                    break;
            }
        }

        private void MoveHip(float side,float height,float ahead)
        {
            Hip.localPosition=hipRest+right*side+up*height+forward*ahead;
        }

        private void Idle(float phase)
        {
            float wave=Mathf.Sin(phase*2*Mathf.PI);
            MoveHip(0,wave*.018f,0);
            rig[ChestName].Rotate(2+2*wave,0,2*wave);
            rig[HeadName].Rotate(-3+2*wave,2*wave,4*wave);
            foreach(var limb in limbs)
            {
                limb.UpperArm.Rotate(4+2*wave,limb.Sign*20);
                limb.Forearm.Rotate(-8-3*wave);
            }
        }

        private void Gait(float phase,bool running)
        {
            float angle=phase*2*Mathf.PI;
            float sway=Mathf.Sin(angle);
            float bounce=(running?.07f:.03f)*(1-Mathf.Cos(2*angle));
            MoveHip(.038f*sway,bounce,0);
            rig[ChestName].Rotate(running?-13:-5,-4*sway,6*sway);
            rig[HeadName].Rotate(running?7:3,sway,-4*sway);
            foreach(var limb in limbs)
            {
                float swing=sway*limb.Sign;
                float lift=Mathf.Max(0,Mathf.Cos(angle)*limb.Sign);
                limb.Thigh.Rotate(-(running?34:23)*swing-(running?8:1),limb.Sign*3);
                limb.Shin.Rotate((running?54:34)*lift+5);
                limb.Foot.Rotate(-(running?25:17)*lift+8*swing);
                limb.Toe.Rotate(9*Mathf.Max(0,-swing));
                limb.UpperArm.Rotate((running?29:20)*swing-(running?10:0),limb.Sign*18);
                limb.Forearm.Rotate(-(running?55:23)-10*swing);
                limb.Hand.Rotate(-6*swing);
            }
        }

        private void Attack(float phase)
        {
            float windUp=Pulse(phase,0,.25f,.45f);
            float strike=Pulse(phase,.23f,.43f,.86f);
            MoveHip(0,-.1f*windUp+.12f*strike,.16f*strike);
            rig[ChestName].Rotate(2+14*windUp-37*strike,0,24*windUp-28*strike);
            rig[HeadName].Rotate(-3-8*windUp+11*strike,0,11*strike);
            rig["DEF-upper_arm.L"].Rotate(4-46*windUp-80*strike,18,15*windUp-12*strike);
            rig["DEF-upper_arm.R"].Rotate(4+13*windUp-42*strike,-20,-8*strike);
            rig["DEF-forearm.L"].Rotate(-8-62*windUp+3*strike);
            rig["DEF-forearm.R"].Rotate(-8-14*windUp-9*strike);
            rig["DEF-hand.L"].Rotate(-17*strike);
            rig["DEF-hand.R"].Rotate(-12*strike);
            rig["DEF-thigh.L"].Rotate(-26*strike,5*strike);
            rig["DEF-thigh.R"].Rotate(12*strike,-4*strike);
            rig["DEF-shin.L"].Rotate(17*strike);
            rig["DEF-shin.R"].Rotate(10*strike);
        }

        private static float Pulse(float t,float start,float peak,float end) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,peak,t))*
            (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(peak,end,t)));
    }
}
