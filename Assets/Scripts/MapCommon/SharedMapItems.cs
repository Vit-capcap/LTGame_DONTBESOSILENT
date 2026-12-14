using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Items
{
    internal static class SharedMapItems
    {
        internal static readonly string[] TaskIds = { "mission1", "mission2", "mission3", "mission4", "mission5", "mission6" };
        internal static readonly string[] EquipmentIds = { "flashlight", "phone", "stick", "slippers", "map" };

        private static ItemTaskCharaters tasks;
        private static ItemSupportCharaters support;
        private static ItemKeyCharaters keys;
        private static bool loaded;
        private const string KeyResourcePath = "KeyVariants/";
        private static readonly GameObject[] builtInKeyModels = new GameObject[4];
        private static readonly Sprite[] builtInKeyIcons = new Sprite[4];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            loaded = false;
            tasks = null;
            support = null;
            keys = null;
            Array.Clear(builtInKeyModels, 0, builtInKeyModels.Length);
            Array.Clear(builtInKeyIcons, 0, builtInKeyIcons.Length);
        }

        private static void Load()
        {
            if (Application.isPlaying && loaded) return;
            SharedItemCatalogLink.Resolve(out tasks, out support, out keys);
            loaded = true;
        }

        internal static SharedItemDefinition Find(string id) => Find(id, 0);

        internal static SharedItemDefinition Find(string id, int keyIndex)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            id = id.Trim();
            Load();
            if (Same(id, "key")) return keys != null ? keys.DefinitionFor(keyIndex) : null;
            if (keys != null)
                for (int i = 1; i <= 3; i++)
                {
                    var indexedKey = keys.DefinitionFor(i);
                    if (indexedKey != null && Same(indexedKey.id, id)) return indexedKey;
                }
            var entries = Array.Exists(TaskIds, task => Same(task, id))
                ? (tasks != null ? tasks.items : null)
                : (support != null ? support.items : null);
            return entries == null ? null : Array.Find(entries, entry => entry != null && Same(entry.id, id));
        }

        internal const float PickupLabelDistance = 6f;

        internal static string PickupName(string id, string fallback)
        {
            var definition = Find(id);
            return !string.IsNullOrWhiteSpace(definition?.label) ? definition.label : fallback;
        }

        internal static string DisplayName(RoomItem item, string fallback)
        {
            if (Same(item.kind, "key")) return KeyName(item.keyIndex, fallback);
            string name = PickupName(item.kind, fallback);
            if (Same(item.kind, "coin") && item.amount > 0) return $"{name} (+{item.amount})";
            return name;
        }

        internal static string KeyName(int keyIndex, string fallback, SharedItemDefinition definition = null)
        {
            definition ??= Find("key", keyIndex);
            string label = string.IsNullOrWhiteSpace(definition?.label) ? fallback : definition.label.Trim();
            if (keyIndex < 1 || keyIndex > 3) return label;
            string number = keyIndex.ToString("00");
            return label != null && label.EndsWith(" " + number, StringComparison.Ordinal) ? label : $"{label} {number}";
        }

        internal static Sprite BuiltInKeyIcon(int keyIndex)
        {
            if (keyIndex < 1 || keyIndex > 3) return null;
#if UNITY_EDITOR
            var projectIcon = ItemKeyCharaters.FindProjectKeyIcon(keyIndex);
            if (projectIcon != null) return projectIcon;
#endif
            if (keyIndex == 1) return null;
            if (builtInKeyIcons[keyIndex] == null)
                builtInKeyIcons[keyIndex] = Resources.Load<Sprite>($"{KeyResourcePath}ImgKey{keyIndex:00}");
            return builtInKeyIcons[keyIndex];
        }

        internal static GameObject BuiltInKeyPrefab(int keyIndex)
        {
            if (keyIndex < 1 || keyIndex > 3) return null;
#if UNITY_EDITOR
            var projectPrefab = ItemKeyCharaters.FindProjectKeyPrefab(keyIndex);
            if (projectPrefab != null) return projectPrefab;
#endif
            if (keyIndex == 1) return null;
            if (builtInKeyModels[keyIndex] == null)
                builtInKeyModels[keyIndex] = Resources.Load<GameObject>($"{KeyResourcePath}Key{keyIndex:00}");
            return builtInKeyModels[keyIndex];
        }

        internal static Sprite KeyIcon(int keyIndex, Sprite fallback, SharedItemDefinition definition = null)
        {
            definition ??= Find("key", keyIndex);
            return definition?.icon != null ? definition.icon : BuiltInKeyIcon(keyIndex) ?? fallback;
        }

        internal static bool Same(string a, string b) =>
            string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

        internal static bool TaskEnabled(bool fallback)
        {
            Load();
            if (tasks == null || tasks.spawnMode == ItemTaskCharaters.SpawnMode.UseMapDefaults) return fallback;
            return tasks.spawnMode == ItemTaskCharaters.SpawnMode.Enabled;
        }

        internal static int Count(string id, int fallback, int limit)
        {
            var entry = Find(id);
            return Mathf.Clamp(entry != null && entry.count >= 0 ? entry.count : fallback, 0, limit);
        }

        internal static GameObject Chest(GameObject fallback)
        {
            Load();
            return keys != null && keys.chestPrefab != null ? keys.chestPrefab : fallback;
        }

        internal static T Resolve<T>(string id, T baseline, Dictionary<string, T> cache, int keyIndex = 0)
            where T : SharedItemDefinition, new()
        {
            var shared = Find(id, keyIndex);
            if (shared == null) return baseline;
            bool indexed = Same(id, "key") && keyIndex >= 1 && keyIndex <= 3;
            string cacheKey = indexed ? $"{id}:{keyIndex}" : id;
            if (!cache.TryGetValue(cacheKey, out var result)) cache[cacheKey] = result = new T();
            result.id = id;
            result.label = string.IsNullOrWhiteSpace(shared.label) ? baseline?.label ?? id : shared.label;
            result.prefab = shared.prefab != null ? shared.prefab : baseline?.prefab;
            result.icon = shared.icon != null ? shared.icon : baseline?.icon;
            result.materialOverride = shared.materialOverride != null ? shared.materialOverride : baseline?.materialOverride;
            result.size = shared.size > 0f ? shared.size : baseline?.size ?? 1f;
            result.heightOffset = shared.overrideHeight ? shared.heightOffset : baseline?.heightOffset ?? 0f;
            result.color = shared.tintPrefab ? shared.color : baseline?.color ?? shared.color;
            result.tintPrefab = shared.tintPrefab || baseline?.tintPrefab == true;
            result.count = shared.count >= 0 ? shared.count : baseline?.count ?? 0;
            if (indexed)
            {
                if (shared.prefab == null) result.prefab = BuiltInKeyPrefab(keyIndex) ?? result.prefab;
                result.icon = KeyIcon(keyIndex, result.icon, shared);
                result.color = shared.color;
                result.tintPrefab = shared.tintPrefab;
            }
            return result;
        }

        internal static RoundContent.Item ResolveRoomItem(string id, RoundContent.Item baseline,
            Dictionary<string, RoundContent.Item> cache)
        {
            var shared = Find(id);
            if (shared == null) return baseline;
            if (!cache.TryGetValue(id, out var result))
                cache[id] = result = new RoundContent.Item(id, id, shared.color);
            result.label = string.IsNullOrWhiteSpace(shared.label) ? baseline?.label ?? id : shared.label;
            result.prefab = shared.prefab != null ? shared.prefab : baseline?.prefab;
            result.icon = shared.icon != null ? shared.icon : baseline?.icon;
            result.materialOverride = shared.materialOverride != null ? shared.materialOverride : baseline?.materialOverride;
            result.size = shared.size > 0f ? shared.size : baseline?.size ?? .45f;
            result.color = shared.tintPrefab ? shared.color : baseline?.color ?? shared.color;
            result.tintPrefab = shared.tintPrefab || baseline?.tintPrefab == true;
            result.count = shared.count >= 0 ? shared.count : baseline?.count ?? 0;
            result.value = baseline?.value ?? 1;
            return result;
        }

        internal static bool TryCreatePickup(GameObject prefab, Transform parent, Vector3 up, float scale,
            Material material, Color? tint)
        {
            if (prefab == null) return false;
            var model = UnityEngine.Object.Instantiate(prefab, parent, false);
            model.SetActive(true);
            model.transform.localScale *= scale;
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            var renderers = model.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !r.forceRenderingOff).ToArray();
            if (renderers.Length == 0)
            {
                model.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(model);
                else UnityEngine.Object.DestroyImmediate(model);
                return false;
            }

            Vector3 absoluteUp = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
            float bottom = renderers.Min(r => Vector3.Dot(r.bounds.center, up) - Vector3.Dot(r.bounds.extents, absoluteUp));
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                if (material != null) renderer.sharedMaterial = material;
            }
            model.transform.position += Vector3.ProjectOnPlane(parent.position - bounds.center, up) +
                up * (Vector3.Dot(parent.position, up) - .20f - bottom);
            if (tint.HasValue)
            {
                var properties = new MaterialPropertyBlock();
                foreach (var renderer in renderers)
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetColor("_BaseColor", tint.Value);
                    properties.SetColor("_Color", tint.Value);
                    properties.SetColor("_MapTint", tint.Value);
                    renderer.SetPropertyBlock(properties);
                }
            }
            return true;
        }
    }
}
