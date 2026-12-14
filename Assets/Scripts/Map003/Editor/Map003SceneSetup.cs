using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.Navigation;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Map003SceneSetup
{
    private const string Menu = "Tools/Pressure Pump/Map003/Kết nối scene với Lobby và Result";

    [MenuItem(Menu)]
    private static void ConnectFromMenu() => Connect(SceneManager.GetActiveScene());

    internal static void Connect(Scene scene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
            return;
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        {
            Debug.LogError("Hãy mở và lưu scene Map003 trước khi liên kết.");
            return;
        }

        var maps = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Map003>(true)).ToArray();
        if (maps.Length != 1 || !maps[0].isActiveAndEnabled)
        {
            Debug.LogError("Scene đang mở cần đúng một component Map003 đang bật.");
            return;
        }

        var files = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();
        var required = new (GameScene id, string field, string[] names)[]
        {
            (GameScene.Auth, "auth", new[] { "Auth" }),
            (GameScene.MainHub, "mainHub", new[] { "MainHub", "Main Hub" }),
            (GameScene.Lobby, "lobby", new[] { "Lobby", "Loddy" }),
            (GameScene.Result, "result", new[] { "Result" })
        };
        var paths = new Dictionary<string, string> { ["map003"] = scene.path };
        foreach (var entry in required)
        {
            var configured = SceneNavigation.SceneName(entry.id)?.Trim().Replace('\\', '/');
            string path = Resolve(files, configured, entry.names);
            if (path == null)
            {
                Debug.LogError($"Không xác định được scene {entry.id}. Chọn đường dẫn đầy đủ trong SceneNavigation.");
                return;
            }
            paths.Add(entry.field, path);
        }
        if (paths.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Count)
        {
            Debug.LogError("Hai điểm đến đang dùng chung một scene. Kiểm tra SceneNavigation.");
            return;
        }

        var navigation = Resources.Load<SceneNavigation>("SceneNavigation");
        if (navigation == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            const string path = "Assets/Resources/SceneNavigation.asset";
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                Debug.LogError($"Đường dẫn {path} đang chứa asset khác.");
                return;
            }
            navigation = ScriptableObject.CreateInstance<SceneNavigation>();
            AssetDatabase.CreateAsset(navigation, path);
        }

        Undo.RecordObject(navigation, "Liên kết các scene Map003");
        var settings = new SerializedObject(navigation);
        foreach (var entry in paths)
            settings.FindProperty(entry.Key).stringValue = entry.Value;
        settings.ApplyModifiedProperties();
        EditorUtility.SetDirty(navigation);

        var profile = BuildProfile.GetActiveBuildProfile();
        bool useOverride = profile != null && profile.overrideGlobalScenes;
        var scenes = new List<EditorBuildSettingsScene>(
            (useOverride ? profile.scenes : EditorBuildSettings.globalScenes) ?? Array.Empty<EditorBuildSettingsScene>());
        foreach (string field in new[] { "auth", "mainHub", "lobby", "map003", "result" })
        {
            int index = scenes.FindIndex(item => string.Equals(item.path, paths[field], StringComparison.OrdinalIgnoreCase));
            if (index < 0) scenes.Add(new EditorBuildSettingsScene(paths[field], true));
            else if (!scenes[index].enabled) scenes[index] = new EditorBuildSettingsScene(paths[field], true);
        }
        int authIndex = scenes.FindIndex(item => string.Equals(item.path, paths["auth"], StringComparison.OrdinalIgnoreCase));
        var auth = scenes[authIndex];
        scenes.RemoveAt(authIndex);
        scenes.Insert(0, auth);

        if (useOverride)
        {
            profile.scenes = scenes.ToArray();
            EditorUtility.SetDirty(profile);
        }
        else
            EditorBuildSettings.globalScenes = scenes.ToArray();

        Map003VisionInstaller.Install();
        Map003Tools.LinkCharacters(maps[0]);
        Map003Tools.LinkMonsterAnimations(maps[0]);
        maps[0].ApplyAppearance();
        AssetDatabase.SaveAssets();
        Debug.Log("Đã liên kết Auth → MainHub → Lobby → Map003 → Result.", navigation);
    }

    private static string Resolve(string[] files, string configured, string[] aliases)
    {
        if (!string.IsNullOrEmpty(configured))
        {
            bool isPath = configured.Contains("/");
            string expected = isPath ? Path.ChangeExtension(configured, ".unity") : Path.GetFileNameWithoutExtension(configured);
            var exact = files.Where(path => string.Equals(isPath ? path : Path.GetFileNameWithoutExtension(path),
                expected, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (exact.Length == 1) return exact[0];
            if (exact.Length > 1) return null;
        }

        var named = files.Where(path => aliases.Contains(Path.GetFileNameWithoutExtension(path),
            StringComparer.OrdinalIgnoreCase)).ToArray();
        return named.Length == 1 ? named[0] : null;
    }
}
