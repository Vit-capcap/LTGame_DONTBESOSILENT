using System;
using System.Linq;
using PressurePump.Hub;
using PressurePump.Player;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003Characters : MonoBehaviour
{
    [Serializable]
    public sealed class OutfitMotion
    {
        public string outfitId;
        public WorkerAnimations.Motion[] clips;
    }

    [HideInInspector] public MainHubCharacterCatalog characterCatalog;
    [Tooltip("ID nhân vật khi chạy thử Offline. Để trống để dùng nhân vật đã chọn ở MainHub hoặc mẫu 001.")]
    [SerializeField] private string previewAnimationCharacterId;
    internal string PreviewAnimationCharacterId => AnimationPlayerCharacters.PreviewCharacterId(previewAnimationCharacterId);

    [HideInInspector] public WorkerAnimations.Motion[] defaultClips;
    [HideInInspector] public OutfitMotion[] outfitClips;
    private MainHubCharacterCatalog loadedCatalogue;

    internal MainHubCharacterCatalog.Character Find(string id)
    {
        if(loadedCatalogue==null)
            loadedCatalogue=AnimationPlayerCharacters.ResolveCharacterCatalog(characterCatalog);
        return loadedCatalogue?.Find(id);
    }

    internal WorkerAnimations.Motion[] Clips(string id,WorkerAnimations.Motion[] fallback)
    {
        var row=Array.Find(outfitClips??Array.Empty<OutfitMotion>(),outfit=>outfit!=null&&outfit.outfitId==id);
        var specific=row?.clips??Array.Empty<WorkerAnimations.Motion>();
        return specific.Concat(defaultClips??Array.Empty<WorkerAnimations.Motion>())
            .Concat(fallback??Array.Empty<WorkerAnimations.Motion>()).ToArray();
    }
}

public partial class Map003
{
    internal Map003Characters CharacterSettings => GetComponent<Map003Characters>();

    private void EnsureCharacters()
    {
        if(CharacterSettings!=null) return;
#if UNITY_EDITOR
        if(!Application.isPlaying)
        {
            UnityEditor.Undo.AddComponent<Map003Characters>(gameObject);
            return;
        }
#endif
        gameObject.AddComponent<Map003Characters>();
    }
}
