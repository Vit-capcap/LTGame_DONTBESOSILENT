using System;
using PressurePump.Hub;
using UnityEngine;

namespace PressurePump.Player
{
    public sealed class AnimationPlayerCharacters : ScriptableObject
    {
        [Serializable]
        internal sealed class CharacterClips
        {
            [Tooltip("ID trong MainHubCharacters. Giữ cả các số 0 ở đầu.")]
            public string characterId;

            [Header("Di chuyển và tư thế")]
            public AnimationClip idle;
            public AnimationClip walk;
            public AnimationClip run;
            public AnimationClip backward;
            public AnimationClip jumpStart;
            public AnimationClip jump;
            public AnimationClip jumpLand;
            public AnimationClip crouch;
            public AnimationClip crouchWalk;
            public AnimationClip sit;
            public AnimationClip prone;
            public AnimationClip crawl;

            [Header("Thao tác với vật phẩm")]
            public AnimationClip pickUp;
            public AnimationClip hold;
            public AnimationClip drop;
            public AnimationClip @throw;

            [Header("Thiết bị và tương tác")]
            public AnimationClip flashlight;
            public AnimationClip phone;
            public AnimationClip interact;

            [Header("Bị thương và cứu đồng đội")]
            public AnimationClip hurt;
            public AnimationClip down;
            public AnimationClip assist;
            public AnimationClip getUp;
            public AnimationClip death;

            internal void Bind(Action<string, AnimationClip> add)
            {
                add("idle", idle);
                add("walk", walk);
                add("run", run);
                add("backward", backward);
                add("jump_start", jumpStart);
                add("jump_air", jump);
                add("jump_land", jumpLand);
                add("crouch", crouch);
                add("crouch_walk", crouchWalk);
                add("sit", sit);
                add("prone_idle", prone);
                add("crawl", crawl);

                add("pick_up", pickUp);
                add("hold", hold);
                add("drop", drop);
                add("throw", @throw);

                add("flashlight", flashlight);
                add("phone", phone);
                add("interact", interact);

                add("hurt", hurt);
                add("down", down);
                add("assist", assist);
                add("get_up", getUp);
                add("death", death);
            }
        }

        [Tooltip("Gán MainHubCharacters.asset để dùng chung danh mục nhân vật trong cả bản build.")]
        [SerializeField] private MainHubCharacterCatalog characterCatalog;
        [SerializeField] private CharacterClips[] characters;
        private static AnimationPlayerCharacters catalog;

        internal static void ResetCache() => catalog = null;

        internal static CharacterClips Find(string characterId)
        {
            string id = NormalizeId(characterId);
            var source = Load();
            if (source == null || source.characters == null) return null;
            return Array.Find(source.characters, entry => entry != null &&
                !string.IsNullOrWhiteSpace(entry.characterId) && NormalizeId(entry.characterId) == id);
        }

        internal static string PreviewCharacterId(string inspectorOverride)
        {
            return NormalizeId(string.IsNullOrWhiteSpace(inspectorOverride) ? MainHubSelection.OutfitId : inspectorOverride);
        }

        internal static string NormalizeId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return MainHubCharacterCatalog.DefaultId;
            id = id.Trim();
            if (string.Equals(id, "base", StringComparison.OrdinalIgnoreCase)) return MainHubCharacterCatalog.DefaultId;
            return int.TryParse(id, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                out int number) ? number.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) : id;
        }

        internal static MainHubCharacterCatalog ResolveCharacterCatalog(MainHubCharacterCatalog fallback)
        {
            var source = Load();
            if (source != null && source.characterCatalog != null) return source.characterCatalog;
            if (fallback != null) return fallback;
            var mainHub = MainHubCharacterCatalog.LoadDefault();
            return mainHub != null ? mainHub : Resources.Load<MainHubCharacterCatalog>("MainHubCharacters");
        }

        private static AnimationPlayerCharacters Load()
        {
            if (catalog != null) return catalog;
            var link = Resources.Load<AnimationPlayerCatalogReference>("PlayerAnimationCatalogReference");
            if (link != null && link.catalog != null)
            {
                catalog = link.catalog;
                return catalog;
            }
#if UNITY_EDITOR
            const string canonicalPath = "Assets/Characters/Resources/AnimationPlayerCharaters.asset";
            var primary = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(canonicalPath);
            if (primary == null) primary = Resources.Load<AnimationPlayerCharacters>("AnimationPlayerCharaters");

            if (primary != null && primary.HasConfiguredClips())
            {
                catalog = primary;
                return catalog;
            }

            AnimationPlayerCharacters configured = null;
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:AnimationPlayerCharacters", new[] { "Assets" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var candidate = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationPlayerCharacters>(path);
                if (candidate == null || candidate == primary || !candidate.HasConfiguredClips()) continue;
                if (configured != null)
                {
                    Debug.LogWarning("Animation Player: có nhiều danh mục đã gán clip. Chọn danh mục chính tại " + canonicalPath + ".");
                    catalog = primary;
                    return catalog;
                }
                configured = candidate;
            }
            catalog = configured != null ? configured : primary;
#else
            catalog = Resources.Load<AnimationPlayerCharacters>("AnimationPlayerCharaters");
#endif
            return catalog;
        }

#if UNITY_EDITOR
        private bool HasConfiguredClips()
        {
            if (characters == null) return false;
            foreach (var entry in characters)
            {
                if (entry == null) continue;
                bool assigned = false;
                entry.Bind((_, clip) => assigned |= clip != null);
                if (assigned) return true;
            }
            return false;
        }

        internal static string ActiveCatalogPath()
        {
            var source = Load();
            return source != null ? UnityEditor.AssetDatabase.GetAssetPath(source) : null;
        }
#endif
    }
}
