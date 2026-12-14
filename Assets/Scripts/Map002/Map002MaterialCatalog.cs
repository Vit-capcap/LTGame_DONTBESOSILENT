using System;
using UnityEngine;

public sealed class Map002MaterialCatalog : ScriptableObject
{
    public const string Folder = "Assets/Materials/Map002Materials";
    public const string ResourceName = "Map002MaterialCatalog";

    public static readonly string[] Names =
    {
        "Walls", "Floor", "Cover", "StationOff", "StationOn",
        "LampOff", "LampOn", "WaterPreview", "Material_Water"
    };

    [SerializeField] private Material[] materials = Array.Empty<Material>();

#if !UNITY_EDITOR
    private static Map002MaterialCatalog catalog;
#endif

    internal static Material Load(string name)
    {
#if UNITY_EDITOR
        var material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/{name}.mat");
        if (material != null) return material;
#else
        if (catalog == null) catalog = Resources.Load<Map002MaterialCatalog>(ResourceName);
        if (catalog != null)
        {
            int index = Array.IndexOf(Names, name);
            if (index >= 0 && index < catalog.materials.Length && catalog.materials[index] != null)
                return catalog.materials[index];
        }
#endif
        return Resources.Load<Material>("Map002/" + name);
    }
}
