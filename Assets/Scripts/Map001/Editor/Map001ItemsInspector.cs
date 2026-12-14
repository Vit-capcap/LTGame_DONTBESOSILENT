using System;
using PressurePump.Items;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PressurePump.MapOne
{
    [CustomEditor(typeof(Map001Items))]
    internal sealed class Map001ItemsInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            SharedItemCatalogLink.Resolve(out var tasks, out var support, out var keys);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Danh mục dùng chung", EditorStyles.boldLabel);
            AssetRow("Nhiệm vụ", tasks, "ItemTaskCharaters");
            AssetRow("Hỗ trợ", support, "ItemSupportCharaters");
            AssetRow("Chìa khóa", keys, "ItemKeyCharaters");

            if (tasks == null || support == null || keys == null)
                EditorGUILayout.HelpBox("Thiếu asset dùng chung. Kiểm tra Assets/Characters và tên của ba asset.", MessageType.Warning);

            var itemSource = (Map001Items)target;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Cập nhật Item từ 3 asset"))
                {
                    var stage = itemSource.GetComponent<Map001Stage>();
                    if (stage != null && stage.HasSystems) stage.RefreshItemPreview();
                    SceneView.RepaintAll();
                    EditorApplication.QueuePlayerLoopUpdate();
                }
                if (tasks != null && support != null && keys != null &&
                    GUILayout.Button("Chép dữ liệu Map001 cũ vào ô còn trống"))
                    CopyLegacy(itemSource, tasks, support, keys);
            }
        }

        private static void AssetRow(string label, Object asset, string filename)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField(label, asset, typeof(ScriptableObject), false);
                using (new EditorGUI.DisabledScope(asset == null))
                    if (GUILayout.Button("Mở", GUILayout.Width(48)))
                    {
                        Selection.activeObject = asset;
                        EditorGUIUtility.PingObject(asset);
                    }
            }
            string path = asset != null ? AssetDatabase.GetAssetPath(asset) :
                $"{SharedItemCatalogLink.SourceFolder}/{filename}.asset";
            EditorGUILayout.LabelField(path, EditorStyles.miniLabel);
        }

        private static void CopyLegacy(Map001Items items, ItemTaskCharaters tasks, ItemSupportCharaters support, ItemKeyCharaters keys)
        {
            if (!EditorUtility.DisplayDialog("Chép cấu hình cũ",
                "Điền các ô prefab, icon, material và số lượng còn trống vào ba danh mục dùng chung. Các map sẽ cùng đọc dữ liệu đã chép.",
                "Chép dữ liệu", "Hủy")) return;

            var old = new SerializedObject(items);
            var entries = old.FindProperty("items");
            if (entries == null) return;
            Undo.RecordObjects(new Object[] { tasks, support, keys }, "Chép vật phẩm Map001 vào danh mục");

            for (int i = 0; i < entries.arraySize; i++)
            {
                var row = entries.GetArrayElementAtIndex(i);
                string id = row.FindPropertyRelative("id").stringValue?.Trim();
                if (string.IsNullOrEmpty(id)) continue;

                var destination = string.Equals(id, "key", StringComparison.OrdinalIgnoreCase) ? keys.key :
                    Find(tasks.items, id) ?? Find(support.items, id);
                if (destination == null) continue;

                if (destination.prefab == null)
                    destination.prefab = row.FindPropertyRelative("prefab").objectReferenceValue as GameObject;
                if (destination.icon == null)
                    destination.icon = row.FindPropertyRelative("icon").objectReferenceValue as Sprite;
                if (destination.materialOverride == null)
                    destination.materialOverride = row.FindPropertyRelative("materialOverride").objectReferenceValue as Material;
                if (destination.size <= 0f)
                    destination.size = row.FindPropertyRelative("size").floatValue;
                if (destination.count < 0 && !string.Equals(id, "key", StringComparison.OrdinalIgnoreCase))
                    destination.count = string.Equals(id, "coin", StringComparison.OrdinalIgnoreCase)
                        ? old.FindProperty("coinCount").intValue : row.FindPropertyRelative("count").intValue;
            }
            if (keys.chestPrefab == null)
                keys.chestPrefab = old.FindProperty("chestPrefab")?.objectReferenceValue as GameObject;
            if (tasks.spawnMode == ItemTaskCharaters.SpawnMode.UseMapDefaults && old.FindProperty("spawnSideMissionItems").boolValue)
                tasks.spawnMode = ItemTaskCharaters.SpawnMode.Enabled;

            foreach (var asset in new Object[] { tasks, support, keys })
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
            var stage = items.GetComponent<Map001Stage>();
            if (stage != null && stage.HasSystems) stage.RefreshItemPreview();
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private static SharedItemDefinition Find(SharedItemDefinition[] list, string id) =>
            list == null ? null : Array.Find(list, row => row != null &&
                string.Equals(row.id?.Trim(), id, StringComparison.OrdinalIgnoreCase));
    }
}
