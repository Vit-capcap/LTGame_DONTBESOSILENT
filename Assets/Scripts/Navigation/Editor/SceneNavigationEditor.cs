using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PressurePump.Navigation
{
    [CustomEditor(typeof(SceneNavigation))]
    public sealed class SceneNavigationEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (Application.isPlaying)
                return;

            if (GUILayout.Button("Bật Auth và MainHub trong Scene List"))
            {
                string auth = FindScene("auth", "Auth");
                string mainHub = FindScene("mainHub", "MainHub");
                if (auth == null || mainHub == null)
                    return;
                if (auth == mainHub)
                {
                    Debug.LogWarning("Auth và MainHub đang trỏ tới cùng một scene.", target);
                    return;
                }
                var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                Enable(scenes, auth);
                Enable(scenes, mainHub);
                EditorBuildSettings.scenes = scenes.ToArray();
                Debug.Log("Đã bật Auth và MainHub trong Scene List dùng chung. Nếu Build Profile có Scene List riêng, kiểm tra hai scene trong profile đó.", target);
            }
        }

        private string FindScene(string field, string label)
        {
            string name = serializedObject.FindProperty(field).stringValue.Trim().Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(name))
            {
                Debug.LogWarning($"Chưa đặt tên scene {label} trong SceneNavigation.", target);
                return null;
            }
            if (name.Contains("/"))
            {
                if (!Path.HasExtension(name))
                    name += ".unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(name) != null)
                    return name;
                Debug.LogWarning($"Không tìm thấy scene {name}.", target);
                return null;
            }

            name = Path.GetFileNameWithoutExtension(name);
            string found = null;
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (found != null)
                {
                    Debug.LogWarning($"Có nhiều scene tên {name}. Hãy nhập đường dẫn đầy đủ vào SceneNavigation.", target);
                    return null;
                }
                found = path;
            }

            if (found == null)
                Debug.LogWarning($"Không tìm thấy scene {name}.", target);
            return found;
        }

        private static void Enable(List<EditorBuildSettingsScene> scenes, string path)
        {
            int index = scenes.FindIndex(scene => scene.path == path);
            if (index < 0)
                scenes.Add(new EditorBuildSettingsScene(path, true));
            else if (!scenes[index].enabled)
                scenes[index] = new EditorBuildSettingsScene(path, true);
        }
    }
}
