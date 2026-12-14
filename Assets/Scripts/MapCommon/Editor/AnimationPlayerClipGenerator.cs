using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PressurePump.Player.EditorTools
{
    internal static class AnimationPlayerClipGenerator
    {
        private const string Menu = "Tools/Animation Player/Tạo 24 clip cho nhân vật";
        private const string OutputRoot = "Assets/Characters/GeneratedAnimations";

        internal readonly struct Motion
        {
            public readonly string Id, Alternative;
            public readonly float Duration;
            public readonly bool Loop;

            public Motion(string id, float duration, bool loop = false, string alternative = null)
            {
                Id = id;
                Duration = duration;
                Loop = loop;
                Alternative = alternative;
            }
        }

        private static readonly Motion[] Motions =
        {
            new Motion("idle", 2f, true, "standing_idle"),
            new Motion("walk", 1f, true, "walking"),
            new Motion("run", .72f, true, "running"),
            new Motion("backward", 1.15f, true, "walk_backward"),
            new Motion("jump_air", .72f, true, "jump"),
            new Motion("sit", 1.2f, true, "sit_idle"),
            new Motion("prone_idle", 1.4f, true, "lying"),
            new Motion("throw", .74f, alternative: "throwing"),
            new Motion("hold", .48f, alternative: "hold_out"),
            new Motion("drop", .65f, alternative: "put_down"),
            new Motion("pick_up", .78f, alternative: "pickup"),
            new Motion("jump_start", 0.22f),
            new Motion("jump_land", 0.25f),
            new Motion("crouch", 1.4f, true),
            new Motion("crouch_walk", 1.2f, true),
            new Motion("crawl", 1.45f, true, alternative: "crawl_forward"),
            new Motion("flashlight", 1.25f, true, alternative: "hold_torch"),
            new Motion("phone", 2f, true, alternative: "phone_call"),
            new Motion("interact", 0.7f),
            new Motion("hurt", 0.42f, alternative: "hit_chest"),
            new Motion("down", 1.35f, true),
            new Motion("get_up", 0.95f),
            new Motion("death", 1.1f),
            new Motion("assist", 0.9f)
        };

        [MenuItem(Menu, true)]
        private static bool Validate() =>
            !EditorApplication.isPlayingOrWillChangePlaymode && Selection.gameObjects.Length == 1 &&
            SelectedModelPath() != null;

        [MenuItem(Menu)]
        private static void Generate()
        {
            string sourcePath = SelectedModelPath();
            if (sourcePath == null) return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (prefab == null) return;

            string name = string.Concat(prefab.name.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
            string guid = AssetDatabase.AssetPathToGUID(sourcePath);
            var created = new List<string>();
            AnimationClip pending = null;
            try
            {
                if (string.IsNullOrEmpty(guid))
                    throw new InvalidOperationException("Không tìm thấy GUID của model đã chọn.");

                string path = $"{OutputRoot}/{name}-{guid.Substring(0, 8)}";
                int generated = 0;
                var preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    var instance = PrefabUtility.InstantiatePrefab(prefab, preview) as GameObject;
                    var animator = instance != null ? instance.GetComponentInChildren<Animator>(true) : null;
                    if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.isHuman)
                        throw new InvalidOperationException("Model cần Animator với Avatar Humanoid hợp lệ. Kiểm tra Rig → Animation Type → Humanoid trên FBX.");

                    var sourceClips = FindSourceClips(prefab, animator);
                    EnsureFolder(path);
                    using var baker = new AnimationPlayerPoseBaker(animator);
                    foreach (var motion in Motions)
                    {
                        string clipPath = $"{path}/{motion.Id}.anim";
                        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                        if (IsCompatible(existing)) continue;
                        if (File.Exists(clipPath))
                            throw new InvalidOperationException($"Đã có asset khác hoặc clip không tương thích ở {clipPath}.");

                        if (!sourceClips.TryGetValue(motion.Id, out var source) && motion.Alternative != null)
                            sourceClips.TryGetValue(motion.Alternative, out source);
                        pending = source != null ? Object.Instantiate(source) : baker.Bake(motion);
                        pending.name = motion.Id;
                        AnimationUtility.SetAnimationEvents(pending, Array.Empty<AnimationEvent>());
                        var settings = AnimationUtility.GetAnimationClipSettings(pending);
                        settings.loopTime = motion.Loop;
                        AnimationUtility.SetAnimationClipSettings(pending, settings);

                        AssetDatabase.CreateAsset(pending, clipPath);
                        created.Add(clipPath);
                        if (!IsCompatible(pending))
                            throw new InvalidOperationException($"Unity chưa nhận {motion.Id} là clip Humanoid hợp lệ.");
                        pending = null;
                        generated++;
                    }
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }

                AssetDatabase.SaveAssets();
                created.Clear();
                var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
                Selection.activeObject = folder;
                EditorGUIUtility.PingObject(folder);
                Debug.Log($"Animation Player · {prefab.name}: đủ {Motions.Length} clip, vừa tạo {generated}. {path}", folder);
            }
            catch (Exception error)
            {
                foreach (string path in created) AssetDatabase.DeleteAsset(path);
                if (pending != null && !EditorUtility.IsPersistent(pending)) Object.DestroyImmediate(pending);
                Debug.LogException(error);
                EditorUtility.DisplayDialog("Chưa tạo được clip", error.Message, "Đóng");
            }
        }

        private static string SelectedModelPath()
        {
            var selected = Selection.activeGameObject;
            if (selected == null) return null;

            string path = EditorUtility.IsPersistent(selected)
                ? AssetDatabase.GetAssetPath(selected)
                : PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(selected);
            if (string.IsNullOrEmpty(path)) return null;
            string extension = Path.GetExtension(path);
            return extension.Equals(".prefab", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".fbx", StringComparison.OrdinalIgnoreCase) ? path : null;
        }

        private static bool IsCompatible(AnimationClip clip) =>
            clip != null && !clip.empty && !clip.legacy && clip.isHumanMotion;

        private static Dictionary<string, AnimationClip> FindSourceClips(GameObject prefab, Animator animator)
        {
            var clips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);

            void Add(AnimationClip clip)
            {
                if (!IsCompatible(clip) || clip.name.StartsWith("__preview__", StringComparison.Ordinal)) return;
                string name = clip.name;
                int separator = Math.Max(name.LastIndexOf('|'), name.LastIndexOf(':'));
                string id = name.Substring(separator + 1).Trim().ToLowerInvariant()
                    .Replace(' ', '_').Replace('-', '_');
                if (!clips.ContainsKey(id)) clips.Add(id, clip);
            }

            var paths = new HashSet<string> { AssetDatabase.GetAssetPath(prefab), AssetDatabase.GetAssetPath(animator.avatar) };
            foreach (var renderer in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer.sharedMesh != null) paths.Add(AssetDatabase.GetAssetPath(renderer.sharedMesh));

            foreach (string path in paths.Where(path => !string.IsNullOrEmpty(path)).OrderBy(path => path, StringComparer.Ordinal))
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                    Add(clip);

            if (animator.runtimeAnimatorController != null)
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    Add(clip);
            return clips;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string folder = parts[0];
            foreach (string child in parts.Skip(1))
            {
                string next = folder + "/" + child;
                if (!AssetDatabase.IsValidFolder(next) && string.IsNullOrEmpty(AssetDatabase.CreateFolder(folder, child)))
                    throw new InvalidOperationException($"Không tạo được thư mục {next}.");
                folder = next;
            }
        }
    }
}
