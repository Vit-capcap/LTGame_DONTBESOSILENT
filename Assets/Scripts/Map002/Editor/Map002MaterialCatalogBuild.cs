using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class Map002MaterialCatalogBuild : IPreprocessBuildWithReport
{
    private const string ResourcesFolder = Map002MaterialCatalog.Folder + "/Resources";
    private const string AssetPath = ResourcesFolder + "/" + Map002MaterialCatalog.ResourceName + ".asset";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var materials = Array.ConvertAll(Map002MaterialCatalog.Names, name =>
            AssetDatabase.LoadAssetAtPath<Material>($"{Map002MaterialCatalog.Folder}/{name}.mat"));
        var catalog = AssetDatabase.LoadAssetAtPath<Map002MaterialCatalog>(AssetPath);
        if (catalog == null)
        {
            if (!Array.Exists(materials, material => material != null)) return;
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                AssetDatabase.CreateFolder(Map002MaterialCatalog.Folder, "Resources");
            catalog = ScriptableObject.CreateInstance<Map002MaterialCatalog>();
            AssetDatabase.CreateAsset(catalog, AssetPath);
        }

        var serialized = new SerializedObject(catalog);
        var entries = serialized.FindProperty("materials");
        entries.arraySize = materials.Length;
        for (int i = 0; i < materials.Length; i++)
            entries.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];

        if (serialized.ApplyModifiedPropertiesWithoutUndo())
            AssetDatabase.SaveAssetIfDirty(catalog);
    }
}
