using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.Hub;
using UnityEditor;
using UnityEngine;

namespace PressurePump.Player.EditorTools
{
    internal sealed class AnimationCharacterSetup : EditorWindow
    {
        private const string ClipCatalogFolder = "Assets/Characters/Resources";
        private const string ClipCatalogPath = ClipCatalogFolder + "/AnimationPlayerCharaters.asset";
        private static readonly (string field, string clip)[] Slots =
        {
            ("idle", "idle"), ("walk", "walk"), ("run", "run"), ("backward", "backward"),
            ("jumpStart", "jump_start"), ("jump", "jump_air"), ("jumpLand", "jump_land"),
            ("crouch", "crouch"), ("crouchWalk", "crouch_walk"), ("sit", "sit"),
            ("prone", "prone_idle"), ("crawl", "crawl"),
            ("pickUp", "pick_up"), ("hold", "hold_out"), ("drop", "drop"), ("throw", "throw"),
            ("flashlight", "hold_torch"), ("phone", "phone_call"), ("interact", "interact"),
            ("hurt", "hit_chest"), ("down", "down"), ("assist", "assist"), ("getUp", "get_up"), ("death", "death")
        };

        [SerializeField] private string id = "001";
        [SerializeField] private MainHubCharacterCatalog mainHub;
        [SerializeField] private GameObject model;
        [SerializeField] private GameObject supplemental;

        [MenuItem("Tools/Animation Player/Sửa Animator và gán clip theo ID")]
        private static void Open()
        {
            var window = GetWindow<AnimationCharacterSetup>("Gán clip nhân vật");
            if (window.mainHub == null)
                window.mainHub = MainHubCharacterCatalog.LoadDefault();
            if (Selection.activeObject is GameObject selected && EditorUtility.IsPersistent(selected))
                window.model = selected;
            if (window.supplemental == null)
            {
                const string name = "FactoryWorker-6-Animation-Bo-Sung";
                var paths = AssetDatabase.GetAllAssetPaths().Where(path =>
                    path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    Path.GetFileNameWithoutExtension(path) == name &&
                    AssetImporter.GetAtPath(path) is ModelImporter).ToArray();
                if (paths.Length == 1)
                    window.supplemental = AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            }
        }

        private void OnGUI()
        {
            id = EditorGUILayout.TextField("ID nhân vật", id);
            mainHub = (MainHubCharacterCatalog)EditorGUILayout.ObjectField("MainHub Characters", mainHub, typeof(MainHubCharacterCatalog), false);
            model = (GameObject)EditorGUILayout.ObjectField("Model hoặc prefab", model, typeof(GameObject), false);
            supplemental = (GameObject)EditorGUILayout.ObjectField("FBX clip bổ sung", supplemental, typeof(GameObject), false);
            EditorGUILayout.HelpBox("Công cụ nối model với ID và điền những ô clip còn trống. Nếu chọn FBX, Unity sẽ import lại dưới dạng Humanoid khi cần.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode ||
                model == null || mainHub == null || string.IsNullOrWhiteSpace(id)))
                if (GUILayout.Button("Áp dụng cho ID này")) Apply();
        }

        private void Apply()
        {
            try
            {
                string key = NormalizeId(id);
                var catalog = mainHub.CatalogSource;
                var character = catalog.Characters.FirstOrDefault(entry => entry != null && NormalizeId(entry.id) == key);
                if (character == null)
                    throw new InvalidOperationException($"MainHub Characters chưa có ID {key}.");

                string modelPath = AssetDatabase.GetAssetPath(model);
                string extraPath = supplemental != null ? AssetDatabase.GetAssetPath(supplemental) : null;
                var preparedModel = PrepareModel(modelPath);
                var animator = preparedModel.GetComponentsInChildren<Animator>(true).FirstOrDefault(HasHumanoidAvatar);
                if (animator == null)
                    throw new InvalidOperationException("Không tìm thấy Avatar Humanoid hợp lệ. Chọn file FBX gốc hoặc mở Rig → Configure để kiểm tra xương.");

                var clipSources = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
                AddClips(clipSources, modelPath);
                string avatarPath = AssetDatabase.GetAssetPath(animator.avatar);
                if (avatarPath != modelPath) AddClips(clipSources, avatarPath);
                if (animator.runtimeAnimatorController != null)
                    foreach (var clip in animator.runtimeAnimatorController.animationClips) AddClip(clipSources, clip);
                if (!string.IsNullOrEmpty(extraPath) && extraPath != modelPath && extraPath != avatarPath)
                {
                    PrepareModel(extraPath);
                    AddClips(clipSources, extraPath);
                }

                var animationCatalog = OpenAnimationCatalog();
                var serialized = new SerializedObject(animationCatalog);
                var rows = serialized.FindProperty("characters");
                var row = FindOrAddRow(rows, key);
                var linkedCatalog = serialized.FindProperty("characterCatalog");
                linkedCatalog.objectReferenceValue = catalog;

                int filled = 0;
                var missing = new List<string>();
                foreach (var slot in Slots)
                {
                    var property = row.FindPropertyRelative(slot.field);
                    if (property == null)
                        throw new InvalidOperationException("Cần cập nhật AnimationPlayerCharacters.cs lên bản 24 ô clip.");
                    if (property.objectReferenceValue != null) continue;
                    if (clipSources.TryGetValue(slot.clip, out var clip))
                    {
                        property.objectReferenceValue = clip;
                        filled++;
                    }
                    else missing.Add(slot.field);
                }

                Undo.RecordObject(catalog, "Gán model nhân vật");
                character.prefab = preparedModel;
                character.id = key;
                EditorUtility.SetDirty(catalog);
                serialized.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(animationCatalog);
                model = preparedModel;
                Selection.activeObject = animationCatalog;
                string message = $"ID {key} đã có model Humanoid. Đã gán thêm {filled} clip.";
                if (missing.Count > 0) message += "\nÔ còn trống: " + string.Join(", ", missing);
                EditorUtility.DisplayDialog("Animation Player", message, "Đóng");
            }
            catch (Exception error)
            {
                EditorUtility.DisplayDialog("Chưa thiết lập được nhân vật", error.Message, "Đóng");
            }
        }

        private static GameObject PrepareModel(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("Chọn asset model hoặc prefab trong Project.");
            if (AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                bool changed = false;
                if (importer.animationType != ModelImporterAnimationType.Human ||
                    importer.avatarSetup == ModelImporterAvatarSetup.NoAvatar)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    changed = true;
                }
                if (!importer.importAnimation)
                {
                    importer.importAnimation = true;
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new InvalidOperationException($"Không đọc được model tại {path}.");
            return asset;
        }

        private static bool HasHumanoidAvatar(Animator animator) =>
            animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman;

        private static void AddClips(Dictionary<string, AnimationClip> clips, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()) AddClip(clips, clip);
        }

        private static void AddClip(Dictionary<string, AnimationClip> clips, AnimationClip clip)
        {
            if (clip == null || clip.empty || clip.legacy || !clip.isHumanMotion ||
                clip.name.StartsWith("__preview__", StringComparison.Ordinal)) return;
            int split = Math.Max(clip.name.LastIndexOf('|'), clip.name.LastIndexOf(':'));
            string key = clip.name.Substring(split + 1).Trim().Replace(' ', '_');
            if (!clips.ContainsKey(key)) clips.Add(key, clip);
        }

        private static AnimationPlayerCharacters OpenAnimationCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(ClipCatalogPath);
            if (catalog != null) return catalog;
            if (File.Exists(ClipCatalogPath))
                throw new InvalidOperationException($"Asset tại {ClipCatalogPath} không phải AnimationPlayerCharacters.");

            var candidates = AssetDatabase.FindAssets("t:AnimationPlayerCharacters");
            if (candidates.Length > 1)
                throw new InvalidOperationException($"Có nhiều danh mục animation. Đưa danh mục đang dùng về {ClipCatalogPath} trước.");
            if (!AssetDatabase.IsValidFolder("Assets/Characters"))
                AssetDatabase.CreateFolder("Assets", "Characters");
            if (!AssetDatabase.IsValidFolder(ClipCatalogFolder))
                AssetDatabase.CreateFolder("Assets/Characters", "Resources");

            if (candidates.Length == 1)
            {
                string previousPath = AssetDatabase.GUIDToAssetPath(candidates[0]);
                if (previousPath.EndsWith("/Resources/AnimationPlayerCharaters.asset", StringComparison.Ordinal))
                    return AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(previousPath);
                if (!AssetDatabase.CopyAsset(previousPath, ClipCatalogPath))
                    throw new InvalidOperationException($"Không sao chép được danh mục từ {previousPath}.");
                return AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(ClipCatalogPath);
            }

            catalog = CreateInstance<AnimationPlayerCharacters>();
            AssetDatabase.CreateAsset(catalog, ClipCatalogPath);
            return catalog;
        }

        private static SerializedProperty FindOrAddRow(SerializedProperty rows, string key)
        {
            for (int i = 0; i < rows.arraySize; i++)
            {
                var candidate = rows.GetArrayElementAtIndex(i);
                if (NormalizeId(candidate.FindPropertyRelative("characterId").stringValue) == key) return candidate;
            }

            int index = rows.arraySize++;
            var row = rows.GetArrayElementAtIndex(index);
            row.FindPropertyRelative("characterId").stringValue = key;
            foreach (var slot in Slots)
            {
                var property = row.FindPropertyRelative(slot.field);
                if (property != null) property.objectReferenceValue = null;
            }
            return row;
        }

        private static string NormalizeId(string source)
        {
            string value = source?.Trim() ?? "";
            return value.Equals("base", StringComparison.OrdinalIgnoreCase) ? "001" :
                int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number)
                    ? number.ToString("D3", System.Globalization.CultureInfo.InvariantCulture)
                    : value;
        }
    }
}
