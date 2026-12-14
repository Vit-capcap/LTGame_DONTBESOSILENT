using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PressurePump.Rooms
{
    internal static class SetupLobby
    {
        private const string ContentPath = global::PressurePump.Rooms.RoundContent.AssetPath;

        [MenuItem("Tools/Pressure Pump/Thiết lập phòng chờ 3D")]
        private static void Prepare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var settings = AssetDatabase.LoadAssetAtPath<RoundContent>(ContentPath);
            if (settings == null)
            {
                const string root = "Assets/Scripts/Rooms";
                if (!AssetDatabase.IsValidFolder(root + "/Resources")) AssetDatabase.CreateFolder(root, "Resources");
                settings = ScriptableObject.CreateInstance<RoundContent>();
                AssetDatabase.CreateAsset(settings, ContentPath);
            }

            RoomScreens previewTarget = null;
            string lobbyPath = FindScene(SceneNavigation.SceneName(GameScene.Lobby));
            if (string.IsNullOrEmpty(lobbyPath))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
                string configuredName = SceneNavigation.SceneName(GameScene.Lobby)?.Trim().Replace('\\', '/');
                if (string.IsNullOrWhiteSpace(configuredName) || configuredName.Contains("/") && !configuredName.StartsWith("Assets/"))
                {
                    Debug.LogError("Hãy đặt tên hoặc đường dẫn scene Lobby hợp lệ trong SceneNavigation.");
                    return;
                }
                lobbyPath = configuredName.Contains("/") ? configuredName : "Assets/Scenes/" + configuredName;
                if (!lobbyPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) lobbyPath += ".unity";
                if (File.Exists(lobbyPath) || !AssetDatabase.IsValidFolder(Path.GetDirectoryName(lobbyPath).Replace('\\', '/')))
                {
                    Debug.LogError("Không xác định được đường dẫn Lobby duy nhất. Kiểm tra SceneNavigation.");
                    return;
                }
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var controller = new GameObject("Lobby");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(controller, scene);
                var screen = controller.AddComponent<RoomScreens>();
                if (!EditorSceneManager.SaveScene(scene, lobbyPath))
                {
                    EditorSceneManager.CloseScene(scene, true);
                    Debug.LogError("Không lưu được scene Lobby.");
                    return;
                }
                if (RoomScreensEditor.Build(screen, focus: false))
                    EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
            else
            {
                var scene = EditorSceneManager.GetSceneByPath(lobbyPath);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(lobbyPath, OpenSceneMode.Additive);
                var screen = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RoomScreens>(true))
                    .FirstOrDefault(candidate => !candidate.results);
                if (screen == null)
                {
                    var controller = new GameObject("Lobby");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(controller, scene);
                    screen = Undo.AddComponent<RoomScreens>(controller);
                    EditorSceneManager.MarkSceneDirty(scene);
                }

                RoomScreensEditor.Build(screen, focus: false);
                if (opened && scene.isDirty) EditorSceneManager.SaveScene(scene);
                if (!opened) previewTarget = screen;
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            var included = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            EnableScene(lobbyPath, included);
            foreach (var id in new[] { GameScene.Auth, GameScene.MainHub, GameScene.Map001, GameScene.Map002, GameScene.Map003, GameScene.Result })
            {
                string path = FindScene(SceneNavigation.SceneName(id));
                if (path != null) EnableScene(path, included);
                else Debug.LogWarning($"Kiểm tra tên scene {id} trong asset SceneNavigation.");
            }
            EditorBuildSettings.scenes = included.ToArray();
            AssetDatabase.SaveAssets();
            if (previewTarget != null && previewTarget.BakedLobby != null) RoomScreensEditor.Focus(previewTarget);
            else
            {
                Selection.activeObject = settings;
                EditorGUIUtility.PingObject(settings);
            }
            Debug.Log("Đã chuẩn bị Lobby. Mở Scene Lobby để xem phòng 3D. Nếu scene đang mở, lưu lại để giữ bố cục.", settings);
        }

        private static void EnableScene(string path, List<EditorBuildSettingsScene> scenes)
        {
            int index = scenes.FindIndex(scene => scene.path == path);
            if (index < 0) scenes.Add(new EditorBuildSettingsScene(path, true));
            else if (!scenes[index].enabled) scenes[index] = new EditorBuildSettingsScene(path, true);
        }

        private static string FindScene(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Replace('\\', '/').Trim();
            if (name.Contains("/"))
            {
                string path = Path.HasExtension(name) ? name : name + ".unity";
                return AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null ? path : null;
            }

            var exact = AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath).Where(path =>
                string.Equals(Path.GetFileNameWithoutExtension(path), Path.GetFileNameWithoutExtension(name),
                    StringComparison.OrdinalIgnoreCase)).ToArray();
            if (exact.Length > 1)
                Debug.LogWarning($"Có nhiều scene tên {name}. Hãy ghi đường dẫn đầy đủ vào SceneNavigation.");
            return exact.Length == 1 ? exact[0] : null;
        }
    }
}
