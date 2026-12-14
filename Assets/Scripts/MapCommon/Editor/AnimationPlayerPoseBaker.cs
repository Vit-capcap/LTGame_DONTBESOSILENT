using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PressurePump.Player.EditorTools
{
    internal sealed class AnimationPlayerPoseBaker : IDisposable
    {
        private readonly Transform root;
        private readonly HumanPoseHandler handler;
        private readonly Transform[] bones = new Transform[(int)HumanBodyBones.LastBone];
        private readonly List<(Transform joint, Vector3 position, Quaternion rotation)> rest = new();
        private readonly float hipHeight;
        private HumanPose pose;

        internal AnimationPlayerPoseBaker(Animator animator)
        {
            root = animator.transform;
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int i = 0; i < bones.Length; i++)
            {
                var bone = animator.GetBoneTransform((HumanBodyBones)i);
                bones[i] = bone;
                if (bone != null) rest.Add((bone, bone.localPosition, bone.localRotation));
            }

            var hips = Bone(HumanBodyBones.Hips);
            if (hips == null) throw new InvalidOperationException("Avatar thiếu xương Hips.");
            hipHeight = Mathf.Max(.01f, hips.position.y - root.position.y);
            handler = new HumanPoseHandler(animator.avatar, root);
        }

        public void Dispose() => handler.Dispose();

        internal AnimationClip Bake(AnimationPlayerClipGenerator.Motion motion)
        {
            const int frameRate = 30;
            const int bodyChannels = 7;
            int frames = Mathf.Max(2, Mathf.RoundToInt(motion.Duration * frameRate));
            string[] muscleNames = HumanTrait.MuscleName;
            string[] bodyNames = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            var channels = new Keyframe[muscleNames.Length + bodyChannels][];
            for (int channel = 0; channel < channels.Length; channel++) channels[channel] = new Keyframe[frames + 1];

            Quaternion previous = Quaternion.identity;
            for (int frame = 0; frame <= frames; frame++)
            {
                float fraction = (float)frame / frames;
                float time = motion.Duration * fraction;
                ResetJoints();
                Pose(motion.Id, motion.Loop && frame == frames ? 0 : fraction);
                handler.GetHumanPose(ref pose);
                for (int muscle = 0; muscle < muscleNames.Length; muscle++)
                    channels[muscle][frame] = new Keyframe(time, pose.muscles[muscle]);

                var orientation = pose.bodyRotation;
                if (frame > 0 && Quaternion.Dot(previous, orientation) < 0)
                    orientation = new Quaternion(-orientation.x, -orientation.y, -orientation.z, -orientation.w);
                previous = orientation;
                int index = muscleNames.Length;
                channels[index++][frame] = new Keyframe(time, pose.bodyPosition.x);
                channels[index++][frame] = new Keyframe(time, pose.bodyPosition.y);
                channels[index++][frame] = new Keyframe(time, pose.bodyPosition.z);
                channels[index++][frame] = new Keyframe(time, orientation.x);
                channels[index++][frame] = new Keyframe(time, orientation.y);
                channels[index++][frame] = new Keyframe(time, orientation.z);
                channels[index][frame] = new Keyframe(time, orientation.w);
            }

            var bindings = new EditorCurveBinding[channels.Length];
            var curves = new AnimationCurve[channels.Length];
            for (int i = 0; i < bindings.Length; i++)
            {
                string property = i < muscleNames.Length ? muscleNames[i] : bodyNames[i - muscleNames.Length];
                bindings[i] = EditorCurveBinding.FloatCurve("", typeof(Animator), property);
                curves[i] = new AnimationCurve(channels[i]);
                for (int j = 0; j < curves[i].length; j++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curves[i], j, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curves[i], j, AnimationUtility.TangentMode.Linear);
                }
            }

            var clip = new AnimationClip { frameRate = frameRate };
            AnimationUtility.SetEditorCurves(clip, bindings, curves);
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        private void Pose(string action, float t)
        {
            float phase = t * Mathf.PI * 2f;
            float breath = Mathf.Sin(phase);
            float bend = Mathf.Sin(t * Mathf.PI);
            switch (action)
            {
                case "walk":
                case "run":
                case "backward":
                    bool running = action == "run";
                    float stride = Mathf.Sin(action == "backward" ? -phase : phase);
                    float reach = running ? 43f : 27f;
                    Hips(running ? 10f : action == "backward" ? -4f : 2f,
                        Mathf.Abs(stride) * (running ? .045f : .024f) - .012f);
                    Leg(true, -reach * stride, 9f + Mathf.Max(0, -stride) * (running ? 64f : 35f));
                    Leg(false, reach * stride, 9f + Mathf.Max(0, stride) * (running ? 64f : 35f));
                    Arm(true, .30f * -stride, .24f * -stride, running ? .8f : .25f);
                    Arm(false, .30f * stride, .24f * stride, running ? .8f : .25f);
                    break;
                case "jump_start":
                case "jump_land":
                    float compression = action == "jump_start" ? 1f - t : bend;
                    Hips(18f * compression, -.20f * compression);
                    Leg(true, -34f * compression, 58f * compression);
                    Leg(false, -34f * compression, 58f * compression);
                    Arm(true, .36f * compression, .3f, .4f);
                    Arm(false, .36f * compression, .3f, .4f);
                    break;
                case "crouch":
                case "crouch_walk":
                    float step = action == "crouch_walk" ? breath : 0f;
                    Hips(21f, -.40f + Mathf.Abs(step) * .032f);
                    Leg(true, -57f + 17f * step, 78f - 10f * step);
                    Leg(false, -57f - 17f * step, 78f + 10f * step);
                    Arm(true, .3f - .14f * step, .48f, .55f);
                    Arm(false, .3f + .14f * step, .48f, .55f);
                    break;
                case "crawl":
                    Hips(79f, -.69f);
                    Leg(true, 12f * breath, 25f + 20f * breath);
                    Leg(false, -12f * breath, 25f - 20f * breath);
                    Arm(true, 1.2f + .6f * breath, 1.1f + .4f * breath, .2f);
                    Arm(false, 1.2f - .6f * breath, 1.1f - .4f * breath, .2f);
                    break;
                case "flashlight":
                    Arm(true, .15f, .23f, .22f);
                    Arm(false, .83f + breath * .035f, 1.5f, .90f);
                    break;
                case "phone":
                    Arm(true, .23f, .18f, .20f);
                    Arm(false, .51f, .38f, 2.25f + breath * .035f);
                    Turn(HumanBodyBones.Head, 3f + breath * 1.5f);
                    break;
                case "interact":
                    Hips(8f * bend, -.03f * bend);
                    Arm(true, .18f, .28f, .19f);
                    Arm(false, 1.75f * bend, 1.6f * bend, .90f * bend);
                    break;
                case "assist":
                    Hips(37f * bend, -.46f * bend);
                    Leg(true, -55f * bend, 70f * bend);
                    Leg(false, -48f * bend, 65f * bend);
                    Arm(true, .8f * bend, .9f * bend, .36f);
                    Arm(false, .8f * bend, .9f * bend, .36f);
                    break;
                case "hurt":
                    Hips(-15f * bend, -.09f * bend);
                    Arm(true, .45f * bend, .72f * bend, .8f * bend);
                    Arm(false, .55f * bend, .76f * bend, .8f * bend);
                    break;
                case "down":
                    Hips(-82f + 1.8f * breath, -.80f);
                    Leg(true, -13f, 20f);
                    Leg(false, -8f, 16f);
                    Arm(true, .36f, .53f, .35f);
                    Arm(false, .33f, .49f, .30f);
                    break;
                case "get_up":
                    float rising = Mathf.SmoothStep(0f, 1f, t);
                    Hips(-82f * (1f - rising) + 25f * bend, -.80f * (1f - rising));
                    Leg(true, -46f * bend, 67f * bend);
                    Leg(false, -45f * bend, 65f * bend);
                    Arm(true, .72f * bend, 1.25f * bend, .63f * bend);
                    Arm(false, .72f * bend, 1.25f * bend, .63f * bend);
                    break;
                case "death":
                    float falling = Mathf.SmoothStep(0f, 1f, t);
                    Hips(-91f * falling, -.84f * falling);
                    Leg(true, -7f * falling, 10f * falling);
                    Leg(false, -12f * falling, 15f * falling);
                    Arm(true, .58f * bend, .47f * bend, .56f * bend);
                    Arm(false, -.23f * bend, .3f * bend, .47f * bend);
                    break;
                case "jump_air":
                    Hips(5f, -.035f * bend);
                    Leg(true, -28f - 8f * bend, 33f + 20f * bend);
                    Leg(false, -10f, 31f + 17f * bend);
                    Arm(true, .32f, .28f, .70f);
                    Arm(false, .32f, .28f, .70f);
                    break;
                case "sit":
                    Hips(2f + 1.25f * breath, -.46f);
                    Leg(true, -88f, 87f);
                    Leg(false, -88f, 87f);
                    Arm(true, .26f, .58f, .40f);
                    Arm(false, .26f, .58f, .40f);
                    break;
                case "prone_idle":
                    Hips(87f + 1.2f * breath, -.81f);
                    Leg(true, 4f, 6f);
                    Leg(false, 4f, 9f);
                    Arm(true, .40f, .58f, .25f);
                    Arm(false, .40f, .58f, .25f);
                    break;
                case "pick_up":
                case "drop":
                    Hips(34f * bend, -.30f * bend);
                    Leg(true, -42f * bend, 60f * bend);
                    Leg(false, -43f * bend, 61f * bend);
                    Arm(true, .16f * bend, .30f * bend, .24f);
                    Arm(false, .40f * bend, .52f * bend, .35f);
                    break;
                case "hold":
                    Hips(3f * bend, 0);
                    Arm(true, .26f * bend, .50f * bend, .37f);
                    Arm(false, .44f * bend, .75f * bend, .72f);
                    break;
                case "throw":
                    float windup = Mathf.Sin(Mathf.Clamp01(t / .42f) * Mathf.PI);
                    float release = t < .35f ? 0 : Mathf.Sin((t - .35f) / .65f * Mathf.PI);
                    Hips(13f * release - 7f * windup, -.04f * bend);
                    Leg(true, -18f * release, 22f * release);
                    Leg(false, 4f * windup, 12f * windup);
                    Arm(true, .36f * bend, .50f * bend, .30f);
                    Arm(false, 1.82f * release - 1.15f * windup, 1.75f * release - .62f * windup,
                        .26f + .82f * windup - .65f * release);
                    break;
                default:
                    Hips(.85f * breath, -.012f + .012f * breath);
                    Arm(true, .045f * breath, .05f, .10f);
                    Arm(false, -.04f * breath, .05f, .10f);
                    break;
            }
        }

        private void Hips(float lean, float height)
        {
            var hips = Bone(HumanBodyBones.Hips);
            hips.position += root.up * (height * hipHeight);
            hips.rotation = Quaternion.AngleAxis(lean, root.right) * hips.rotation;
        }

        private void Leg(bool left, float thigh, float knee)
        {
            Turn(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, thigh);
            Turn(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, knee);
        }

        private void Turn(HumanBodyBones joint, float angle)
        {
            var bone = Bone(joint);
            if (bone != null) bone.rotation = Quaternion.AngleAxis(angle, root.right) * bone.rotation;
        }

        private void Arm(bool left, float upperForward, float handForward, float handLift)
        {
            var upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var lower = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 side = root.right * (left ? -1 : 1);
            Aim(upper, lower, .20f * side - root.up * (1 - .40f * Mathf.Abs(upperForward)) + root.forward * upperForward);
            Aim(lower, hand, .12f * side - root.up * (1 - handLift) + root.forward * handForward);
        }

        private static void Aim(Transform bone, Transform next, Vector3 direction)
        {
            if (bone != null && next != null && (next.position - bone.position).sqrMagnitude > .000001f)
                bone.rotation = Quaternion.FromToRotation(next.position - bone.position, direction) * bone.rotation;
        }

        private Transform Bone(HumanBodyBones joint) => bones[(int)joint];

        private void ResetJoints()
        {
            foreach (var joint in rest)
                joint.joint.SetLocalPositionAndRotation(joint.position, joint.rotation);
        }
    }
}
