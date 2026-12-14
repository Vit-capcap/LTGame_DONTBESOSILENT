using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BookHeadAnimationSetup
{
    private const string Menu = "Tools/Pressure Pump/Quái vật/Tạo hoạt ảnh Book Head";
    private const int SampleRate = 30;
    private static readonly string[] BoneNames =
    {
        "pelvis", "spine_02", "spine_05", "head", "jaw_01",
        "upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r",
        "thigh_l", "thigh_r", "calf_l", "calf_r", "foot_l", "foot_r"
    };

    private enum Action { Idle, Walk, Run, Attack }

    private readonly struct Bone
    {
        public readonly string path;
        public readonly Quaternion rest;
        public readonly Quaternion modelToBone;

        public Bone(Transform node, Transform root)
        {
            path = AnimationUtility.CalculateTransformPath(node, root);
            rest = node.localRotation;
            modelToBone = Quaternion.Inverse(node.rotation) * root.rotation;
        }

        public Quaternion Pose(Vector3 angles) => rest *
            Quaternion.AngleAxis(angles.y, modelToBone * Vector3.up) *
            Quaternion.AngleAxis(angles.z, modelToBone * Vector3.forward) *
            Quaternion.AngleAxis(angles.x, modelToBone * Vector3.right);
    }

    [MenuItem(Menu)]
    private static void Create()
    {
        var prefab = Selection.activeObject as GameObject;
        string path = prefab != null ? AssetDatabase.GetAssetPath(prefab) : "";
        if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Book Head Monster", "Chọn prefab BookHeadMonster trong cửa sổ Project rồi chạy lại.", "Đóng");
            return;
        }
        var transforms = prefab.GetComponentsInChildren<Transform>(true);
        var bones = new Dictionary<string, Bone>();
        foreach (string name in BoneNames)
        {
            var matches = transforms.Where(t => t.name == name).ToArray();
            if (matches.Length != 1)
            {
                EditorUtility.DisplayDialog("Book Head Monster", $"Cần đúng một xương {name}. Hãy chọn prefab Book Head gốc.", "Đóng");
                return;
            }
            bones.Add(name, new Bone(matches[0], prefab.transform));
        }

        string folder = Path.GetDirectoryName(path).Replace('\\', '/');
        var clips = new Dictionary<Action, AnimationClip>();
        foreach (Action action in Enum.GetValues(typeof(Action)))
        {
            string clipPath = $"{folder}/{prefab.name}_{action}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = Bake(prefab.name, bones, action);
                AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath(clipPath));
            }
            clips.Add(action, clip);
        }
        AssetDatabase.SaveAssets();

        bool wired = AssignToActiveMap(prefab, clips);
        Selection.activeObject = clips[Action.Walk];
        EditorGUIUtility.PingObject(clips[Action.Walk]);
        EditorUtility.DisplayDialog("Book Head Monster",
            wired ? "Đã chuẩn bị Idle, Walk, Run, Attack và điền các ô còn trống cho prefab đã chọn trong Map001. Lưu scene bằng Ctrl+S."
                  : "Đã tạo Idle, Walk, Run, Attack cạnh prefab. Mở Map001 rồi chọn lại prefab và chạy công cụ để gán, hoặc kéo clip vào Inspector.",
            "Đóng");
    }

    private static AnimationClip Bake(string name, Dictionary<string, Bone> bones, Action action)
    {
        int frames = action == Action.Idle ? 45 : action == Action.Walk ? 30 : action == Action.Run ? 20 : 33;
        var clip = new AnimationClip { name = name + "_" + action, frameRate = SampleRate };
        var poses = new Dictionary<string, Vector3>();
        var samples = bones.Keys.ToDictionary(key => key, _ => new Quaternion[frames + 1]);
        for (int frame = 0; frame <= frames; frame++)
        {
            poses.Clear();
            float progress = frame == frames && action != Action.Attack ? 0 : (float)frame / frames;
            MakePose(poses, action, progress);
            foreach (var pair in bones)
                samples[pair.Key][frame] = pair.Value.Pose(poses.TryGetValue(pair.Key, out var angles) ? angles : Vector3.zero);
        }
        foreach (var pair in bones)
        {
            for (int component = 0; component < 4; component++)
            {
                int channel = component;
                var keys = samples[pair.Key].Select((rotation, i) => new Keyframe((float)i / SampleRate, rotation[channel])).ToArray();
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }
                var binding = EditorCurveBinding.FloatCurve(pair.Value.path, typeof(Transform), "m_LocalRotation." + "xyzw"[channel]);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
        }
        clip.EnsureQuaternionContinuity();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = action != Action.Attack;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return clip;
    }

    private static void MakePose(Dictionary<string, Vector3> pose, Action action, float time)
    {
        float phase = time * Mathf.PI * 2;
        float swing = Mathf.Sin(phase);
        pose["upperarm_l"] = new Vector3(-4, 0, 12);
        pose["upperarm_r"] = new Vector3(-4, 0, -12);
        if (action == Action.Idle)
        {
            pose["spine_05"] = new Vector3(2 * swing, 0, 0);
            pose["head"] = new Vector3(2 * Mathf.Cos(phase), 0, 2 * swing);
            return;
        }
        if (action == Action.Attack)
        {
            float windup = Ramp(time, 0, .26f) * (1 - Ramp(time, .26f, .43f));
            float strike = Ramp(time, .26f, .48f) * (1 - Ramp(time, .61f, 1));
            pose["pelvis"] = new Vector3(4 * strike, 0, 0);
            pose["spine_02"] = new Vector3(15 * strike - 7 * windup, -12 * windup, 0);
            pose["spine_05"] = new Vector3(9 * strike, 9 * strike - 10 * windup, 0);
            pose["upperarm_l"] += new Vector3(25 * windup - 70 * strike, 0, -24 * windup + 8 * strike);
            pose["upperarm_r"] += new Vector3(35 * windup - 80 * strike, 0, 28 * windup - 9 * strike);
            pose["lowerarm_l"] = new Vector3(-32 * windup - 8 * strike, 0, 0);
            pose["lowerarm_r"] = new Vector3(-45 * windup - 10 * strike, 0, 0);
            pose["thigh_l"] = new Vector3(-13 * strike, 0, 0);
            pose["thigh_r"] = new Vector3(8 * strike, 0, 0);
            pose["calf_l"] = new Vector3(14 * strike, 0, 0);
            pose["head"] = new Vector3(-6 * strike - 8 * windup, 0, 0);
            pose["jaw_01"] = new Vector3(11 * windup + 21 * strike, 0, 0);
            return;
        }
        bool run = action == Action.Run;
        pose["spine_02"] = new Vector3(run ? 12 : 4, swing * (run ? 7 : 4), 0);
        pose["spine_05"] = new Vector3(run ? 6 : 2, -4 * swing, 3 * swing);
        pose["head"] = new Vector3(run ? -7 : -2, 0, -2 * swing);
        Leg(pose, "l", phase, run);
        Leg(pose, "r", phase + Mathf.PI, run);
        float arm = swing * (run ? 31 : 17);
        pose["upperarm_l"] += new Vector3(arm, 0, 0);
        pose["upperarm_r"] += new Vector3(-arm, 0, 0);
        float bend = run ? -35 : -9;
        pose["lowerarm_l"] = new Vector3(bend, 0, 0);
        pose["lowerarm_r"] = new Vector3(bend, 0, 0);
    }

    private static void Leg(Dictionary<string, Vector3> pose, string side, float phase, bool run)
    {
        float thigh = -Mathf.Sin(phase) * (run ? 36 : 24);
        float knee = 5 + Mathf.Max(0, Mathf.Cos(phase)) * (run ? 46 : 26);
        pose["thigh_" + side] = new Vector3(thigh, 0, 0);
        pose["calf_" + side] = new Vector3(knee, 0, 0);
        pose["foot_" + side] = new Vector3(-(thigh + knee) * .65f, 0, 0);
    }

    private static float Ramp(float time, float start, float end) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, time));

    private static bool AssignToActiveMap(GameObject prefab, Dictionary<Action, AnimationClip> clips)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return false;
        bool wired = false;
        var components = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
        foreach (var component in components.Where(c => c != null && c.GetType().FullName == "PressurePump.MapOne.Map001Hunt"))
        {
            var hunt = new SerializedObject(component);
            var roster = component.GetComponents<MonoBehaviour>().FirstOrDefault(c =>
                c != null && c.GetType().FullName == "PressurePump.Rooms.MapMonsterRoster");
            var settings = roster != null ? new SerializedObject(roster) : null;
            bool useRoster = settings?.FindProperty("useSceneRoster")?.boolValue == true;
            if (!useRoster)
            {
                if (hunt.FindProperty("monsterPrefab")?.objectReferenceValue != prefab ||
                    hunt.FindProperty("patrolClip") == null)
                    continue;
                Set(hunt.FindProperty("idleClip"), clips[Action.Idle]);
                Set(hunt.FindProperty("patrolClip"), clips[Action.Walk]);
                Set(hunt.FindProperty("chaseClip"), clips[Action.Run]);
                Set(hunt.FindProperty("attackClip"), clips[Action.Attack]);
                hunt.ApplyModifiedProperties();
                wired = true;
                continue;
            }

            var species = settings.FindProperty("species");
            if (species == null) continue;
            for (int i = 0; i < species.arraySize; i++)
            {
                var entry = species.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("prefab")?.objectReferenceValue != prefab) continue;
                Set(entry.FindPropertyRelative("idle"), clips[Action.Idle]);
                Set(entry.FindPropertyRelative("patrol"), clips[Action.Walk]);
                Set(entry.FindPropertyRelative("chase"), clips[Action.Run]);
                Set(entry.FindPropertyRelative("attack"), clips[Action.Attack]);
                wired = true;
            }
            settings.ApplyModifiedProperties();
        }
        if (wired) EditorSceneManager.MarkSceneDirty(scene);
        return wired;
    }

    private static void Set(SerializedProperty property, AnimationClip clip)
    {
        if (property != null && property.objectReferenceValue == null) property.objectReferenceValue = clip;
    }
}
