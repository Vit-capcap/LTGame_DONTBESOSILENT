using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PressurePump.Items.EditorTools
{
    internal sealed class SharedItemCatalogLinkUpdater : AssetPostprocessor, IPreprocessBuildWithReport
    {
        private const string ResourcesFolder = SharedItemCatalogLink.SourceFolder + "/Resources";
        private const string LinkPath = ResourcesFolder + "/" + SharedItemCatalogLink.ResourceName + ".asset";

        public int callbackOrder => 0;

        [InitializeOnLoadMethod]
        private static void Initialize() => ScheduleRefresh();

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(from).Any(IsItemCatalogOrKeyArt))
                ScheduleRefresh();
        }

        private static bool IsItemCatalogOrKeyArt(string path)
        {
            return path.StartsWith("Assets/Art/Key/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/Prefabs/Keys/", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/ItemTaskCharaters.asset", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/ItemSupportCharaters.asset", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/ItemKeyCharaters.asset", StringComparison.OrdinalIgnoreCase);
        }

        private static void ScheduleRefresh()
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        public void OnPreprocessBuild(BuildReport report) => Refresh();

        [MenuItem("Tools/Pressure Pump/Đồng bộ ảnh và prefab chìa khóa")]
        private static void RelinkKeyArt()
        {
            Refresh();
            SharedItemCatalogLink.Resolve(out _, out _, out var keys);
            if (keys == null)
            {
                Debug.LogWarning("Chưa tìm thấy ItemKeyCharaters.asset trong Assets/Characters.");
                return;
            }
            Selection.activeObject = keys;
            EditorGUIUtility.PingObject(keys);
            var slots = new[] { keys.machine01, keys.machine02, keys.machine03 };
            var missing = Enumerable.Range(0, slots.Length)
                .Where(i => slots[i] == null || slots[i].icon == null || slots[i].prefab == null)
                .Select(i => (i + 1).ToString("00")).ToArray();
            if (missing.Length == 0)
                Debug.Log("Đã đồng bộ ảnh và prefab của ba chìa.", keys);
            else
                Debug.LogWarning($"Chìa {string.Join(", ", missing)} còn thiếu Icon hoặc Prefab. Gán asset trong Inspector nếu tên file khác tên mặc định.", keys);
        }

        private static void Refresh()
        {
            SharedItemCatalogLink.Resolve(out var tasks, out var support, out var keys);
            if (keys != null && keys.FillMissingProjectArt())
            {
                EditorUtility.SetDirty(keys);
                AssetDatabase.SaveAssetIfDirty(keys);
            }
            var link = AssetDatabase.LoadAssetAtPath<SharedItemCatalogLink>(LinkPath);
            if (link == null)
            {
                if (tasks == null && support == null && keys == null) return;
                if (!AssetDatabase.IsValidFolder(SharedItemCatalogLink.SourceFolder))
                    AssetDatabase.CreateFolder("Assets", "Characters");
                if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                    AssetDatabase.CreateFolder(SharedItemCatalogLink.SourceFolder, "Resources");
                if (System.IO.File.Exists(LinkPath))
                {
                    Debug.LogWarning("Danh mục vật phẩm: đường dẫn liên kết đã được dùng bởi asset khác. " + LinkPath);
                    return;
                }
                link = ScriptableObject.CreateInstance<SharedItemCatalogLink>();
                AssetDatabase.CreateAsset(link, LinkPath);
            }

            if (link.tasks == tasks && link.support == support && link.keys == keys) return;
            link.tasks = tasks;
            link.support = support;
            link.keys = keys;
            EditorUtility.SetDirty(link);
            AssetDatabase.SaveAssetIfDirty(link);
        }
    }
}
