using PressurePump.Player;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public sealed class PlayerOpticsCatalogLinkBuilder : IPreprocessBuildWithReport
{
    private const string Characters = "Assets/Characters";
    private const string ResourcesFolder = Characters + "/Resources";
    private const string LinkPath = ResourcesFolder + "/PlayerOpticsCatalogLink.asset";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!AssetDatabase.IsValidFolder(Characters)) return;
        var vision = FindSource<PlayerVisionCharaters>();
        var itemActions = FindSource<PlayerItemActionsCharaters>();
        var link = AssetDatabase.LoadAssetAtPath<PlayerOpticsCatalogLink>(LinkPath);
        if (link == null)
        {
            if (vision == null && itemActions == null) return;
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                AssetDatabase.CreateFolder(Characters, "Resources");
            if (AssetDatabase.LoadMainAssetAtPath(LinkPath) != null)
                throw new BuildFailedException("Đường dẫn liên kết tầm nhìn đã được dùng: " + LinkPath);

            link = ScriptableObject.CreateInstance<PlayerOpticsCatalogLink>();
            AssetDatabase.CreateAsset(link, LinkPath);
        }

        if (link.vision == vision && link.itemActions == itemActions) return;
        link.vision = vision;
        link.itemActions = itemActions;
        EditorUtility.SetDirty(link);
        AssetDatabase.SaveAssetIfDirty(link);
    }

    private static T FindSource<T>() where T : ScriptableObject
    {
        string name = typeof(T).Name;
        var charactersAsset = AssetDatabase.LoadAssetAtPath<T>($"{Characters}/{name}.asset");
        return charactersAsset != null ? charactersAsset : AssetDatabase.LoadAssetAtPath<T>($"{ResourcesFolder}/{name}.asset");
    }
}
