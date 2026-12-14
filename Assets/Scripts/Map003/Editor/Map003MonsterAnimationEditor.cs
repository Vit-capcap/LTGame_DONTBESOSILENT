using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class Map003MonsterAnimationEditor : EditorWindow
{
    private const string Menu = "Tools/Pressure Pump/Map003/Tạo 3 Animation cho quái";
    [SerializeField] private GameObject prefab;
    [SerializeField] private Map003Monster target;
    [SerializeField] private bool reuseSourceClips = true;
    private string lastFolder;

    [MenuItem(Menu)]
    private static void Open()
    {
        var window = GetWindow<Map003MonsterAnimationEditor>("Animation Map003");
        window.UseSelection();
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Idle · Walk · Attack", EditorStyles.boldLabel);
        prefab = (GameObject)EditorGUILayout.ObjectField("Prefab hoặc FBX quái", prefab, typeof(GameObject), false);
        target = (Map003Monster)EditorGUILayout.ObjectField("Map003 Monster để gán", target, typeof(Map003Monster), true);
        reuseSourceClips = EditorGUILayout.ToggleLeft("Ưu tiên sao chép clip có sẵn đúng tên", reuseSourceClips);
        if (GUILayout.Button("Lấy prefab đang chọn")) UseSelection();

        bool validTarget = target == null || !EditorUtility.IsPersistent(target);
        using (new EditorGUI.DisabledScope(!IsModelAsset(prefab) || !validTarget || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Tạo Idle, Walk, Attack")) Generate();
        }
        if (!validTarget) EditorGUILayout.HelpBox("Chọn component Map003 Monster trong scene để tự gán clip.", MessageType.Warning);
        if (!string.IsNullOrEmpty(lastFolder) && GUILayout.Button("Mở thư mục clip đã tạo"))
        {
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<DefaultAsset>(lastFolder);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }
    }

    private void UseSelection()
    {
        var selected = Selection.activeGameObject;
        if (selected != null)
        {
            var source = EditorUtility.IsPersistent(selected) ? selected : PrefabUtility.GetCorrespondingObjectFromSource(selected);
            string path = source != null ? AssetDatabase.GetAssetPath(source) : "";
            var rootAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (IsModelAsset(rootAsset)) prefab = rootAsset;
            if (!EditorUtility.IsPersistent(selected))
                target = selected.GetComponentInParent<Map003Monster>() ?? target;
        }

        if (target == null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded)
            {
                var matches = scene.GetRootGameObjects().SelectMany(node => node.GetComponentsInChildren<Map003Monster>(true)).ToArray();
                if (matches.Length == 1) target = matches[0];
            }
        }
        if (prefab == null && target?.variants?.Length == 1) prefab = target.variants[0]?.prefab;
        Repaint();
    }

    private static bool IsModelAsset(GameObject model) =>
        model != null && EditorUtility.IsPersistent(model) && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(model));

    private void Generate()
    {
        var container = new GameObject("Dựng animation Map003") { hideFlags = HideFlags.HideAndDontSave };
        container.SetActive(false);
        try
        {
            string sourcePath = AssetDatabase.GetAssetPath(prefab);
            var instance = Instantiate(prefab, container.transform, false);
            var animator = instance.GetComponentInChildren<Animator>(true);
            Transform animationRoot = animator != null ? animator.transform : instance.transform;
            var sources = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>()
                .Concat(AnimationUtility.GetAnimationClips(prefab) ?? Array.Empty<AnimationClip>())
                .Concat(animator?.runtimeAnimatorController?.animationClips ?? Array.Empty<AnimationClip>())
                .Where(clip => clip != null && !clip.legacy && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .Distinct().ToArray();

            var poses = new[] { Map003Monster.Pose.Idle, Map003Monster.Pose.Walk, Map003Monster.Pose.Attack };
            var embedded = poses.Select(pose => reuseSourceClips ? FindSource(sources, pose, animator) : null).ToArray();
            var rig = embedded.Any(clip => clip == null) ? new Rig(animationRoot, animator) : null;
            if (rig != null && rig.LimbCount == 0 &&
                AssetImporter.GetAtPath(sourcePath) is ModelImporter importer && importer.optimizeGameObjects)
            {
                EditorUtility.DisplayDialog("Animation Map003",
                    "FBX đang ẩn xương. Trong Rig, bỏ chọn Optimize Game Objects, bấm Apply rồi tạo lại các clip còn thiếu.", "Đóng");
                return;
            }

            string assetKey = AssetDatabase.AssetPathToGUID(sourcePath).Substring(0, 8);
            string name = Regex.Replace(prefab.name, @"[^\p{L}\p{N}_-]+", "_").Trim('_');
            if (string.IsNullOrEmpty(name)) name = "Monster";
            string assets = EnsureFolder("Assets", "Map003Assets");
            string animations = EnsureFolder(assets, "MonsterAnimations");
            string folder = EnsureFolder(animations, name + "_" + assetKey);
            var clips = new AnimationClip[poses.Length];
            for (int i = 0; i < poses.Length; i++)
            {
                var pose = poses[i];
                string clipName = $"{name}_{pose}";
                var clip = embedded[i] != null ? Instantiate(embedded[i]) : rig.Create(pose);
                clip.name = clipName;
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = pose != Map003Monster.Pose.Attack;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{clipName}.anim"));
                clips[i] = clip;
            }

            if (target != null)
                AssignClips(clips, animator != null ? animator.avatar : null);
            AssetDatabase.SaveAssets();
            lastFolder = folder;
            var map = target != null ? target.GetComponent<Map003>() : null;
            if (map != null && map.HasBuiltMap) map.ShowScenePreview();
            Debug.Log($"Map003: đã tạo Idle, Walk và Attack cho {prefab.name} tại {folder}.");
            if (rig != null && rig.LimbCount == 0)
                Debug.Log("Map003: clip tự tạo dùng chuyển động toàn thân vì prefab chưa có xương tay/chân nhận diện được.");
        }
        finally
        {
            DestroyImmediate(container);
        }
    }

    private static AnimationClip FindSource(AnimationClip[] clips, Map003Monster.Pose pose, Animator animator)
    {
        string[] names = pose switch
        {
            Map003Monster.Pose.Idle => new[] { "idle", "stand", "breath" },
            Map003Monster.Pose.Walk => new[] { "walk", "walking", "patrol" },
            _ => new[] { "attack", "bite", "strike", "claw", "slash", "punch", "hit" }
        };

        return clips
            .Where(clip => !clip.isHumanMotion || animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman)
            .Select(clip => (clip, tokens: Tokens(clip.name)))
            .Select(entry => (entry.clip, score: Array.FindIndex(names, name => entry.tokens.Any(token =>
                token == name || token.StartsWith(name, StringComparison.Ordinal) &&
                token.Length > name.Length && char.IsDigit(token[name.Length])))))
            .Where(entry => entry.score >= 0)
            .OrderBy(entry => entry.score).ThenBy(entry => entry.clip.name, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry.clip).FirstOrDefault();
    }

    private void AssignClips(AnimationClip[] clips, Avatar avatar)
    {
        Undo.RecordObject(target, "Gán 3 animation quái Map003");
        var variants = new List<Map003Monster.Variant>(target.variants ?? Array.Empty<Map003Monster.Variant>());
        var variant = variants.FirstOrDefault(entry => entry != null && entry.prefab == prefab) ??
            variants.FirstOrDefault(entry => entry != null && entry.prefab == null);
        if (variant == null)
        {
            variant = new Map003Monster.Variant();
            variants.Add(variant);
        }
        if (variant.prefab == null && (string.IsNullOrWhiteSpace(variant.label) || variant.label == "Bóng Tối"))
            variant.label = prefab.name;
        variant.prefab = prefab;
        variant.idle = clips[0];
        variant.walk = clips[1];
        variant.attack = clips[2];
        if (variant.avatar == null && avatar != null && EditorUtility.IsPersistent(avatar)) variant.avatar = avatar;
        target.variants = variants.ToArray();
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorUtility.SetDirty(target);
        EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
    }

    private static string EnsureFolder(string parent, string name)
    {
        string path = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(path))
        {
            string guid = AssetDatabase.CreateFolder(parent, name);
            if (string.IsNullOrEmpty(guid)) throw new IOException("Không tạo được thư mục animation " + path);
            return AssetDatabase.GUIDToAssetPath(guid);
        }
        return path;
    }

    private static string[] Tokens(string name)
    {
        string separated = Regex.Replace(name, @"([a-z0-9])([A-Z])", "$1 $2");
        return Regex.Split(separated.ToLowerInvariant(), "[^a-z0-9]+").Where(token => token.Length > 0).ToArray();
    }

    private sealed class Rig
    {
        private sealed class Joint
        {
            internal Transform node;
            internal Quaternion rest;
            internal Vector3 RestPosition;
            internal int side;
            internal bool leg, lower;
            internal readonly AnimationCurve[] rotation = Curves(4);
            internal readonly AnimationCurve[] position = Curves(3);
        }

        private readonly Transform root;
        private readonly Joint body;
        private readonly List<Joint> limbs = new List<Joint>();
        private readonly float height;
        internal int LimbCount => limbs.Count;

        internal Rig(Transform animationRoot, Animator animator)
        {
            root = animationRoot;
            Transform[] nodes = root.GetComponentsInChildren<Transform>(true);
            var hips = Human(HumanBodyBones.Hips) ?? nodes.FirstOrDefault(node =>
                Tokens(node.name).Any(token => token is "hips" or "hip" or "pelvis"));
            body = MakeJoint(hips ?? root);
            var motors = root.GetComponentsInChildren<Renderer>(true).Where(renderer =>
                renderer is SkinnedMeshRenderer || renderer is MeshRenderer).ToArray();
            Bounds bounds = motors.Length == 0 ? new Bounds(root.position, Vector3.one) : motors[0].bounds;
            foreach (var renderer in motors) bounds.Encapsulate(renderer.bounds);
            height = Mathf.Max(.05f, bounds.size.y);

            Add(HumanBodyBones.LeftUpperArm, -1, false, false, "upperarm", "arm", "shoulder");
            Add(HumanBodyBones.RightUpperArm, 1, false, false, "upperarm", "arm", "shoulder");
            Add(HumanBodyBones.LeftLowerArm, -1, false, true, "forearm", "lowerarm", "elbow");
            Add(HumanBodyBones.RightLowerArm, 1, false, true, "forearm", "lowerarm", "elbow");
            Add(HumanBodyBones.LeftUpperLeg, -1, true, false, "thigh", "upperleg", "upleg");
            Add(HumanBodyBones.RightUpperLeg, 1, true, false, "thigh", "upperleg", "upleg");
            Add(HumanBodyBones.LeftLowerLeg, -1, true, true, "calf", "shin", "lowerleg", "knee", "leg");
            Add(HumanBodyBones.RightLowerLeg, 1, true, true, "calf", "shin", "lowerleg", "knee", "leg");

            Transform Human(HumanBodyBones id) =>
                animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman
                    ? animator.GetBoneTransform(id) : null;

            void Add(HumanBodyBones id, int side, bool leg, bool lower, params string[] candidates)
            {
                Transform node = Human(id);
                if (node == null)
                {
                    foreach (string part in candidates)
                    {
                        node = nodes.FirstOrDefault(bone => MatchBone(bone.name, side, part));
                        if (node != null) break;
                    }
                }
                if (node == null || node == body.node || limbs.Any(joint => joint.node == node)) return;
                Joint joint = MakeJoint(node);
                joint.side = side;
                joint.leg = leg;
                joint.lower = lower;
                limbs.Add(joint);
            }
        }

        private static bool MatchBone(string name, int side, string part)
        {
            string[] tokens = Tokens(name);
            string letter = side < 0 ? "l" : "r";
            string full = side < 0 ? "left" : "right";
            string compact = string.Concat(tokens);
            return compact.EndsWith(full + part, StringComparison.Ordinal) ||
                compact.EndsWith(part + full, StringComparison.Ordinal) ||
                (tokens.Contains(letter) || tokens.Contains(full)) && compact.Contains(part);
        }

        internal AnimationClip Create(Map003Monster.Pose pose)
        {
            const int rate = 30;
            float duration = pose == Map003Monster.Pose.Idle ? 2f : pose == Map003Monster.Pose.Walk ? 1.15f : .85f;
            int frames = Mathf.CeilToInt(duration * rate);
            var clip = new AnimationClip { frameRate = rate };
            Reset(body);
            foreach (Joint limb in limbs) Reset(limb);
            for (int frame = 0; frame <= frames; frame++)
            {
                float phase = frame / (float)frames;
                float t = phase * duration;
                float wave = Mathf.Sin(phase * Mathf.PI * 2f);
                float strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .46f, phase)) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.49f, .90f, phase)));
                float windup = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / .30f));
                float bob = pose switch
                {
                    Map003Monster.Pose.Idle => .012f * wave,
                    Map003Monster.Pose.Walk => .023f * (1f - Mathf.Cos(phase * Mathf.PI * 4f)),
                    _ => -.045f * windup + .016f * strike
                };
                float lean = pose == Map003Monster.Pose.Attack ? 29f * strike - 12f * windup :
                    pose == Map003Monster.Pose.Walk ? 5f + 3f * wave : 2.5f * wave;
                Record(body.rotation, t, Rotate(body, lean));
                Vector3 offset = root.up * (height * bob);
                if (pose == Map003Monster.Pose.Attack) offset += root.forward * (height * .075f * strike);
                if (body.node.parent != null) offset = body.node.parent.InverseTransformVector(offset);
                Record(body.position, t, body.RestPosition + offset);

                foreach (Joint limb in limbs)
                {
                    float angle = pose switch
                    {
                        Map003Monster.Pose.Idle => limb.side * wave * (limb.leg ? 1.5f : 4.5f),
                        Map003Monster.Pose.Walk => limb.leg
                            ? limb.side * wave * (limb.lower ? 16f : 30f)
                            : -limb.side * wave * (limb.lower ? 12f : 28f),
                        _ => limb.leg
                            ? (limb.side < 0 ? 14f : -6f) * strike
                            : -(limb.lower ? 40f : 76f) * strike + (limb.lower ? 12f : 30f) * windup
                    };
                    Record(limb.rotation, t, Rotate(limb, angle));
                }
            }
            Bind(clip, body, "m_LocalPosition", body.position, "xyz");
            Bind(clip, body, "m_LocalRotation", body.rotation, "xyzw");
            foreach (Joint limb in limbs) Bind(clip, limb, "m_LocalRotation", limb.rotation, "xyzw");
            clip.EnsureQuaternionContinuity();
            return clip;
        }

        private Quaternion Rotate(Joint joint, float angle)
        {
            Vector3 axis = joint.node.parent != null ? joint.node.parent.InverseTransformDirection(root.right) : root.right;
            return Quaternion.AngleAxis(angle, axis) * joint.rest;
        }

        private static Joint MakeJoint(Transform node) =>
            new Joint { node = node, rest = node.localRotation, RestPosition = node.localPosition };

        private static AnimationCurve[] Curves(int count) => Enumerable.Range(0, count).Select(_ => new AnimationCurve()).ToArray();

        private static void Reset(Joint joint)
        {
            foreach (var curve in joint.rotation.Concat(joint.position)) curve.keys = Array.Empty<Keyframe>();
        }

        private static void Record(AnimationCurve[] curves, float time, Quaternion rotation)
        {
            for (int i = 0; i < curves.Length; i++) curves[i].AddKey(time, rotation[i]);
        }

        private static void Record(AnimationCurve[] curves, float time, Vector3 position)
        {
            for (int i = 0; i < curves.Length; i++) curves[i].AddKey(time, position[i]);
        }

        private void Bind(AnimationClip clip, Joint joint, string property, AnimationCurve[] curves, string channels)
        {
            string path = AnimationUtility.CalculateTransformPath(joint.node, root);
            for (int i = 0; i < curves.Length; i++)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform),
                    property + "." + channels[i]), curves[i]);
        }
    }
}
