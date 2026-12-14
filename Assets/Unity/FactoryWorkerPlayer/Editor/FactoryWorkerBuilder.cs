using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.Player;
using UnityEditor;
using UnityEngine;

namespace PressurePump.WorkerTools
{
    internal static class FactoryWorkerBuilder
    {
        private const string Menu = "Tools/Factory Worker/Tao prefab MainHub va Player";
        private static readonly string[] Required =
        {
            "idle", "walk", "run", "crouch", "crouch_walk", "jump_start", "jump_air", "jump_land"
        };

        [MenuItem(Menu)]
        internal static void Build()
        {
            GameObject source = Selection.activeObject as GameObject;
            if (source == null || !EditorUtility.IsPersistent(source))
            {
                EditorUtility.DisplayDialog("Factory Worker",
                    "Chọn prefab do Poly Molly tạo trong cửa sổ Project rồi bấm lại menu này.", "OK");
                return;
            }

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string folder = Path.GetDirectoryName(sourcePath).Replace('\\', '/');
            if (!(folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                EditorUtility.DisplayDialog("Factory Worker", "Hãy import gói PolyMolly vào Assets trước.", "OK");
                return;
            }

            var sourceAnimator = source.GetComponentInChildren<Animator>(true);
            if (sourceAnimator == null || sourceAnimator.avatar == null || !sourceAnimator.avatar.isHuman || !sourceAnimator.avatar.isValid)
            {
                EditorUtility.DisplayDialog("Factory Worker",
                    "Chọn prefab Poly Molly có Avatar Humanoid hợp lệ. Nếu chưa có prefab, chạy Tools > Poly Molly > Rebuild prefabs.", "OK");
                return;
            }

            var clips = new List<AnimationClip>();
            string matchingModel = $"{folder}/{Path.GetFileNameWithoutExtension(sourcePath)}.fbx";
            var modelPaths = File.Exists(matchingModel) ? new[] { matchingModel } : Directory.GetFiles(folder, "*.fbx");
            foreach (string modelPath in modelPaths)
                clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(modelPath.Replace('\\', '/')).OfType<AnimationClip>());

            var byName = clips.Where(clip => !clip.name.StartsWith("__preview__") && !clip.legacy)
                .GroupBy(clip => ClipId(clip.name), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var missing = Required.Where(id => !byName.ContainsKey(id)).ToArray();
            if (missing.Length > 0)
            {
                EditorUtility.DisplayDialog("Factory Worker",
                    "Thiếu clip trong FBX cạnh prefab: " + string.Join(", ", missing), "OK");
                return;
            }

            var motions = byName.OrderBy(pair => pair.Key).Select(pair =>
                new WorkerAnimations.Motion { id = pair.Key, clip = pair.Value }).ToArray();
            string hubPath = CreatePrefab(source, motions, folder, false);
            string playerPath = CreatePrefab(source, motions, folder, true);
            AssetDatabase.SaveAssets();
            Selection.objects = new UnityEngine.Object[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>(hubPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(playerPath)
            };
            Debug.Log($"Factory Worker: tạo 2 prefab từ {motions.Length} clip.\n{hubPath}\n{playerPath}");
        }

        private static string ClipId(string label)
        {
            int separator = Math.Max(label.LastIndexOf('|'), label.LastIndexOf(':'));
            return label.Substring(separator + 1).Trim().ToLowerInvariant().Replace(' ', '_');
        }

        private static string CreatePrefab(GameObject source, WorkerAnimations.Motion[] motions, string folder, bool gameplay)
        {
            string label = gameplay ? "FactoryWorker_Player" : "FactoryWorker_MainHub";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{label}.prefab");
            var root = new GameObject(label);
            try
            {
                var pivot = new GameObject("Worker model pivot").transform;
                pivot.SetParent(root.transform, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, pivot);
                var animator = model.GetComponentInChildren<Animator>(true);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                }

                var animations = root.AddComponent<WorkerAnimations>();
                animations.Configure(animator, pivot, motions);
                if (gameplay)
                {
                    var body = root.AddComponent<CharacterController>();
                    body.radius = 0.30f;
                    body.height = 1.80f;
                    body.center = Vector3.up * 0.90f;
                    body.skinWidth = 0.035f;
                    body.stepOffset = 0.23f;
                    body.minMoveDistance = 0;

                    var cameraObject = new GameObject("Worker Camera");
                    cameraObject.transform.SetParent(root.transform, false);
                    cameraObject.transform.localPosition = new Vector3(0.35f, 1.55f, -3.5f);
                    cameraObject.tag = "MainCamera";
                    var camera = cameraObject.AddComponent<Camera>();
                    camera.fieldOfView = 65;
                    camera.nearClipPlane = 0.07f;
                    cameraObject.AddComponent<AudioListener>();

                    root.AddComponent<WorkerMotor>().Configure(animations, camera);
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
