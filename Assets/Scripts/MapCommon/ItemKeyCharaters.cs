using UnityEngine;
using UnityEngine.Serialization;

namespace PressurePump.Items
{
    public sealed class ItemKeyCharaters : ScriptableObject
    {
        [FormerlySerializedAs("key"), SerializeField, HideInInspector]
        private SharedItemDefinition legacyKey;
        [SerializeField, HideInInspector] private int keySchemaVersion;

        [Header("Ba chìa khóa theo số máy")]
        public SharedItemDefinition machine01 = NewKey(1);
        public SharedItemDefinition machine02 = NewKey(2);
        public SharedItemDefinition machine03 = NewKey(3);

        [Tooltip("Rương khóa cho các màn dùng cơ chế rương.")]
        public GameObject chestPrefab;

        // The old editor import command can still update the first key without a serialized shared entry.
        public SharedItemDefinition key => DefinitionFor(1);

        private void OnEnable()
        {
            if (keySchemaVersion != 0) return;
            machine01 = Migrate(machine01, 1, legacyKey);
            machine02 = Migrate(machine02, 2, legacyKey);
            machine03 = Migrate(machine03, 3, legacyKey);
            legacyKey = null;
            keySchemaVersion = 1;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        internal SharedItemDefinition DefinitionFor(int number) => number switch
        {
            2 => machine02,
            3 => machine03,
            _ => machine01
        };

#if UNITY_EDITOR
        private const string KeyArtFolder = "Assets/Art/Key";
        private const string KeyModelFolder = "Assets/Prefabs/Keys";

        internal static Sprite FindProjectKeyIcon(int number)
        {
            string path = $"{KeyArtFolder}/ImgKey{number:00}";
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path + ".png") ??
                UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path + ".webp");
        }

        internal static GameObject FindProjectKeyPrefab(int number)
        {
            string path = $"{KeyModelFolder}/Key{number:00}";
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab") ??
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx");
        }

        public bool FillMissingProjectArt()
        {
            bool changed = false;
            for (int number = 1; number <= 3; number++)
            {
                var entry = DefinitionFor(number);
                if (entry == null) continue;
                if (entry.icon == null)
                {
                    var icon = FindProjectKeyIcon(number);
                    if (icon != null)
                    {
                        entry.icon = icon;
                        changed = true;
                    }
                }

                if (entry.prefab == null)
                {
                    var prefab = FindProjectKeyPrefab(number);
                    if (prefab != null)
                    {
                        entry.prefab = prefab;
                        changed = true;
                    }
                }
            }
            return changed;
        }
#endif

        private static SharedItemDefinition NewKey(int number) =>
            new SharedItemDefinition($"key{number:00}", "Chìa khóa", 1);

        private static SharedItemDefinition Migrate(SharedItemDefinition entry, int number, SharedItemDefinition previous)
        {
            var migrated = NewKey(number);
            if (previous != null)
            {
                migrated.label = string.IsNullOrWhiteSpace(previous.label) ? migrated.label : previous.label;
                migrated.materialOverride = previous.materialOverride;
                migrated.color = previous.color;
                migrated.tintPrefab = previous.tintPrefab;
                migrated.size = previous.size;
                migrated.overrideHeight = previous.overrideHeight;
                migrated.heightOffset = previous.heightOffset;
            }

            migrated.prefab = entry?.prefab;
            migrated.icon = entry?.icon;
            if (number == 1)
            {
                if (migrated.prefab == null) migrated.prefab = previous?.prefab;
                if (migrated.icon == null) migrated.icon = previous?.icon;
            }
            else
            {
                if (migrated.prefab == null)
                {
                    migrated.prefab = SharedMapItems.BuiltInKeyPrefab(number);
                    migrated.color = number == 2 ? new Color32(194, 207, 220, 255) : new Color32(176, 104, 58, 255);
                    migrated.tintPrefab = true;
                }
                if (migrated.icon == null) migrated.icon = SharedMapItems.BuiltInKeyIcon(number);
            }

            return migrated;
        }
    }
}
