using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.Hub;
using UnityEditor;
using UnityEngine;

namespace PressurePump.Player.EditorTools
{
    internal static class AnimationBatchSetup
    {
        private const string Menu = "Tools/Animation Player/Cập nhật 24 clip cho tất cả nhân vật";
        private const string ResourcesFolder = "Assets/Characters/Resources";
        private const string CatalogPath = ResourcesFolder + "/AnimationPlayerCharaters.asset";
        private const string LinkPath = ResourcesFolder + "/PlayerAnimationCatalogReference.asset";

        private static readonly (string original, string supplement)[] Families =
        {
            ("factory-worker-f_uwa72q", "FactoryWorker-6-Animation-Bo-Sung"),
            ("luthier_oz06fk", "Luthier-13-Animation-Bo-Sung"),
            ("count_mfngbx", "Count-15-Animation-Bo-Sung"),
            ("camper-f_wlt8at", "Camper-6-Animation-Bo-Sung")
        };

        private static readonly (string field, string clip, bool loop)[] Slots =
        {
            ("idle", "idle", true), ("walk", "walk", true), ("run", "run", true), ("backward", "backward", true),
            ("jumpStart", "jump_start", false), ("jump", "jump_air", true), ("jumpLand", "jump_land", false),
            ("crouch", "crouch", true), ("crouchWalk", "crouch_walk", true), ("sit", "sit", true),
            ("prone", "prone_idle", true), ("crawl", "crawl", true),
            ("pickUp", "pick_up", false), ("hold", "hold_out", false), ("drop", "drop", false), ("throw", "throw", false),
            ("flashlight", "hold_torch", true), ("phone", "phone_call", true), ("interact", "interact", false),
            ("hurt", "hit_chest", false), ("down", "down", true), ("assist", "assist", false),
            ("getUp", "get_up", false), ("death", "death", false)
        };

        [MenuItem(Menu, true)]
        private static bool Validate() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        private static void Run()
        {
            try
            {
                var animationCatalog = GetAnimationCatalog();
                var animationData = new SerializedObject(animationCatalog);
                var hubProperty = animationData.FindProperty("characterCatalog");
                var mainHub = hubProperty.objectReferenceValue as MainHubCharacterCatalog;
                if (mainHub == null) mainHub = MainHubCharacterCatalog.LoadDefault();
                if (mainHub == null) throw new InvalidOperationException("Gán MainHubCharacters vào ô Character Catalog trước.");

                var mainSource = mainHub.CatalogSource;
                var fbxPaths = AssetDatabase.GetAllAssetPaths().Where(path =>
                    path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToArray();

                var prepared = new HashSet<string>(StringComparer.Ordinal);
                var report = new List<string>();
                foreach (var character in mainSource.Characters)
                {
                    if (character == null || string.IsNullOrWhiteSpace(character.id)) continue;
                    string id = character.id.Trim();
                    try
                    {
                        report.Add(FillCharacter(id, character.prefab, animationCatalog, fbxPaths, prepared));
                    }
                    catch (Exception error)
                    {
                        report.Add($"{id} · {error.Message}");
                    }
                }
                if (report.Count == 0) throw new InvalidOperationException("MainHubCharacters chưa có nhân vật.");

                animationData.Update();
                hubProperty.objectReferenceValue = mainSource;
                animationData.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(animationCatalog);
                SetRuntimeCatalog(animationCatalog);
                Selection.activeObject = animationCatalog;
                string summary = string.Join("\n", report);
                Debug.Log("Animation Player\n" + summary, animationCatalog);
                EditorUtility.DisplayDialog("Kết quả cập nhật animation", summary, "Đóng");
            }
            catch (Exception error)
            {
                Debug.LogError("Animation Player · " + error.Message);
                EditorUtility.DisplayDialog("Chưa cập nhật animation", error.Message, "Đóng");
            }
        }

        private static string FillCharacter(string id, GameObject prefab, AnimationPlayerCharacters catalog,
            string[] fbxPaths, HashSet<string> prepared)
        {
            if (prefab == null) throw new InvalidOperationException("Ô Prefab trong MainHubCharacters đang trống.");
            string modelPath = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(modelPath))
                throw new InvalidOperationException("Prefab cần là asset trong Project.");

            string[] modelCandidates = fbxPaths.Contains(modelPath) ? new[] { modelPath } :
                AssetDatabase.GetDependencies(modelPath, true).Where(path => fbxPaths.Contains(path)).ToArray();
            var baseModel = modelCandidates.Length == 1 ? modelCandidates[0] :
                modelCandidates.FirstOrDefault(path => Families.Any(family => Matches(path, family.original)));

            if (!string.IsNullOrEmpty(baseModel) && prepared.Add(baseModel)) ConfigureImport(baseModel);

            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var animator = imported != null ? imported.GetComponentsInChildren<Animator>(true).FirstOrDefault(candidate =>
                candidate.avatar != null && candidate.avatar.isHuman && candidate.avatar.isValid) : null;
            if (animator == null)
                throw new InvalidOperationException($"Cần Animator với Avatar Humanoid hợp lệ trên {modelPath}.");

            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(baseModel)) ReadClips(baseModel, clips);
            if (animator.runtimeAnimatorController != null)
                foreach (var clip in animator.runtimeAnimatorController.animationClips) AddClip(clip, clips);

            var familySource = Families.FirstOrDefault(family => !string.IsNullOrEmpty(baseModel) && Matches(baseModel, family.original));
            if (familySource.supplement != null)
            {
                var extras = fbxPaths.Where(path => Matches(path, familySource.supplement)).ToArray();
                if (extras.Length > 1)
                    throw new InvalidOperationException($"Có nhiều FBX tên {familySource.supplement}. Cần một file cho bộ clip bổ sung.");
                if (extras.Length == 1)
                {
                    if (prepared.Add(extras[0])) ConfigureImport(extras[0]);
                    ReadClips(extras[0], clips);
                }
            }

            var serialized = new SerializedObject(catalog);
            var rows = serialized.FindProperty("characters");
            var row = GetRow(rows, id);
            var missing = new List<string>();
            foreach (var slot in Slots)
            {
                var property = row.FindPropertyRelative(slot.field);
                if (property == null) throw new InvalidOperationException("Cần AnimationPlayerCharacters.cs có đủ 24 ô.");
                if (IsUsable(property.objectReferenceValue as AnimationClip)) continue;
                if (clips.TryGetValue(slot.clip, out var clip))
                    property.objectReferenceValue = clip;
                else
                    missing.Add(slot.field);
            }
            serialized.ApplyModifiedProperties();
            return missing.Count == 0 ? $"{id} · Humanoid, đủ 24/24 clip" :
                $"{id} · {24 - missing.Count}/24 clip. Thiếu: {string.Join(", ", missing)}";
        }

        private static void ConfigureImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return;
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

            var existing = importer.clipAnimations;
            var imported = existing.Length > 0 ? existing : importer.defaultClipAnimations;
            var keep = new List<ModelImporterClipAnimation>(imported.Length);
            foreach (var take in imported)
            {
                string key = ClipKey(take.name);
                if (take.lastFrame <= take.firstFrame && (key == "tpose" || key == "relaxed"))
                {
                    changed = true;
                    continue;
                }
                int slot = Array.FindIndex(Slots, entry => entry.clip == key);
                if (slot >= 0 && take.loopTime != Slots[slot].loop)
                {
                    take.loopTime = Slots[slot].loop;
                    changed = true;
                }
                keep.Add(take);
            }

            if (!changed) return;
            if (keep.Count > 0) importer.clipAnimations = keep.ToArray();
            importer.SaveAndReimport();
        }

        private static bool Matches(string path, string name)
        {
            string stem = Path.GetFileNameWithoutExtension(path);
            return stem.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                (stem.StartsWith(name + "(", StringComparison.OrdinalIgnoreCase) && stem.EndsWith(")", StringComparison.Ordinal));
        }

        private static string ClipKey(string name)
        {
            int separator = Math.Max(name.LastIndexOf('|'), name.LastIndexOf(':'));
            return name.Substring(separator + 1).Trim().ToLowerInvariant().Replace(' ', '_');
        }

        private static bool IsUsable(AnimationClip clip) =>
            clip != null && clip.isHumanMotion && !clip.legacy && !clip.empty && clip.length > 0f;

        private static void ReadClips(string path, Dictionary<string, AnimationClip> clips)
        {
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()) AddClip(clip, clips);
        }

        private static void AddClip(AnimationClip clip, Dictionary<string, AnimationClip> clips)
        {
            if (!IsUsable(clip) || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) return;
            string key = ClipKey(clip.name);
            if (!clips.ContainsKey(key)) clips.Add(key, clip);
        }

        private static SerializedProperty GetRow(SerializedProperty rows, string id)
        {
            string Key(string value) => int.TryParse(value?.Trim(), out int number) ? number.ToString("D3") : value?.Trim();
            for (int i = 0; i < rows.arraySize; i++)
            {
                var old = rows.GetArrayElementAtIndex(i);
                if (Key(old.FindPropertyRelative("characterId").stringValue) == Key(id)) return old;
            }

            int index = rows.arraySize++;
            var row = rows.GetArrayElementAtIndex(index);
            row.FindPropertyRelative("characterId").stringValue = Key(id);
            foreach (var slot in Slots)
            {
                var clip = row.FindPropertyRelative(slot.field);
                if (clip != null) clip.objectReferenceValue = null;
            }
            return row;
        }

        private static AnimationPlayerCharacters GetAnimationCatalog()
        {
            if (Selection.activeObject is AnimationPlayerCharacters selected) return selected;
            var canonical = AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(CatalogPath);
            if (canonical != null) return canonical;
            var matches = AssetDatabase.FindAssets("t:AnimationPlayerCharacters", new[] { "Assets" });
            if (matches.Length == 1)
                return AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(AssetDatabase.GUIDToAssetPath(matches[0]));
            throw new InvalidOperationException("Chọn AnimationPlayerCharaters.asset trong Project rồi chạy menu.");
        }

        private static void SetRuntimeCatalog(AnimationPlayerCharacters catalog)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Characters")) AssetDatabase.CreateFolder("Assets", "Characters");
            if (!AssetDatabase.IsValidFolder(ResourcesFolder)) AssetDatabase.CreateFolder("Assets/Characters", "Resources");
            var link = AssetDatabase.LoadAssetAtPath<AnimationPlayerCatalogReference>(LinkPath);
            if (link == null)
            {
                if (File.Exists(LinkPath)) throw new InvalidOperationException($"Không thể tạo liên kết tại {LinkPath}.");
                link = ScriptableObject.CreateInstance<AnimationPlayerCatalogReference>();
                AssetDatabase.CreateAsset(link, LinkPath);
            }
            if (link.catalog == catalog) return;
            Undo.RecordObject(link, "Chọn danh mục animation trong trận");
            link.catalog = catalog;
            EditorUtility.SetDirty(link);
            AssetDatabase.SaveAssetIfDirty(link);
        }
    }
}
