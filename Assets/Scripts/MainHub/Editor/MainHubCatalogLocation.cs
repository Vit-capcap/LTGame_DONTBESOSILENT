using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PressurePump.Hub
{
    internal sealed class MainHubCatalogLocation : IPreprocessBuildWithReport
    {
        private const string DefaultLoader = "global::PressurePump.Hub.MainHubCharacterCatalog.LoadDefault()";

        private static readonly Regex LegacyLoad = new Regex(
            @"//[^\r\n]*|/\*[\s\S]*?\*/|@""(?:""""|[^""])*""|""(?:\\.|[^""\\\r\n])*""|'(?:\\.|[^'\\\r\n])*'|" +
            @"(?<load>(?<![\w.])(?:global::)?(?:UnityEngine\s*\.\s*)?Resources\s*\.\s*Load\s*<\s*" +
            @"(?:global::PressurePump\.Hub\.|PressurePump\.Hub\.)?MainHubCharacterCatalog\s*>\s*\(\s*""MainHubCharacters""\s*\))");

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var catalog = GetExistingCatalog();
            if (catalog != null)
                RegisterPreload(catalog);
        }

        internal static MainHubCharacterCatalog GetExistingCatalog()
        {
            var catalog = MainHubCharacterCatalog.LoadDefault();
            if (catalog == null)
                Debug.LogWarning($"Không tìm thấy danh mục MainHub tại {MainHubCharacterCatalog.DefaultAssetPath}");
            return catalog;
        }

        internal static void UpdateProject(MainHubCharacterCatalog catalog)
        {
            RegisterPreload(catalog);
            var encoding = new UTF8Encoding(false, true);
            int changed = 0;
            int failed = 0;
            try
            {
                foreach (string path in Directory.EnumerateFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
                {
                    try
                    {
                        string source;
                        Encoding originalEncoding;
                        using (var reader = new StreamReader(path, encoding, true))
                        {
                            source = reader.ReadToEnd();
                            originalEncoding = reader.CurrentEncoding;
                        }

                        if (!source.Contains("MainHubCharacters"))
                            continue;

                        string updated = LegacyLoad.Replace(source, match => match.Groups["load"].Success
                            ? DefaultLoader
                            : match.Value);
                        if (updated == source)
                            continue;

                        File.WriteAllText(path, updated, originalEncoding);
                        changed++;
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                                  error is DecoderFallbackException)
                    {
                        failed++;
                        Debug.LogError($"Không đọc hoặc cập nhật được {path}\n{error.Message}");
                    }
                }
            }
            finally
            {
                if (changed > 0)
                    EditorApplication.delayCall += () => AssetDatabase.Refresh();
            }

            if (changed > 0 || failed > 0)
                Debug.Log($"Danh mục MainHub tại {MainHubCharacterCatalog.DefaultAssetPath}. " +
                          $"Đã cập nhật {changed} file C#. Số file gặp lỗi khi đọc hoặc ghi {failed}.", catalog);
        }

        private static void RegisterPreload(MainHubCharacterCatalog catalog)
        {
            var settings = new SerializedObject(catalog);
            var isDefault = settings.FindProperty("isDefaultCatalog");
            if (!isDefault.boolValue)
            {
                isDefault.boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }

            var preloaded = PlayerSettings.GetPreloadedAssets();
            var updated = preloaded.Where(asset => asset != catalog &&
                !(asset is MainHubCharacterCatalog previous && previous != null && previous.name == catalog.name))
                .Append(catalog).ToArray();
            if (!preloaded.SequenceEqual(updated))
                PlayerSettings.SetPreloadedAssets(updated);
        }
    }
}
