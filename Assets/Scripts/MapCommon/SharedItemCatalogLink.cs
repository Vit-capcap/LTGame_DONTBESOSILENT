using UnityEngine;

namespace PressurePump.Items
{
    public sealed class SharedItemCatalogLink : ScriptableObject
    {
        public const string SourceFolder = "Assets/Characters";
        public const string ResourceName = "SharedItemCatalogLink";

        public ItemTaskCharaters tasks;
        public ItemSupportCharaters support;
        public ItemKeyCharaters keys;

        public static void Resolve(out ItemTaskCharaters taskAsset, out ItemSupportCharaters supportAsset,
            out ItemKeyCharaters keyAsset)
        {
#if UNITY_EDITOR
            // The files in Characters are authoritative in the Editor, even if an older Resources copy exists.
            taskAsset = ReadEditor<ItemTaskCharaters>("ItemTaskCharaters");
            supportAsset = ReadEditor<ItemSupportCharaters>("ItemSupportCharaters");
            keyAsset = ReadEditor<ItemKeyCharaters>("ItemKeyCharaters");
#else
            var link = Resources.Load<SharedItemCatalogLink>(ResourceName);
            taskAsset = link != null && link.tasks != null ? link.tasks : Resources.Load<ItemTaskCharaters>("ItemTaskCharaters");
            supportAsset = link != null && link.support != null ? link.support : Resources.Load<ItemSupportCharaters>("ItemSupportCharaters");
            keyAsset = link != null && link.keys != null ? link.keys : Resources.Load<ItemKeyCharaters>("ItemKeyCharaters");
#endif
        }

#if UNITY_EDITOR
        private static T ReadEditor<T>(string name) where T : ScriptableObject
        {
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<T>($"{SourceFolder}/{name}.asset");
            return source != null ? source : Resources.Load<T>(name);
        }
#endif
    }
}
