using System.IO;
using PressurePump.Player;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class GameAudioCatalogBuildLink : IPreprocessBuildWithReport
{
    private const string Characters = "Assets/Characters";
    private const string ResourcesFolder = Characters + "/Resources";
    private const string LinkPath = ResourcesFolder + "/" + GameAudioCatalogLink.ResourceName + ".asset";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameAudioCharaters>(GameAudioCatalogLink.SourcePath);
        if (asset != null && !Sync(asset))
            throw new BuildFailedException("Không thể tạo liên kết cấu hình GameAudioCharaters cho bản build. Xem lỗi trong Console.");
    }

    internal static bool Sync(GameAudioCharaters catalog)
    {
        var link = AssetDatabase.LoadAssetAtPath<GameAudioCatalogLink>(LinkPath);
        if (link == null)
        {
            if (File.Exists(LinkPath) || AssetDatabase.LoadMainAssetAtPath(LinkPath) != null)
            {
                Debug.LogError($"Không thể tạo liên kết âm thanh vì {LinkPath} đã được sử dụng.");
                return false;
            }
            if (!AssetDatabase.IsValidFolder(Characters))
                AssetDatabase.CreateFolder("Assets", "Characters");
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                AssetDatabase.CreateFolder(Characters, "Resources");

            link = ScriptableObject.CreateInstance<GameAudioCatalogLink>();
            link.catalog = catalog;
            AssetDatabase.CreateAsset(link, LinkPath);
        }
        else if (link.catalog == catalog) return true;
        else link.catalog = catalog;

        EditorUtility.SetDirty(link);
        AssetDatabase.SaveAssetIfDirty(link);
        return true;
    }
}
