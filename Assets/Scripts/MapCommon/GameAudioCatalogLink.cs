using UnityEngine;

namespace PressurePump.Player
{
    // Keeps a reference to the catalog in player builds even when it is outside Resources.
    public sealed class GameAudioCatalogLink : ScriptableObject
    {
        public const string SourcePath = "Assets/Characters/GameAudioCharaters.asset";
        public const string ResourceName = "GameAudioCatalogLink";
        public GameAudioCharaters catalog;

        internal static GameAudioCharaters Load()
        {
#if UNITY_EDITOR
            var direct = UnityEditor.AssetDatabase.LoadAssetAtPath<GameAudioCharaters>(SourcePath);
            if (direct != null) return direct;
#endif
            var link = Resources.Load<GameAudioCatalogLink>(ResourceName);
            if (link != null && link.catalog != null) return link.catalog;

            // Compatibility with projects that still keep their catalog in Resources.
            return Resources.Load<GameAudioCharaters>("GameAudioCharaters");
        }
    }
}
