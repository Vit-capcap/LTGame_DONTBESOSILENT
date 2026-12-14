using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PressurePump.Rooms
{
    internal sealed class LobbyContentLocation : IPreprocessBuildWithReport
    {
        private const string LegacyPath = "Assets/Scripts/Rooms/Resources/RoundContent.asset";
        private static readonly Regex LegacyReference = new Regex(
            @"(?<path>""Assets/Scripts/Rooms/Resources/RoundContent\.asset"")|" +
            @"//[^\r\n]*|/\*[\s\S]*?\*/|@""(?:""""|[^""])*""|""(?:\\.|[^""\\\r\n])*""|'(?:\\.|[^'\\\r\n])*'|" +
            @"(?<load>(?<![\w.])(?:global::)?(?:UnityEngine\s*\.\s*)?Resources\s*\.\s*Load\s*<\s*" +
            @"(?:global::PressurePump\.Rooms\.|PressurePump\.Rooms\.)?RoundContent\s*>\s*\(\s*""RoundContent""\s*\))");

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var content = AssetDatabase.LoadAssetAtPath<RoundContent>(RoundContent.AssetPath);
            if (content != null) RegisterPreload(content);
        }

        internal static RoundContent Update(RoomScreens screen)
        {
            var content = AssetDatabase.LoadAssetAtPath<RoundContent>(RoundContent.AssetPath);
            if (content == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(RoundContent.AssetPath) != null)
                {
                    Debug.LogError($"Đường dẫn {RoundContent.AssetPath} đang chứa asset khác.", screen);
                    return null;
                }

                var source = screen.LobbyContent ?? AssetDatabase.LoadAssetAtPath<RoundContent>(LegacyPath);
                if (source == null)
                {
                    Debug.LogWarning("Gán asset RoundContent đang dùng vào Lobby Content rồi thử cập nhật lại.", screen);
                    return null;
                }

                if (!AssetDatabase.IsValidFolder("Assets/Characters") &&
                    string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", "Characters")))
                {
                    Debug.LogError("Không tạo được thư mục Assets/Characters.", screen);
                    return null;
                }

                string originalPath = AssetDatabase.GetAssetPath(source);
                if (string.IsNullOrEmpty(originalPath) || !originalPath.StartsWith("Assets/", StringComparison.Ordinal) ||
                    !AssetDatabase.IsMainAsset(source))
                {
                    Debug.LogError("Lobby Content cần trỏ đến một file .asset chính trong thư mục Assets.", screen);
                    return null;
                }

                string error = AssetDatabase.MoveAsset(originalPath, RoundContent.AssetPath);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError($"Không chuyển được RoundContent. {error}", screen);
                    return null;
                }
                content = source;
            }

            var settings = new SerializedObject(screen);
            var reference = settings.FindProperty("lobbyContent");
            if (reference.objectReferenceValue != content)
            {
                reference.objectReferenceValue = content;
                settings.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
            }

            if (content.lobbyPaletteVersion < 1 || content.name != RoundContent.AssetName)
            {
                Undo.RecordObject(content, "Cập nhật màu cửa sổ Lobby");
                content.name = RoundContent.AssetName;
                if (content.lobbyPaletteVersion < 1)
                {
                    content.uiPanel = new Color32(17, 28, 34, 255);
                    content.lobbyText = new Color32(239, 242, 237, 255);
                    content.lobbyAccent = new Color32(239, 188, 119, 255);
                    content.lobbyPaletteVersion = 1;
                }
                EditorUtility.SetDirty(content);
                AssetDatabase.SaveAssets();
            }

            RegisterPreload(content);
            MigrateLoaders();
            return content;
        }

        private static void RegisterPreload(RoundContent content)
        {
            var preloaded = PlayerSettings.GetPreloadedAssets();
            if (!preloaded.Contains(content))
                PlayerSettings.SetPreloadedAssets(preloaded.Append(content).ToArray());
        }

        private static void MigrateLoaders()
        {
            var encoding = new UTF8Encoding(false, true);
            bool changed = false;
            foreach (string path in Directory.EnumerateFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
            {
                string file = Path.GetFileName(path);
                if (file == nameof(RoundContent) + ".cs" || file == nameof(LobbyContentLocation) + ".cs") continue;
                try
                {
                    string original;
                    Encoding originalEncoding;
                    using (var reader = new StreamReader(path, encoding, true))
                    {
                        original = reader.ReadToEnd();
                        originalEncoding = reader.CurrentEncoding;
                    }
                    if (!original.Contains("RoundContent")) continue;
                    string updated = LegacyReference.Replace(original, match =>
                    {
                        if (match.Groups["load"].Success) return "global::PressurePump.Rooms.RoundContent.LoadConfigured()";
                        if (match.Groups["path"].Success) return "global::PressurePump.Rooms.RoundContent.AssetPath";
                        return match.Value;
                    });
                    if (updated == original) continue;
                    File.WriteAllText(path, updated, originalEncoding);
                    changed = true;
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                              error is DecoderFallbackException)
                {
                    Debug.LogError($"Không cập nhật được {path}\n{error.Message}");
                }
            }

            if (changed) EditorApplication.delayCall += () => AssetDatabase.Refresh();
        }
    }
}
